using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Configuration;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed partial class ReportDataEngine
{
    private static bool UsesCustomFields(string json)
    {
        using var document = JsonDocument.Parse(json);
        bool Find(JsonElement node) => node.ValueKind switch
        {
            JsonValueKind.String => node.GetString()?.StartsWith("custom.", StringComparison.Ordinal) == true,
            JsonValueKind.Array => node.EnumerateArray().Any(Find),
            JsonValueKind.Object => node.EnumerateObject().Any(x => x.Name.StartsWith("custom.", StringComparison.Ordinal) || Find(x.Value)),
            _ => false
        };
        return Find(document.RootElement);
    }

    private sealed record DynamicColumn(PropertyInfo? Property, CustomFieldRuntimeService.CustomFieldMetadata? Custom,
        FieldDefinition? Registry, FieldAccessRule? Access, Type Type, Func<ParameterExpression, Expression> Select);

    private async Task<ReportTable> ReadWithCustomFieldsAsync<T>(ReportDefinition definition, FieldAccessPolicy policy, bool registry,
        DateOnly? asOf, string filterJson, string sortJson, string columnJson, int limit, CancellationToken token) where T : class
    {
        var rawCustom = typeof(T).GetProperty("CustomData");
        if (rawCustom is null) throw new InvalidOperationException("This dataset does not support custom fields.");
        var definitions = await db.FieldDefinitions.AsNoTracking().Where(x => x.Resource == definition.RequiredResource)
            .ToDictionaryAsync(x => x.FieldKey, StringComparer.Ordinal, token);
        var runtime = new CustomFieldRuntimeService(db, new FieldAccessService(db), new PermissionChecker(db));
        var metadata = await runtime.LoadMetadataAsync(definition.RequiredResource, true, token);
        var versionIds = metadata.Select(x => x.VersionId).ToArray();
        var pendingIndexes = (await db.CustomFieldVersions.AsNoTracking().Where(x => versionIds.Contains(x.Id) && x.IndexState != "Completed")
            .Select(x => x.Id).ToListAsync(token)).ToHashSet();
        var columns = new Dictionary<string, DynamicColumn>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in typeof(T).GetProperties().Where(x => IsScalar(x.PropertyType) && x.Name is not "PasswordHash" and not "CustomData" and not "InternalNote" and not "CreateRequestHash"))
        {
            var key = Key(property.Name); policy.Rules.TryGetValue(key, out var access);
            var column = new DynamicColumn(property, null, definitions.GetValueOrDefault(key), access, property.PropertyType, p => Expression.Property(p, property));
            columns[property.Name] = column; columns.TryAdd(key, column);
        }
        if (typeof(T).Name == "Company" && columns.TryGetValue("displayName", out var companyName)) columns["name"] = companyName;
        foreach (var field in metadata)
        {
            var key = "custom." + field.FieldKey; policy.Rules.TryGetValue(key, out var access);
            var member = field.DataType switch
            { "Number" => nameof(CustomFieldIndex.NumberValue), "Date" => nameof(CustomFieldIndex.DateValue), "DateTime" => nameof(CustomFieldIndex.DateTimeValue),
              "Boolean" => nameof(CustomFieldIndex.BooleanValue), "Reference" => nameof(CustomFieldIndex.ReferenceValueId), _ => nameof(CustomFieldIndex.TextValueNormalized) };
            columns[key] = new(null, field, definitions.GetValueOrDefault(key), access, typeof(CustomFieldIndex).GetProperty(member)!.PropertyType,
                p => CustomIndexValue(p, field, definition.RequiredResource, member));
        }
        DynamicColumn Column(string key) => columns.TryGetValue(key, out var column) ? column : throw new InvalidOperationException("Unknown dataset column: " + key);
        bool Visible(DynamicColumn column) => !registry || column.Access?.TableVisible == true;
        bool Public(DynamicColumn column) => Visible(column) && (column.Access?.IsSensitive != true || column.Access.CanViewUnmasked);
        void CheckOperation(string key, bool sort)
        {
            var column = Column(key);
            if (!Public(column) || (sort ? column.Registry?.IsSortable == false : column.Registry?.IsFilterable == false))
                throw new InvalidOperationException("Filtering and sorting require an allowed, visible, unmasked field.");
            if (column.Custom is not null && pendingIndexes.Contains(column.Custom.VersionId))
                throw new InvalidOperationException("Custom field search is being prepared. Try again shortly.");
        }
        var groups = Names(definition.GroupJson).ToList(); var aggregates = ReportAggregation.Parse(definition.AggregateJson);
        var aggregateMode = groups.Count > 0 || aggregates.Count > 0;
        var fields = aggregateMode ? groups.Concat(aggregates.Where(x => x.Field != "*").Select(x => x.Field)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() : Names(columnJson).ToList();
        if (!aggregateMode && fields.Count == 0) fields = columns.Where(x => Visible(x.Value)).Select(x => x.Key).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var field in fields) _ = Column(field);
        if (aggregateMode && limit >= 100000 && fields.Any(x => Column(x).Registry?.IsExportable == false))
            throw new InvalidOperationException("One or more aggregate fields are not exportable.");
        fields = fields.Where(x => Visible(Column(x)) && (limit < 100000 || Column(x).Registry?.IsExportable != false)).ToList();
        if (aggregateMode && fields.Any(x => !Public(Column(x)))) throw new InvalidOperationException("Grouping and aggregation require visible, unmasked fields.");
        if (fields.Count == 0 && !(aggregateMode && aggregates.All(x => x.Field == "*"))) throw new InvalidOperationException("No report columns are available for this operation.");
        IQueryable<T> query = db.Set<T>().AsNoTracking();
        if (columns.TryGetValue("IsDeleted", out var deleted)) query = WhereEquals(query, deleted.Property!, false);
        if (asOf.HasValue)
        {
            var dated = new[] { "PostingDate", "DocumentDate", "OrderDate", "TransactionDate", "InvoiceDate", "QuotationDate" }
                .Select(x => columns.GetValueOrDefault(x)?.Property).FirstOrDefault(x => x is not null);
            if (dated is not null)
            {
                var p = Expression.Parameter(typeof(T)); var member = Expression.Property(p, dated);
                var upper = dated.PropertyType == typeof(DateOnly) ? Expression.Constant(asOf.Value) : Expression.Constant(asOf.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                query = query.Where(Expression.Lambda<Func<T, bool>>(dated.PropertyType == typeof(DateOnly) ? Expression.LessThanOrEqual(member, upper) : Expression.LessThan(member, upper), p));
            }
        }
        using (var filter = JsonDocument.Parse(filterJson)) query = Filter(query, filter.RootElement, 0);
        IQueryable<T> Filter(IQueryable<T> source, JsonElement filter, int depth)
        {
            if (depth > 8 || filter.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Invalid report filter.");
            foreach (var criterion in filter.EnumerateObject())
            {
                if (criterion.Name == "all")
                {
                    if (criterion.Value.ValueKind != JsonValueKind.Array) throw new InvalidOperationException("Filter 'all' must be an array.");
                    foreach (var child in criterion.Value.EnumerateArray()) source = Filter(source, child, depth + 1);
                    continue;
                }
                CheckOperation(criterion.Name, false); var column = Column(criterion.Name);
                if (column.Custom is null) { source = ApplyFilter(source, column.Property!, criterion.Value); continue; }
                var p = Expression.Parameter(typeof(T)); var member = column.Select(p);
                if (criterion.Value.ValueKind == JsonValueKind.Object)
                    foreach (var operation in criterion.Value.EnumerateObject())
                        source = source.Where(Expression.Lambda<Func<T, bool>>(CompareCustom(member, operation.Name, operation.Value, column.Custom.DataType), p));
                else source = source.Where(Expression.Lambda<Func<T, bool>>(CompareCustom(member, "eq", criterion.Value, column.Custom.DataType), p));
            }
            return source;
        }
        var sorts = Names(sortJson).ToList(); if (sorts.Count == 0) sorts.Add(columns.ContainsKey("Code") ? "Code" : columns.ContainsKey("Number") ? "Number" : "Id");
        var ordered = false;
        foreach (var sort in sorts)
        {
            var key = sort.TrimStart('-', '+'); var column = Column(key);
            if (key != "Id") CheckOperation(key, true);
            var p = Expression.Parameter(typeof(T)); var selector = Expression.Lambda(column.Select(p), p);
            var name = ordered ? sort.StartsWith('-') ? "ThenByDescending" : "ThenBy" : sort.StartsWith('-') ? "OrderByDescending" : "OrderBy";
            query = (IQueryable<T>)typeof(Queryable).GetMethods().Single(x => x.Name == name && x.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(T), column.Type).Invoke(null, [query, selector])!; ordered = true;
        }
        var readLimit = aggregateMode ? 100000 : limit; var records = await query.Take(readLimit + 1).ToListAsync(token);
        if (readLimit >= 100000 && records.Count > readLimit) throw new InvalidOperationException("Report exceeds 100,000 source rows. Narrow the report filter.");
        if (aggregates.Any(x => x.Operation != "count") && columns.TryGetValue("CurrencyId", out var currency) && currency.Property is not null &&
            records.Select(x => currency.Property.GetValue(x)).Distinct().Count() > 1 && !groups.Any(x => Column(x).Property == currency.Property))
            throw new InvalidOperationException("Group by CurrencyId before aggregating more than one currency.");
        var rows = new List<Dictionary<string, object?>>();
        foreach (var record in records.Take(readLimit))
        {
            using var customData = JsonDocument.Parse(rawCustom.GetValue(record) as string ?? "{}"); var row = new Dictionary<string, object?>();
            foreach (var key in fields)
            {
                var column = Column(key); object? value = column.Property?.GetValue(record);
                if (column.Custom is not null)
                {
                    var property = customData.RootElement.EnumerateObject().FirstOrDefault(x => x.Name.Equals(column.Custom.FieldKey, StringComparison.OrdinalIgnoreCase));
                    value = property.Value.ValueKind switch
                    { JsonValueKind.String => property.Value.GetString(), JsonValueKind.Number => property.Value.GetDecimal(), JsonValueKind.True => true,
                      JsonValueKind.False => false, JsonValueKind.Array => string.Join(", ", property.Value.EnumerateArray().Select(x => x.ToString())), _ => null };
                }
                if (column.Access is { IsSensitive: true, CanViewUnmasked: false }) value = FieldMasker.Mask(key, Convert.ToString(value, CultureInfo.InvariantCulture));
                row[key] = value;
            }
            rows.Add(row);
        }
        return aggregateMode ? ReportAggregation.Apply(new(fields, rows), groups, aggregates, limit) : new(fields, rows);
    }

    private Expression CustomIndexValue(ParameterExpression entity, CustomFieldRuntimeService.CustomFieldMetadata field, string resource, string member)
    {
        var source = db.CustomFieldIndexes.AsNoTracking().Where(x => x.Resource == resource && x.CustomFieldDefinitionId == field.DefinitionId && x.CustomFieldVersionId == field.VersionId);
        var index = Expression.Parameter(typeof(CustomFieldIndex));
        var filtered = Expression.Call(typeof(Queryable), nameof(Queryable.Where), [typeof(CustomFieldIndex)], source.Expression,
            Expression.Quote(Expression.Lambda(Expression.Equal(Expression.Property(index, nameof(CustomFieldIndex.EntityId)), Expression.Property(entity, "Id")), index)));
        var value = Expression.Property(index, member);
        var selected = Expression.Call(typeof(Queryable), nameof(Queryable.Select), [typeof(CustomFieldIndex), value.Type], filtered, Expression.Quote(Expression.Lambda(value, index)));
        return Expression.Call(typeof(Queryable), nameof(Queryable.FirstOrDefault), [value.Type], selected);
    }

    private static Expression CompareCustom(Expression member, string operation, JsonElement input, string dataType)
    {
        try { return CompareCustomValue(member, operation, input, dataType); }
        catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException)
        { throw new InvalidOperationException("Invalid custom field filter value.", exception); }
    }

    private static Expression CompareCustomValue(Expression member, string operation, JsonElement input, string dataType)
    {
        var underlying = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        object? value = input.ValueKind == JsonValueKind.Null ? null : dataType == "Date" ? DateOnly.ParseExact(input.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            : dataType == "DateTime" ? DateTimeOffset.Parse(input.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).UtcDateTime
            : JsonSerializer.Deserialize(input.GetRawText(), underlying);
        if (value is string text) value = text.Trim().ToUpperInvariant();
        Expression constant = value is null ? Expression.Constant(null, member.Type) : Expression.Constant(value, underlying);
        if (constant.Type != member.Type) constant = Expression.Convert(constant, member.Type);
        if (operation == "contains" && member.Type == typeof(string))
        {
            if (value is null) throw new InvalidOperationException("A contains filter requires a text value.");
            return Expression.AndAlso(Expression.NotEqual(member, Expression.Constant(null, typeof(string))), Expression.Call(member, nameof(string.Contains), Type.EmptyTypes, constant));
        }
        if (member.Type == typeof(string) && operation is "gt" or "gte" or "lt" or "lte")
        { member = Expression.Call(typeof(string), nameof(string.Compare), Type.EmptyTypes, member, constant); constant = Expression.Constant(0); }
        return operation switch { "eq" => Expression.Equal(member, constant), "ne" => Expression.NotEqual(member, constant),
            "gt" => Expression.GreaterThan(member, constant), "gte" => Expression.GreaterThanOrEqual(member, constant),
            "lt" => Expression.LessThan(member, constant), "lte" => Expression.LessThanOrEqual(member, constant),
            _ => throw new InvalidOperationException("Unsupported custom field filter operator: " + operation) };
    }
}
