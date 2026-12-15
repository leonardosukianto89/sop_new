using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

public sealed record DomainIntegrationEventFact(AuditLog Audit, Guid SourceId, long Version, string Status, string? PreviousStatus, string Number, long CurrentVersion);

// Historical events describe the version in the committed audit snapshot. The
// source may since have progressed; its current status must not invent history.
public static class DomainIntegrationEventFacts
{
    public static string Action(DomainIntegrationEventDefinition definition) => definition.CreatedOnly ? "CREATE" :
        definition.TargetStatus == "Accepted" ? "ACCEPT" : definition.TargetStatus == "Posted" ? "POST" : "APPROVE";
    public static string[] Actions(DomainIntegrationEventDefinition definition) => definition.Resource == "SALES_ORDER"
        ? ["SUBMIT", "APPROVE"] : [Action(definition)];

    public static async Task<DomainIntegrationEventFact?> ReadAsync(ApplicationDbContext db, DomainIntegrationEventDefinition definition, AuditLog audit, CancellationToken token = default)
    {
        if (audit.Resource != definition.Resource || !Actions(definition).Contains(audit.Action) ||
            !Guid.TryParse(audit.EntityId, out var id) || !Snapshot(audit.AfterJson, id, out var version, out var status) ||
            version < 1 || (definition.CreatedOnly ? version != 1 : status != definition.TargetStatus)) return null;
        var current = await CurrentAsync(db, definition.Resource, id, token);
        if (current is null || current.Value.Version < version) return null;
        Snapshot(audit.BeforeJson, id, out _, out var before);
        return new(audit, id, version, status!, before, current.Value.Number, current.Value.Version);
    }

    public static async Task<bool> IsVerifiedAsync(ApplicationDbContext db, OutboxMessage message, CancellationToken token = default)
    {
        var definition = DomainIntegrationEvents.Definitions.FirstOrDefault(x => x.EventType == message.EventType);
        if (definition is null || !DomainIntegrationEvents.HasConsistentEnvelope(message) ||
            !Guid.TryParse(message.AggregateId, out var id) || message.EventId != DomainIntegrationEvents.EventId(definition.EventType, id, message.AggregateVersion)) return false;
        var actions = Actions(definition);
        var audits = await db.AuditLogs.AsNoTracking().Where(x => x.Resource == definition.Resource && x.EntityId == message.AggregateId &&
            actions.Contains(x.Action) && x.CorrelationId == message.CorrelationId).ToListAsync(token);
        foreach (var audit in audits)
        {
            var fact = await ReadAsync(db, definition, audit, token);
            if (fact?.Version == message.AggregateVersion && DomainIntegrationEvents.CanonicalUtc(audit.CreatedAt) == DomainIntegrationEvents.CanonicalUtc(message.OccurredAt))
            {
                using var payload = JsonDocument.Parse(message.PayloadJson);
                return payload.RootElement.GetProperty("transition").GetProperty("from").GetString() == fact.PreviousStatus &&
                    payload.RootElement.GetProperty("transition").GetProperty("to").GetString() == fact.Status;
            }
        }
        return false;
    }

    private static bool Snapshot(string? json, Guid id, out long version, out string? status)
    {
        version = 0; status = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            foreach (var candidate in new[] { root }.Concat(root.ValueKind == JsonValueKind.Object ? root.EnumerateObject()
                         .Where(x => x.Name is "Quotation" or "SalesOrder" or "SalesInvoice" or "Payment" or "Journal" or "Original")
                         .Select(x => x.Value) : []))
                if (candidate.ValueKind == JsonValueKind.Object && candidate.TryGetProperty("Id", out var key) && key.TryGetGuid(out var actual) && actual == id &&
                    candidate.TryGetProperty("Version", out var v) && v.TryGetInt64(out version) && candidate.TryGetProperty("Status", out var s))
                { status = s.GetString(); return status is not null; }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException) { }
        return false;
    }

    private static async Task<(string Number, long Version)?> CurrentAsync(ApplicationDbContext db, string resource, Guid id, CancellationToken token)
    {
        var rows = resource switch
        {
            "GENERAL_JOURNAL" => await db.JournalEntries.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.Number, x.Version }).ToListAsync(token),
            "QUOTATION" => await db.Quotations.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.Number, x.Version }).ToListAsync(token),
            "SALES_ORDER" => await db.SalesOrders.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.Number, x.Version }).ToListAsync(token),
            "SALES_INVOICE" => await db.SalesInvoices.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.Number, x.Version }).ToListAsync(token),
            "PAYMENT" => await db.Payments.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.Number, x.Version }).ToListAsync(token),
            _ => null
        };
        var row = rows?.SingleOrDefault(); return row is null ? null : (row.Number, row.Version);
    }
}
