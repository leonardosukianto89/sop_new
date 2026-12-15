using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed record ReportTable(IReadOnlyList<string> Columns, IReadOnlyList<Dictionary<string, object?>> Rows,
    ReportExecutionContext? Context = null);

public sealed partial class ReportDataEngine(ApplicationDbContext db)
{
    private static readonly IReadOnlyDictionary<string, string> Entities = new Dictionary<string, string>
    {
        [ReportDatasetCodes.Company] = "Company", [ReportDatasetCodes.BusinessPartner] = "BusinessPartner",
        [ReportDatasetCodes.Product] = "Product", [ReportDatasetCodes.InventoryStock] = "StockBalance",
        [ReportDatasetCodes.OpportunityPipeline] = "Opportunity", [ReportDatasetCodes.Quotation] = "Quotation",
        [ReportDatasetCodes.SalesOrder] = "SalesOrder", [ReportDatasetCodes.Purchasing] = "PurchaseOrder",
        [ReportDatasetCodes.Payment] = "Payment", [ReportDatasetCodes.FinanceReference] = "FinanceAccount"
    };

    public sealed record BuilderField(string Key, string Kind, bool CanUseInRules);

    public async Task<IReadOnlyList<BuilderField>> BuilderFieldsAsync(string dataset, ClaimsPrincipal user)
    {
        if (!Entities.TryGetValue(dataset, out var entity)) return [];
        var resource = ReportingService.DatasetResource(dataset);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource);
        var registry = await db.FieldDefinitions.AnyAsync(x => x.Resource == resource);
        return db.Model.GetEntityTypes().Single(x => x.ClrType.Name == entity).GetProperties()
            .Where(p => IsScalar(p.ClrType) && !p.IsShadowProperty() && p.Name is not
                ("PasswordHash" or "CustomData" or "InternalNote" or "CreateRequestHash" or "StandaloneHash")
                && !p.Name.EndsWith("Json", StringComparison.Ordinal) && (!registry || policy.IsTableVisible(Key(p.Name))))
            .Select(p =>
            {
                var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                var kind = type == typeof(string) ? "text" : type == typeof(bool) ? "boolean" :
                    type == typeof(DateOnly) ? "date" : type == typeof(DateTime) ? "datetime-local" :
                    type == typeof(Guid) ? "guid" : type == typeof(decimal) || type == typeof(int) || type == typeof(long) ||
                    type == typeof(double) || type == typeof(float) || type == typeof(short) || type == typeof(byte) ? "number" : "";
                return new BuilderField(Key(p.Name), kind, !registry || !policy.Rules.TryGetValue(Key(p.Name), out var rule)
                    || !rule.IsSensitive || rule.CanViewUnmasked);
            })
            .Where(x => x.Kind != "").OrderBy(x => x.Key).ToArray();
    }

    public async Task<ReportTable> ReadAsync(ReportDefinition definition, ClaimsPrincipal user, DateOnly? asOf,
        string filterJson, string sortJson, string columnJson, int limit, CancellationToken token)
    {
        using (var calculated = JsonDocument.Parse(definition.CalculatedFieldJson))
        {
            if (calculated.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("Calculated fields must be an array.");
            if (calculated.RootElement.GetArrayLength() != 0)
                throw new InvalidOperationException("Calculated fields are not supported by this executor. Remove calculated fields before testing or running this report.");
        }
        if (CustomReportDatasets.IsCustom(definition.DatasetCode))
        {
            var setting = await CustomReportDatasets.FindAsync(db, definition.DatasetCode, token);
            var relation = CustomReportDatasets.Relations.SingleOrDefault(x => x.Code == setting?.Value);
            if (relation is null || relation.Resource != definition.RequiredResource ||
                !await CustomReportDatasets.CanReadAsync(db, user, relation, token))
                throw new InvalidOperationException("Dataset gabungan tidak tersedia atau akses sumber berubah.");
            var partners = db.BusinessPartners.AsNoTracking();
            var query = relation.Code == "sales"
                ? from order in db.SalesOrders.AsNoTracking().Where(x => !x.IsDeleted)
                  join partner in partners on order.CustomerId equals partner.Id
                  select new CustomReportDatasets.JoinedOrder { Number = order.Number, OrderDate = DateOnly.FromDateTime(order.OrderDate),
                      Status = order.Status, TotalAmount = order.GrandTotal, CurrencyId = order.CurrencyId, PartnerCode = partner.Code, PartnerName = partner.Name }
                : from order in db.PurchaseOrders.AsNoTracking()
                  join partner in partners on order.SupplierId equals partner.Id
                  select new CustomReportDatasets.JoinedOrder { Number = order.Number, OrderDate = order.OrderDate,
                      Status = order.Status, TotalAmount = order.TotalAmount, CurrencyId = order.CurrencyId, PartnerCode = partner.Code, PartnerName = partner.Name };
            return await ReadEntityAsync(definition, new FieldAccessPolicy(new Dictionary<string, FieldAccessRule>()),
                false, asOf, filterJson, sortJson, columnJson, limit, token, query);
        }
        var financial = FinancialReports.DatasetCodes.SingleOrDefault(x => x.Value == definition.DatasetCode);
        if (financial.Key is not null)
        {
            if (Names(sortJson).Any() || Names(definition.GroupJson).Any() || ReportAggregation.Parse(definition.AggregateJson).Count != 0)
                throw new InvalidOperationException("Financial statement layouts use their defined ordering and totals. Remove custom sort, group and aggregate settings.");
            var parameters = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            using var filters = JsonDocument.Parse(filterJson);
            ReadFinancialParameters(filters.RootElement, parameters);
            var to = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var from = new DateOnly(to.Year, to.Month, 1);
            if (parameters.TryGetValue("from", out var start) && (start.ValueKind != JsonValueKind.String || !DateOnly.TryParseExact(start.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out from)))
                throw new InvalidOperationException("Financial report start date must use yyyy-MM-dd.");
            Guid? Id(string key)
            {
                if (!parameters.TryGetValue(key, out var item) || item.ValueKind == JsonValueKind.Null) return null;
                if (item.ValueKind != JsonValueKind.String || !item.TryGetGuid(out var id)) throw new InvalidOperationException("Invalid financial report dimension: " + key);
                return id;
            }
            var table = await new FinancialReports(db, new PermissionChecker(db)).RunAsync(new(financial.Key, from, to, Id("branchId"), Id("departmentId"), Id("budgetVersionId")), user, export: limit >= 100000, token: token);
            foreach (var column in Names(columnJson))
                if (!table.Columns.Contains(column, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Unknown dataset column: " + column);
            return new ReportTable(table.Columns, table.Rows.Take(limit).ToArray());
        }
        if (!Entities.TryGetValue(definition.DatasetCode, out var entityName)) throw new InvalidOperationException("Unsupported report dataset.");
        var type = db.Model.GetEntityTypes().Single(x => x.ClrType.Name == entityName).ClrType;
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, definition.RequiredResource, cancellationToken: token);
        var registryExists = await db.FieldDefinitions.AnyAsync(x => x.Resource == definition.RequiredResource, token);
        var method = GetType().GetMethod(nameof(ReadEntityAsync), BindingFlags.NonPublic | BindingFlags.Instance)!.MakeGenericMethod(type);
        return await (Task<ReportTable>)method.Invoke(this, [definition, policy, registryExists, asOf, filterJson, sortJson, columnJson, limit, token, null])!;
    }

    private static void ReadFinancialParameters(JsonElement element, IDictionary<string, JsonElement> values, int depth = 0)
    {
        if (depth > 8 || element.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Invalid financial report parameters.");
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name == "all" && property.Value.ValueKind == JsonValueKind.Array)
            { foreach (var child in property.Value.EnumerateArray()) ReadFinancialParameters(child, values, depth + 1); continue; }
            if (property.Name is not "from" and not "branchId" and not "departmentId" and not "budgetVersionId") throw new InvalidOperationException("Unknown financial parameter: " + property.Name);
            if (values.TryGetValue(property.Name, out var existing) && existing.GetRawText() != property.Value.GetRawText())
                throw new InvalidOperationException("Conflicting financial report parameters.");
            values[property.Name] = property.Value.Clone();
        }
    }

    private async Task<ReportTable> ReadEntityAsync<T>(ReportDefinition definition, FieldAccessPolicy policy, bool registry,
        DateOnly? asOf, string filterJson, string sortJson, string columnJson, int limit, CancellationToken token, IQueryable<T>? source = null) where T : class
    {
        if (source is null && new[] { filterJson, sortJson, columnJson, definition.GroupJson, definition.AggregateJson }.Any(UsesCustomFields))
            return await ReadWithCustomFieldsAsync<T>(definition, policy, registry, asOf, filterJson, sortJson, columnJson, limit, token);
        var properties = typeof(T).GetProperties().Where(x => IsScalar(x.PropertyType) && x.Name is not "PasswordHash" and not "CustomData" and not "InternalNote" and not "CreateRequestHash")
            .ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var property in properties.Values.ToArray()) properties.TryAdd(Key(property.Name), property);
        if (typeof(T).Name == "Company") properties["name"] = properties["DisplayName"];
        var fields = Names(columnJson).ToList();
        var groups = Names(definition.GroupJson).ToList();
        var aggregates = ReportAggregation.Parse(definition.AggregateJson);
        // The original demo row-count contract carried generic display metadata, not a projection.
        // It reads no display fields; canonical aggregates still validate their configured columns.
        var legacyCountOnly = groups.Count == 0 && aggregates.Count > 0 && aggregates.All(x => x.IsLegacyRowCount);
        foreach (var field in (legacyCountOnly ? [] : fields).Concat(groups).Concat(aggregates.Where(x => x.Field != "*").Select(x => x.Field)))
            if (!properties.ContainsKey(field)) throw new InvalidOperationException("Unknown dataset column: " + field);
        var aggregateMode = groups.Count > 0 || aggregates.Count > 0;
        if (fields.Count == 0) fields = properties.Values.Distinct().Where(x => !registry || policy.IsTableVisible(Key(x.Name))).Select(x => x.Name).ToList();
        if (aggregateMode) fields = groups.Concat(aggregates.Where(x => x.Field != "*").Select(x => x.Field)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var field in fields) if (!properties.ContainsKey(field)) throw new InvalidOperationException("Unknown dataset column: " + field);
        if (aggregateMode && fields.Any(x => registry && (!policy.IsTableVisible(Key(properties[x].Name)) || policy.Rules.TryGetValue(Key(properties[x].Name), out var rule) && rule.IsSensitive && !rule.CanViewUnmasked)))
            throw new InvalidOperationException("Grouping and aggregation require visible, unmasked fields.");
        fields = fields.Where(x => !registry || policy.IsTableVisible(Key(properties[x].Name))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (fields.Count == 0 && !(aggregateMode && aggregates.All(x => x.Field == "*"))) throw new InvalidOperationException("No report columns are visible for your role.");
        IQueryable<T> query = source ?? db.Set<T>().AsNoTracking();
        if (properties.TryGetValue("IsDeleted", out var deleted)) query = WhereEquals(query, deleted, false);
        if (asOf.HasValue)
        {
            var dateProperty = new[] { "PostingDate", "DocumentDate", "OrderDate", "TransactionDate", "InvoiceDate", "QuotationDate" }
                .Select(x => properties.GetValueOrDefault(x)).FirstOrDefault(x => x is not null);
            if (dateProperty is not null)
            {
                var p = Expression.Parameter(typeof(T));
                var value = Expression.Property(p, dateProperty);
                Expression upper = dateProperty.PropertyType == typeof(DateOnly)
                    ? Expression.Constant(asOf.Value) : Expression.Constant(asOf.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                var compare = dateProperty.PropertyType == typeof(DateOnly) ? Expression.LessThanOrEqual(value, upper) : Expression.LessThan(value, upper);
                query = query.Where(Expression.Lambda<Func<T, bool>>(compare, p));
            }
        }
        using (var filter = JsonDocument.Parse(filterJson))
        {
            query = ApplyFilterObject(query, properties, policy, registry, filter.RootElement);
        }
        var sorts = Names(sortJson).ToList();
        if (sorts.Count == 0) sorts.Add(properties.ContainsKey("Number") ? "Number" : properties.ContainsKey("Code") ? "Code" : "Id");
        var ordered = false;
        foreach (var sort in sorts)
        {
            var descending = sort.StartsWith('-');
            var name = sort.TrimStart('-', '+');
            if (!properties.TryGetValue(name, out var property)) throw new InvalidOperationException("Unknown sort column: " + name);
            if (registry && sorts.Count > 0 && name != "Id" &&
                (!policy.IsTableVisible(Key(property.Name)) || policy.Rules.TryGetValue(Key(property.Name), out var sortRule) && sortRule.IsSensitive && !sortRule.CanViewUnmasked))
                throw new InvalidOperationException("Sorting requires a visible, unmasked field.");
            var p = Expression.Parameter(typeof(T));
            var selector = Expression.Lambda(Expression.Property(p, property), p);
            var order = ordered ? (descending ? "ThenByDescending" : "ThenBy") : (descending ? "OrderByDescending" : "OrderBy");
            query = (IQueryable<T>)typeof(Queryable).GetMethods().Single(x => x.Name == order && x.GetParameters().Length == 2)
                .MakeGenericMethod(typeof(T), property.PropertyType).Invoke(null, [query, selector])!;
            ordered = true;
        }
        var readLimit = aggregateMode ? 100000 : limit;
        var records = await query.Take(readLimit + 1).ToListAsync(token);
        if (aggregates.Any(x => x.Operation != "count") && properties.TryGetValue("CurrencyId", out var currencyProperty) && records.Select(x => currencyProperty.GetValue(x)).Distinct().Count() > 1 && !groups.Any(g => properties[g] == currencyProperty))
            throw new InvalidOperationException("Group by CurrencyId before aggregating more than one currency.");
        if (readLimit >= 100000 && records.Count > readLimit) throw new InvalidOperationException("Report exceeds 100,000 source rows. Narrow the report filter.");
        var rows = new List<Dictionary<string, object?>>();
        foreach (var record in records.Take(readLimit))
        {
            var row = new Dictionary<string, object?>();
            foreach (var field in fields)
            {
                var property = properties[field];
                var value = property.GetValue(record);
                if (registry && policy.Rules.TryGetValue(Key(property.Name), out var rule) && rule.IsSensitive && !rule.CanViewUnmasked)
                    value = policy.ProtectTable(Key(property.Name), Convert.ToString(value, CultureInfo.InvariantCulture));
                row[field] = value;
            }
            rows.Add(row);
        }
        return aggregateMode ? ReportAggregation.Apply(new ReportTable(fields, rows), groups, aggregates, limit) : new ReportTable(fields, rows);
    }

    private static Expression TypedConstant(object? value, Type type) =>
        value is not null && Nullable.GetUnderlyingType(type) is { } underlying
            ? Expression.Convert(Expression.Constant(value, underlying), type)
            : Expression.Constant(value, type);

    private static IQueryable<T> WhereEquals<T>(IQueryable<T> query, PropertyInfo property, object? value)
    {
        var p = Expression.Parameter(typeof(T));
        return query.Where(Expression.Lambda<Func<T, bool>>(Expression.Equal(Expression.Property(p, property), TypedConstant(value, property.PropertyType)), p));
    }
    private static IQueryable<T> ApplyFilterObject<T>(IQueryable<T> query, IReadOnlyDictionary<string, PropertyInfo> properties,
        FieldAccessPolicy policy, bool registry, JsonElement filter, int depth = 0)
    {
        if (depth > 8 || filter.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Report filter must be an object with at most eight nesting levels.");
        foreach (var criterion in filter.EnumerateObject())
        {
            if (criterion.Name == "all")
            {
                if (criterion.Value.ValueKind != JsonValueKind.Array) throw new InvalidOperationException("Filter 'all' must contain an array.");
                foreach (var child in criterion.Value.EnumerateArray()) query = ApplyFilterObject(query, properties, policy, registry, child, depth + 1);
                continue;
            }
            if (!properties.TryGetValue(criterion.Name, out var property)) throw new InvalidOperationException("Unknown filter column: " + criterion.Name);
            if (registry && (!policy.IsTableVisible(Key(property.Name)) ||
                policy.Rules.TryGetValue(Key(property.Name), out var rule) && rule.IsSensitive && !rule.CanViewUnmasked))
                throw new InvalidOperationException("Filtering requires a visible, unmasked field.");
            query = ApplyFilter(query, property, criterion.Value);
        }
        return query;
    }
    private static IQueryable<T> ApplyFilter<T>(IQueryable<T> query, PropertyInfo property, JsonElement criterion)
    {
        if (criterion.ValueKind != JsonValueKind.Object) return WhereEquals(query, property, JsonSerializer.Deserialize(criterion.GetRawText(), property.PropertyType));
        var p = Expression.Parameter(typeof(T)); var member = Expression.Property(p, property);
        foreach (var op in criterion.EnumerateObject())
        {
            var value = JsonSerializer.Deserialize(op.Value.GetRawText(), property.PropertyType);
            var constant = TypedConstant(value, property.PropertyType);
            Expression comparison;
            if (op.Name == "contains" && property.PropertyType == typeof(string))
                comparison = Expression.AndAlso(Expression.NotEqual(member, Expression.Constant(null, typeof(string))), Expression.Call(member, nameof(string.Contains), Type.EmptyTypes, constant));
            else if (property.PropertyType == typeof(string) && op.Name is "gte" or "lte" or "gt" or "lt")
            {
                var compare = Expression.Call(typeof(string), nameof(string.Compare), Type.EmptyTypes, member, constant);
                comparison = op.Name switch { "gte" => Expression.GreaterThanOrEqual(compare, Expression.Constant(0)), "lte" => Expression.LessThanOrEqual(compare, Expression.Constant(0)), "gt" => Expression.GreaterThan(compare, Expression.Constant(0)), _ => Expression.LessThan(compare, Expression.Constant(0)) };
            }
            else comparison = op.Name switch { "eq" => Expression.Equal(member, constant), "ne" => Expression.NotEqual(member, constant), "gte" => Expression.GreaterThanOrEqual(member, constant), "lte" => Expression.LessThanOrEqual(member, constant), "gt" => Expression.GreaterThan(member, constant), "lt" => Expression.LessThan(member, constant), _ => throw new InvalidOperationException("Unsupported filter operator: " + op.Name) };
            query = query.Where(Expression.Lambda<Func<T, bool>>(comparison, p));
        }
        return query;
    }
    private static IEnumerable<string> Names(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidOperationException("Report columns/sort must be arrays.");
        return document.RootElement.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()! :
            x.TryGetProperty("field", out var field) ? ((x.TryGetProperty("direction", out var direction) && direction.GetString()?.Equals("desc", StringComparison.OrdinalIgnoreCase) == true) ? "-" : "") + field.GetString()! :
            throw new InvalidOperationException("Report column requires a field.")).ToArray();
    }
    private static string Key(string property) => char.ToLowerInvariant(property[0]) + property[1..];
    private static bool IsScalar(Type type) => type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(Guid) || type == typeof(DateOnly) || type == typeof(DateTime) || type == typeof(TimeOnly) || Nullable.GetUnderlyingType(type) is { } inner && IsScalar(inner);
}
