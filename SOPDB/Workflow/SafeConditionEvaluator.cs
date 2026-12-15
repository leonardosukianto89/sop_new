using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SOPDB.Workflow;

public static partial class SafeConditionEvaluator
{
    private const int MaximumLength = 32 * 1024;
    private const int MaximumDepth = 8;
    private const int MaximumClauses = 50;

    private static readonly HashSet<string> Operators =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Equals",
            "NotEquals",
            "GreaterThan",
            "GreaterThanOrEqual",
            "LessThan",
            "LessThanOrEqual",
            "In",
            "Contains",
            "IsEmpty",
            "IsNotEmpty"
        };

    public static ConditionValidationResult Validate(string? conditionJson)
    {
        try
        {
            using var document = Parse(conditionJson);
            var clauses = 0;
            ValidateNode(document.RootElement, 0, ref clauses);
            return new(true, null);
        }
        catch (Exception exception)
            when (exception is JsonException or InvalidDataException)
        {
            return new(false, exception.Message);
        }
    }

    public static ConditionEvaluationResult Evaluate(
        string? conditionJson,
        string contextJson)
    {
        try
        {
            using var condition = Parse(conditionJson);
            using var context = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(contextJson) ? "{}" : contextJson,
                new JsonDocumentOptions { MaxDepth = 16 });
            if (context.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(
                    "Context workflow harus berupa JSON object.");
            }
            var clauses = 0;
            ValidateNode(condition.RootElement, 0, ref clauses);
            return new(
                true,
                EvaluateNode(condition.RootElement, context.RootElement),
                null);
        }
        catch (Exception exception)
            when (exception is JsonException or InvalidDataException)
        {
            return new(false, false, exception.Message);
        }
    }

    private static JsonDocument Parse(string? json)
    {
        var normalized = string.IsNullOrWhiteSpace(json)
            ? "{}"
            : json.Trim();
        if (normalized.Length > MaximumLength)
        {
            throw new InvalidDataException(
                $"Condition JSON maksimum {MaximumLength} karakter.");
        }
        return JsonDocument.Parse(
            normalized,
            new JsonDocumentOptions { MaxDepth = MaximumDepth + 2 });
    }

    private static void ValidateNode(
        JsonElement node,
        int depth,
        ref int clauses)
    {
        if (depth > MaximumDepth)
        {
            throw new InvalidDataException(
                $"Condition maksimum {MaximumDepth} tingkat.");
        }
        if (node.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException(
                "Setiap node condition harus berupa JSON object.");
        }
        if (!node.EnumerateObject().Any())
        {
            return;
        }

        if (node.TryGetProperty("all", out var all) ||
            node.TryGetProperty("any", out all))
        {
            if (all.ValueKind != JsonValueKind.Array ||
                all.GetArrayLength() == 0)
            {
                throw new InvalidDataException(
                    "Operator all/any memerlukan array yang tidak kosong.");
            }
            foreach (var child in all.EnumerateArray())
            {
                ValidateNode(child, depth + 1, ref clauses);
            }
            return;
        }
        if (node.TryGetProperty("not", out var not))
        {
            ValidateNode(not, depth + 1, ref clauses);
            return;
        }

        clauses++;
        if (clauses > MaximumClauses)
        {
            throw new InvalidDataException(
                $"Condition maksimum {MaximumClauses} clause.");
        }
        if (!node.TryGetProperty("field", out var fieldNode) ||
            fieldNode.ValueKind != JsonValueKind.String ||
            !FieldPattern().IsMatch(fieldNode.GetString()!))
        {
            throw new InvalidDataException(
                "Clause condition memerlukan field path yang valid.");
        }
        if (!node.TryGetProperty("operator", out var operatorNode) ||
            operatorNode.ValueKind != JsonValueKind.String ||
            !Operators.Contains(operatorNode.GetString()!))
        {
            throw new InvalidDataException(
                "Operator condition tidak didukung.");
        }
        var operation = operatorNode.GetString()!;
        if (operation is not "IsEmpty" and not "IsNotEmpty" &&
            !node.TryGetProperty("value", out _))
        {
            throw new InvalidDataException(
                $"Operator {operation} memerlukan value.");
        }
    }

    private static bool EvaluateNode(
        JsonElement node,
        JsonElement context)
    {
        if (!node.EnumerateObject().Any())
        {
            return true;
        }
        if (node.TryGetProperty("all", out var all))
        {
            return all.EnumerateArray().All(x => EvaluateNode(x, context));
        }
        if (node.TryGetProperty("any", out var any))
        {
            return any.EnumerateArray().Any(x => EvaluateNode(x, context));
        }
        if (node.TryGetProperty("not", out var not))
        {
            return !EvaluateNode(not, context);
        }

        var field = node.GetProperty("field").GetString()!;
        var operation = node.GetProperty("operator").GetString()!;
        var found = TryResolve(context, field, out var actual);
        if (operation.Equals("IsEmpty", StringComparison.OrdinalIgnoreCase))
        {
            return !found || IsEmpty(actual);
        }
        if (operation.Equals("IsNotEmpty", StringComparison.OrdinalIgnoreCase))
        {
            return found && !IsEmpty(actual);
        }
        if (!found)
        {
            return false;
        }
        var expected = node.GetProperty("value");
        return operation.ToUpperInvariant() switch
        {
            "EQUALS" => Equal(actual, expected),
            "NOTEQUALS" => !Equal(actual, expected),
            "GREATERTHAN" => Compare(actual, expected) > 0,
            "GREATERTHANOREQUAL" => Compare(actual, expected) >= 0,
            "LESSTHAN" => Compare(actual, expected) < 0,
            "LESSTHANOREQUAL" => Compare(actual, expected) <= 0,
            "IN" => expected.ValueKind == JsonValueKind.Array &&
                    expected.EnumerateArray().Any(x => Equal(actual, x)),
            "CONTAINS" => Contains(actual, expected),
            _ => false
        };
    }

    private static bool TryResolve(
        JsonElement context,
        string path,
        out JsonElement value)
    {
        value = context;
        foreach (var segment in path.Split('.'))
        {
            if (value.ValueKind != JsonValueKind.Object)
            {
                value = default;
                return false;
            }
            var found = false;
            foreach (var property in value.EnumerateObject())
            {
                if (!property.Name.Equals(
                        segment,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                value = property.Value;
                found = true;
                break;
            }
            if (!found)
            {
                value = default;
                return false;
            }
        }
        return true;
    }

    private static bool Equal(JsonElement left, JsonElement right)
    {
        if (TryDecimal(left, out var leftNumber) &&
            TryDecimal(right, out var rightNumber))
        {
            return leftNumber == rightNumber;
        }
        if (left.ValueKind is JsonValueKind.True or JsonValueKind.False &&
            right.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return left.GetBoolean() == right.GetBoolean();
        }
        return Text(left).Equals(
            Text(right),
            StringComparison.OrdinalIgnoreCase);
    }

    private static int Compare(JsonElement left, JsonElement right)
    {
        if (TryDecimal(left, out var leftNumber) &&
            TryDecimal(right, out var rightNumber))
        {
            return leftNumber.CompareTo(rightNumber);
        }
        if (DateTimeOffset.TryParse(
                Text(left),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var leftDate) &&
            DateTimeOffset.TryParse(
                Text(right),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var rightDate))
        {
            return leftDate.CompareTo(rightDate);
        }
        return string.Compare(
            Text(left),
            Text(right),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool Contains(JsonElement actual, JsonElement expected)
    {
        if (actual.ValueKind == JsonValueKind.Array)
        {
            return actual.EnumerateArray().Any(x => Equal(x, expected));
        }
        return Text(actual).Contains(
            Text(expected),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryDecimal(
        JsonElement element,
        out decimal value)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetDecimal(out value);
        }
        return decimal.TryParse(
            Text(element),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out value);
    }

    private static bool IsEmpty(JsonElement element) =>
        element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ||
        element.ValueKind == JsonValueKind.String &&
        string.IsNullOrWhiteSpace(element.GetString()) ||
        element.ValueKind == JsonValueKind.Array &&
        element.GetArrayLength() == 0;

    private static string Text(JsonElement element) =>
        element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? string.Empty
            : element.GetRawText();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*){0,7}$")]
    private static partial Regex FieldPattern();
}

public sealed record ConditionValidationResult(bool IsValid, string? Error);
public sealed record ConditionEvaluationResult(
    bool Succeeded,
    bool IsMatch,
    string? Error);
