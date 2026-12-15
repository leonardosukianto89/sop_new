using System.Security.Claims;

namespace SOPAPPLICATION.Security;

public sealed record FieldAccessRule(
    string FieldKey,
    bool TableVisible,
    int TableOrder,
    bool FormVisible,
    int FormOrder,
    bool IsReadOnly,
    bool IsSensitive,
    bool CanViewUnmasked);

public sealed class FieldAccessPolicy(
    IReadOnlyDictionary<string, FieldAccessRule> rules)
{
    public IReadOnlyDictionary<string, FieldAccessRule> Rules { get; } = rules;

    public bool IsTableVisible(string fieldKey) =>
        Rules.TryGetValue(fieldKey, out var rule) && rule.TableVisible;

    public bool IsFormVisible(string fieldKey) =>
        Rules.TryGetValue(fieldKey, out var rule) && rule.FormVisible;

    public bool CanEdit(string fieldKey) =>
        Rules.TryGetValue(fieldKey, out var rule) &&
        rule.FormVisible &&
        !rule.IsReadOnly;

    public string? Protect(string fieldKey, string? value)
    {
        if (!Rules.TryGetValue(fieldKey, out var rule) ||
            !rule.FormVisible)
        {
            return null;
        }
        if (!rule.IsSensitive || rule.CanViewUnmasked)
        {
            return value;
        }
        return FieldMasker.Mask(fieldKey, value);
    }

    public string? ProtectTable(string fieldKey, string? value)
    {
        if (!Rules.TryGetValue(fieldKey, out var rule) ||
            !rule.TableVisible)
        {
            return null;
        }
        if (!rule.IsSensitive || rule.CanViewUnmasked)
        {
            return value;
        }
        return FieldMasker.Mask(fieldKey, value);
    }
}

public static class FieldMasker
{
    public static string? Mask(string fieldKey, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (fieldKey.Contains("email", StringComparison.OrdinalIgnoreCase))
        {
            var at = value.IndexOf('@');
            if (at > 0)
            {
                var visible = value[..Math.Min(2, at)];
                return $"{visible}***{value[at..]}";
            }
        }

        var compact = value.Trim();
        var suffixLength = Math.Min(4, compact.Length);
        return new string('•', Math.Max(4, compact.Length - suffixLength)) +
               compact[^suffixLength..];
    }
}

public interface IFieldAccessService
{
    Task<FieldAccessPolicy> GetPolicyAsync(
        ClaimsPrincipal principal,
        string resource,
        bool auditUnmasked = false,
        string? contextEntityId = null,
        CancellationToken cancellationToken = default);

    Task<bool> CanEditAsync(
        ClaimsPrincipal principal,
        string resource,
        string fieldKey,
        CancellationToken cancellationToken = default);
}
