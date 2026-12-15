using Microsoft.EntityFrameworkCore;
using SOPDB.Integration;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private sealed record PendingDomainEvent(object Source, DomainIntegrationEventDefinition Definition, Guid Id, long Version, string? Before, string Status);
    private readonly Dictionary<string, PendingDomainEvent> pendingDomainEvents = new(StringComparer.Ordinal);
    // Only initial demo bootstrap sets this scoped metadata. Ordinary commands
    // never acquire simulated failure behavior from global configuration.
    internal IReadOnlyDictionary<string, string> DemoIntegrationEventScenarios { get; set; } = new Dictionary<string, string>();

    private async Task CaptureDomainIntegrationEventsAsync(CancellationToken token)
    {
        var audits = ChangeTracker.Entries<AuditLog>().Where(x => x.State == EntityState.Added)
            .Select(x => x.Entity).Where(x => !x.Action.StartsWith("VIEW", StringComparison.OrdinalIgnoreCase)).ToList();
        // A domain command can save the document before it appends its audit.
        // Retain the actual transition until that audit is saved in the same
        // enclosing transaction. Bootstrap inserts have no mutation audit.
        var canDefer = !string.IsNullOrWhiteSpace(ScopeCommandResource) &&
            (!Database.IsRelational() || Database.CurrentTransaction is not null);
        foreach (var pending in pendingDomainEvents.Where(x => Entry(x.Value.Source).State == EntityState.Detached).ToList())
            pendingDomainEvents.Remove(pending.Key);
        if (audits.Count == 0 && !canDefer) return;
        var staged = new List<OutboxMessage>();
        foreach (var entry in ChangeTracker.Entries().Where(x => x.State is EntityState.Added or EntityState.Modified).ToList())
        {
            var source = entry.Entity switch
            {
                JournalEntry x => (Resource: "GENERAL_JOURNAL", x.Id, x.Version, x.Status),
                Quotation x => (Resource: "QUOTATION", x.Id, x.Version, x.Status),
                SalesOrder x => (Resource: "SALES_ORDER", x.Id, x.Version, x.Status),
                SalesInvoice x => (Resource: "SALES_INVOICE", x.Id, x.Version, x.Status),
                Payment x => (Resource: "PAYMENT", x.Id, x.Version, x.Status),
                _ => default
            };
            if (source.Resource is null) continue;
            if (!canDefer && !audits.Any(x => x.Resource == source.Resource &&
                    string.Equals(x.EntityId, source.Id.ToString(), StringComparison.OrdinalIgnoreCase))) continue;
            var added = entry.State == EntityState.Added;
            var before = added ? null : entry.OriginalValues.GetValue<string>("Status");
            foreach (var definition in DomainIntegrationEvents.Definitions.Where(x => x.Resource == source.Resource))
            {
                if (definition.CreatedOnly ? !added : source.Status != definition.TargetStatus || before == source.Status) continue;
                var sourceAudits = audits.Where(x => x.Resource == definition.Resource &&
                    string.Equals(x.EntityId, source.Id.ToString(), StringComparison.OrdinalIgnoreCase)).ToList();
                if (sourceAudits.Count > 0 && !sourceAudits.Any(x => DomainIntegrationEventFacts.Actions(definition).Contains(x.Action))) continue;
                var id = DomainIntegrationEvents.EventId(definition.EventType, source.Id, source.Version);
                pendingDomainEvents.TryAdd(id, new(entry.Entity, definition, source.Id, source.Version, before, source.Status));
            }
        }
        foreach (var pending in pendingDomainEvents.ToList())
        {
            var fact = pending.Value;
            var audit = audits.LastOrDefault(x => x.Resource == fact.Definition.Resource &&
                string.Equals(x.EntityId, fact.Id.ToString(), StringComparison.OrdinalIgnoreCase) &&
                DomainIntegrationEventFacts.Actions(fact.Definition).Contains(x.Action));
            if (audit is null)
            {
                if (audits.Any(x => x.Resource == fact.Definition.Resource && string.Equals(x.EntityId, fact.Id.ToString(), StringComparison.OrdinalIgnoreCase)))
                    pendingDomainEvents.Remove(pending.Key);
                continue;
            }
            if (!OutboxMessages.Local.Any(x => x.EventId == pending.Key) &&
                !await OutboxMessages.AsNoTracking().AnyAsync(x => x.EventId == pending.Key, token))
                staged.Add(DomainIntegrationEvents.Create(fact.Definition, fact.Id, fact.Version, fact.Before, fact.Status, audit,
                    DemoIntegrationEventScenarios.GetValueOrDefault(fact.Definition.EventType)));
            pendingDomainEvents.Remove(pending.Key);
        }
        OutboxMessages.AddRange(staged);
    }
}
