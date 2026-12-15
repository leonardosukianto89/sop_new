using System.Text.Json;
using System.Text.Json.Nodes;
using SOPAPPLICATION.Security;

namespace SOPDB.Services;

public static class CustomFieldAuditProjection
{
    public static string? Protect(string? json, FieldAccessPolicy policy)
    {
        if (string.IsNullOrWhiteSpace(json)) return json;
        try
        {
            if (JsonNode.Parse(json) is not JsonObject root) return null;
            foreach (var entry in root.ToArray().Where(x => x.Key.Equals("CustomFields", StringComparison.OrdinalIgnoreCase)))
            {
                if (entry.Value is not JsonObject fields) { root.Remove(entry.Key); continue; }
                foreach (var field in fields.ToArray())
                {
                    var key = "custom." + field.Key;
                    if (!policy.Rules.TryGetValue(key, out var rule) || !rule.FormVisible) fields.Remove(field.Key);
                    else if (rule.IsSensitive && !rule.CanViewUnmasked)
                        fields[field.Key] = FieldMasker.Mask(key, field.Value?.ToString());
                }
            }
            return root.ToJsonString();
        }
        catch (JsonException) { return null; }
    }
}
