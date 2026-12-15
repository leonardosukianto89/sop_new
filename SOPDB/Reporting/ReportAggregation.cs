using System.Globalization;
using System.Text.Json;

namespace SOPDB.Reporting;

public sealed record ReportAggregate(string Field, string Operation, string Alias, bool IsLegacyRowCount = false);
public static class ReportAggregation
{
    public static IReadOnlyList<ReportAggregate> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidOperationException("Aggregate must be an array.");
        var result = new List<ReportAggregate>();
        foreach (var value in document.RootElement.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("field", out var fieldValue) || fieldValue.ValueKind != JsonValueKind.String)
                throw new InvalidOperationException("Aggregate requires a field and operation.");
            var field = fieldValue.GetString() ?? "";
            var hasOperation = value.TryGetProperty("operation", out var operationValue);
            var hasLegacyOperator = value.TryGetProperty("operator", out var legacyOperator);
            if ((!hasOperation && !hasLegacyOperator) || hasOperation && operationValue.ValueKind != JsonValueKind.String || hasLegacyOperator && legacyOperator.ValueKind != JsonValueKind.String)
                throw new InvalidOperationException("Aggregate requires a string operation.");
            var operation = (hasOperation ? operationValue.GetString() : legacyOperator.GetString())?.ToLowerInvariant() ?? "";
            if (hasOperation && hasLegacyOperator && !string.Equals(operation, legacyOperator.GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Aggregate operation and operator conflict.");
            // Existing demo definitions use this spelling for a row count, not a dataset column.
            var legacyRowCount = !hasOperation && hasLegacyOperator && field == "count" && operation == "count";
            if (legacyRowCount) field = "*";
            if (operation is not "sum" and not "count" and not "min" and not "max" and not "average" || field.Length == 0 || field == "*" && operation != "count") throw new InvalidOperationException("Invalid aggregate field or operation.");
            if (value.TryGetProperty("alias", out var aliasValue) && aliasValue.ValueKind != JsonValueKind.String)
                throw new InvalidOperationException("Aggregate alias must be a string.");
            var alias = value.TryGetProperty("alias", out var a) ? a.GetString() ?? "" : operation + "_" + field;
            if (alias.Length == 0 || alias.Length > 80 || result.Any(x => string.Equals(x.Alias, alias, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Aggregate alias must be unique and at most 80 characters.");
            result.Add(new(field, operation, alias, legacyRowCount));
        }
        return result;
    }

    public static ReportTable Apply(ReportTable table, IReadOnlyList<string> groups, IReadOnlyList<ReportAggregate> aggregates, int limit)
    {
        if (groups.Count != groups.Distinct(StringComparer.OrdinalIgnoreCase).Count() || aggregates.Any(x => groups.Contains(x.Alias, StringComparer.OrdinalIgnoreCase))) throw new InvalidOperationException("Grouping columns and aggregate aliases must be unique.");
        foreach (var field in groups.Concat(aggregates.Where(x => x.Field != "*").Select(x => x.Field)))
            if (!table.Columns.Contains(field, StringComparer.OrdinalIgnoreCase)) throw new InvalidOperationException("Unknown grouping/aggregate field: " + field);
        var rows = new List<Dictionary<string, object?>>();
        // JSON serializes the tuple of typed values without delimiter collisions.
        foreach (var group in table.Rows.GroupBy(x => JsonSerializer.Serialize(groups.Select(g => x[g]).ToArray())))
        {
            var row = groups.ToDictionary(x => x, x => group.First()[x]);
            foreach (var aggregate in aggregates)
            {
                var values = aggregate.Field == "*" ? [] : group.Select(x => x[aggregate.Field]).Where(x => x is not null).ToList();
                object? result = aggregate.Operation == "count" ? aggregate.Field == "*" ? group.Count() : values.Count : AggregateNumbers(values, aggregate.Operation);
                row[aggregate.Alias] = result;
            }
            rows.Add(row);
        }
        if (groups.Count == 0 && rows.Count == 0) rows.Add(aggregates.ToDictionary(x => x.Alias, x => (object?)(x.Operation is "count" or "sum" ? 0m : null)));
        return new(groups.Concat(aggregates.Select(x => x.Alias)).ToArray(), rows.Take(limit).ToArray());
    }

    private static object? AggregateNumbers(IReadOnlyList<object?> values, string operation)
    {
        if (values.Count == 0) return operation == "sum" ? 0m : null;
        if (values.Any(x => x is not decimal and not int and not long and not short and not byte and not double and not float)) throw new InvalidOperationException("Numeric aggregate requires numeric values.");
        var numbers = values.Select(x => Convert.ToDecimal(x, CultureInfo.InvariantCulture)).ToArray();
        return operation switch { "sum" => numbers.Sum(), "average" => numbers.Average(), "min" => numbers.Min(), "max" => numbers.Max(), _ => throw new InvalidOperationException("Unsupported aggregate.") };
    }
}
