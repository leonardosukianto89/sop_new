using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

public sealed record DomainIntegrationEventDefinition(string EventType, string Resource, string? TargetStatus, bool CreatedOnly = false);

// The same descriptors drive transaction capture, validation and demo preparation.
public static class DomainIntegrationEvents
{
    public static IReadOnlyList<DomainIntegrationEventDefinition> Definitions { get; } = Array.AsReadOnly(new[]
    {
        new DomainIntegrationEventDefinition("finance.general_journal.created", "GENERAL_JOURNAL", null, true),
        new DomainIntegrationEventDefinition("sales.quotation.accepted", "QUOTATION", "Accepted"),
        new DomainIntegrationEventDefinition("sales.sales_order.confirmed", "SALES_ORDER", "Confirmed"),
        new DomainIntegrationEventDefinition("sales.sales_invoice.approved", "SALES_INVOICE", "Approved"),
        new DomainIntegrationEventDefinition("payment.payment.approved", "PAYMENT", "Approved"),
        new DomainIntegrationEventDefinition("payment.payment.posted", "PAYMENT", "Posted")
    });

    public static string? ExpectedResource(string eventType) => Definitions.FirstOrDefault(x => x.EventType.Equals(eventType, StringComparison.OrdinalIgnoreCase))?.Resource;

    public static string EventId(string eventType, Guid id, long version) => "domain-" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(eventType + ":" + id.ToString("N") + ":" + version)));

    public static DateTime CanonicalUtc(DateTime value)
    {
        var utc = value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
        return new DateTime(utc.Ticks - utc.Ticks % 10, DateTimeKind.Utc);
    }

    internal static OutboxMessage Create(DomainIntegrationEventDefinition definition, Guid id, long version,
        string? previousStatus, string status, AuditLog audit, string? demoScenario = null)
    {
        if (id == Guid.Empty || version < 1) throw new InvalidOperationException("Domain event source identity/version is invalid.");
        if (demoScenario is not null and not "transient" and not "dead-letter") throw new InvalidOperationException("Unknown bootstrap delivery scenario.");
        var occurred = CanonicalUtc(audit.CreatedAt);
        return new()
        {
            EventId = EventId(definition.EventType, id, version), EventType = definition.EventType,
            AggregateResource = definition.Resource, AggregateId = id.ToString(), AggregateVersion = version,
            OccurredAt = occurred, AvailableAt = occurred, CorrelationId = audit.CorrelationId,
            // Keep business field values out of the generic event. Consumers can
            // retrieve an authorized document through the normal scoped API.
            PayloadJson = JsonSerializer.Serialize(new
            {
                schemaVersion = 1, eventType = definition.EventType,
                aggregate = new { resource = definition.Resource, id, version },
                transition = new { from = previousStatus, to = status }
            }),
            HeadersJson = demoScenario is null
                ? JsonSerializer.Serialize(new { source = "domain", sourceAuditCorrelationId = audit.CorrelationId })
                : JsonSerializer.Serialize(new { source = "domain", sourceAuditCorrelationId = audit.CorrelationId, demoScenario })
        };
    }

    public static bool HasConsistentEnvelope(OutboxMessage message)
    {
        if (ExpectedResource(message.EventType) != message.AggregateResource) return false;
        try
        {
            using var document = JsonDocument.Parse(message.PayloadJson);
            var root = document.RootElement;
            if (root.GetProperty("schemaVersion").GetInt32() != 1 || root.GetProperty("eventType").GetString() != message.EventType) return false;
            var aggregate = root.GetProperty("aggregate");
            var definition = Definitions.Single(x => x.EventType == message.EventType);
            var transition = root.GetProperty("transition");
            if (transition.GetProperty("from").ValueKind is not (JsonValueKind.Null or JsonValueKind.String) ||
                transition.GetProperty("to").ValueKind != JsonValueKind.String) return false;
            if (!definition.CreatedOnly && transition.GetProperty("to").GetString() != definition.TargetStatus) return false;
            return aggregate.GetProperty("resource").GetString() == message.AggregateResource &&
                aggregate.GetProperty("id").GetGuid().ToString() == message.AggregateId &&
                aggregate.GetProperty("version").GetInt64() == message.AggregateVersion && message.AggregateVersion > 0;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { return false; }
    }
}
