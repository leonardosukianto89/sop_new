using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOPDB.Services;

public sealed class AuditService(ApplicationDbContext db)
{
    public async Task WriteAsync(
        ClaimsPrincipal? principal,
        string action,
        string resource,
        string? entityId,
        string summary,
        object? before = null,
        object? after = null,
        bool isSensitive = false,
        string? correlationId = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default,
        bool retainFullPayload = false)
    {
        var idValue = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var actorId = Guid.TryParse(idValue, out var parsed) ? parsed : (Guid?)null;
        var actorName = principal?.FindFirstValue(ClaimTypes.Name) ?? "System";

        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorId,
            ActorName = actorName,
            Action = action,
            Resource = resource,
            EntityId = entityId,
            Summary = summary,
            BeforeJson = SerializeSafe(before, retainFullPayload),
            AfterJson = SerializeSafe(after, retainFullPayload),
            IsSensitive = isSensitive,
            CorrelationId = string.IsNullOrWhiteSpace(correlationId)
                ? Guid.NewGuid().ToString("N")
                : correlationId[..Math.Min(correlationId.Length, 100)],
            IpAddress = Limit(ipAddress, 64),
            UserAgent = Limit(userAgent, 500)
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? SerializeSafe(object? value, bool retainFullPayload)
    {
        if (value is null)
        {
            return null;
        }

        var node = JsonSerializer.SerializeToNode(value);
        Redact(node);
        var json = node?.ToJsonString(new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        const int maximumLength = 32768;
        return !retainFullPayload && json?.Length > maximumLength
            ? json[..maximumLength]
            : json;
    }

    private static void Redact(JsonNode? node)
    {
        if (node is JsonObject jsonObject)
        {
            foreach (var property in jsonObject.ToList())
            {
                if (IsSecretKey(property.Key))
                {
                    jsonObject[property.Key] = "[REDACTED]";
                }
                else
                {
                    Redact(property.Value);
                }
            }
        }
        else if (node is JsonArray jsonArray)
        {
            foreach (var child in jsonArray)
            {
                Redact(child);
            }
        }
    }

    private static bool IsSecretKey(string key) =>
        key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("credential", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("encryptionkey", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("accountnumber", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("rekening", StringComparison.OrdinalIgnoreCase);

    private static string? Limit(string? value, int maximumLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }
        return trimmed.Length <= maximumLength
            ? trimmed
            : trimmed[..maximumLength];
    }
}
