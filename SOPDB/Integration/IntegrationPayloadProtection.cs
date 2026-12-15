using System.Text.Json;
using System.Text.Json.Nodes;

namespace SOPDB.Integration;

public static class IntegrationPayloadProtection
{
    public static string Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        if (value.Length > 32768) return "{\"omitted\":\"Payload exceeds the inspection limit.\"}";
        try
        {
            var node = JsonNode.Parse(value);
            Protect(node); return node?.ToJsonString() ?? "null";
        }
        catch (Exception error) when (error is JsonException or ArgumentException) { return "{\"omitted\":\"Non-JSON response body.\"}"; }
    }

    private static void Protect(JsonNode? node)
    {
        if (node is JsonObject fields)
            foreach (var field in fields.ToList())
            {
                var key = field.Key.Replace("_", "").Replace("-", "").ToLowerInvariant();
                if (new[] { "password", "secret", "token", "apikey", "authorization", "signature", "credential", "accountnumber", "rekening" }.Any(key.Contains))
                    fields[field.Key] = "[masked]";
                else Protect(field.Value);
            }
        else if (node is JsonArray array) foreach (var item in array) Protect(item);
    }
}
