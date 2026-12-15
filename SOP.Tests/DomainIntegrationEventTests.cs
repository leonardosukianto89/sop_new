using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Raw_bootstrap_insert_followed_by_an_unrelated_audit_does_not_invent_a_domain_creation_event()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var period = await db.FiscalPeriods.FirstAsync(x => x.Status == "Open");
        var journal = new JournalEntry { Number = "BOOTSTRAP-EXAMPLE", BranchId = seed.Branch.Id, CurrencyId = seed.Currency.Id,
            FiscalPeriodId = period.Id, DocumentDate = new(2026, 7, 10), PostingDate = new(2026, 7, 10),
            CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.JournalEntries.Add(journal); await db.SaveChangesAsync();
        await new AuditService(db).WriteAsync(Principal(seed.User), "UPDATE", "GENERAL_JOURNAL", journal.Id.ToString(), "Later unrelated audit of an existing seeded example.");
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task Domain_journal_creation_emits_one_consistent_event_in_the_same_save_and_retry_does_not_duplicate_it()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        await CheckDomainJournalEventAsync(db, seed, NativeJournalService(db));
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Domain_journal_and_outbox_are_atomic_when_the_final_audited_save_fails()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await SeedAsync(db); var beforeAudit = await db.AuditLogs.CountAsync();
            var command = EventJournalCommand(seed);
            await using (var failed = SspRelationalTestDatabase.OpenExisting(db, new RejectDomainJournalAuditHash()))
                await Assert.ThrowsAsync<InvalidOperationException>(() => NativeJournalService(failed).CreateAsync(command, Principal(seed.User)));
            Assert.Empty(await db.JournalEntries.ToListAsync()); Assert.Empty(await db.OutboxMessages.ToListAsync());
            Assert.Equal(beforeAudit, await db.AuditLogs.CountAsync());
            await CheckDomainJournalEventAsync(db, seed, NativeJournalService(db));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static CreateJournalEntryCommand EventJournalCommand(SeedState seed) => new(seed.Branch.Id,
        new DateOnly(2026, 7, 10), new DateOnly(2026, 7, 10), seed.Currency.Id, "DOMAIN-EVENT-TEST",
        "Event-backed journal creation", "domain-event-journal-once");

    private static async Task CheckDomainJournalEventAsync(ApplicationDbContext db, SeedState seed, IGeneralJournalService service)
    {
        var command = EventJournalCommand(seed);
        var created = await service.CreateAsync(command, Principal(seed.User));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var message = Assert.Single(await db.OutboxMessages.ToListAsync());
        Assert.Equal("finance.general_journal.created", message.EventType); Assert.Equal("GENERAL_JOURNAL", message.AggregateResource);
        Assert.Equal(created.Id!.Value.ToString(), message.AggregateId); Assert.Equal(1, message.AggregateVersion);
        Assert.True(DomainIntegrationEvents.HasConsistentEnvelope(message));
        Assert.Equal(OutboxMessageStatuses.Pending, message.Status); Assert.Equal(0, message.AttemptCount);
        var audit = await db.AuditLogs.SingleAsync(x => x.Resource == "GENERAL_JOURNAL" && x.EntityId == message.AggregateId);
        Assert.Equal(audit.CorrelationId, message.CorrelationId);
        Assert.Equal(audit.CorrelationId, JsonNode.Parse(message.HeadersJson)!["sourceAuditCorrelationId"]!.GetValue<string>());
        Assert.True(await DomainIntegrationEventFacts.IsVerifiedAsync(db, message));
        Assert.DoesNotContain("Currency", message.PayloadJson); Assert.DoesNotContain("Description", message.PayloadJson);
        var replay = await service.CreateAsync(command, Principal(seed.User)); Assert.True(replay.Succeeded); Assert.Equal(created.Id, replay.Id);
        Assert.Single(await db.JournalEntries.ToListAsync()); Assert.Single(await db.OutboxMessages.ToListAsync());
    }

    private static IGeneralJournalService NativeJournalService(ApplicationDbContext db)
    {
        var service = DispatchProxy.Create<IGeneralJournalService, AtomicDomainService<IGeneralJournalService>>();
        var adapter = (AtomicDomainService<IGeneralJournalService>)(object)service;
        adapter.Database = db; adapter.Target = Service(db); return service;
    }

    private sealed class RejectDomainJournalAuditHash : SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data, int result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<OutboxMessage>().Any(x => x.Entity.EventType == "finance.general_journal.created"))
                throw new InvalidOperationException("Injected failure after domain document/outbox persistence, before audited transaction commit.");
            return ValueTask.FromResult(result);
        }
    }
}

public sealed class DomainIntegrationEventContractTests
{
    [Theory]
    [InlineData("finance.general_journal.created", "GENERAL_JOURNAL", "Draft")]
    [InlineData("sales.quotation.accepted", "QUOTATION", "Accepted")]
    [InlineData("sales.sales_order.confirmed", "SALES_ORDER", "Confirmed")]
    [InlineData("sales.sales_invoice.approved", "SALES_INVOICE", "Approved")]
    [InlineData("payment.payment.approved", "PAYMENT", "Approved")]
    [InlineData("payment.payment.posted", "PAYMENT", "Posted")]
    public void Domain_event_envelope_rejects_mismatched_resource_identity_version_and_transition(string eventType, string resource, string status)
    {
        var id = Guid.NewGuid();
        var message = new OutboxMessage { EventType = eventType, AggregateResource = resource, AggregateId = id.ToString(), AggregateVersion = 4,
            PayloadJson = JsonSerializer.Serialize(new { schemaVersion = 1, eventType, aggregate = new { resource, id, version = 4 }, transition = new { from = (string?)null, to = status } }) };
        Assert.True(DomainIntegrationEvents.HasConsistentEnvelope(message));
        message.AggregateResource = "INTEGRATION_API"; Assert.False(DomainIntegrationEvents.HasConsistentEnvelope(message)); message.AggregateResource = resource;
        message.AggregateId = Guid.NewGuid().ToString(); Assert.False(DomainIntegrationEvents.HasConsistentEnvelope(message)); message.AggregateId = id.ToString();
        message.AggregateVersion = 5; Assert.False(DomainIntegrationEvents.HasConsistentEnvelope(message)); message.AggregateVersion = 4;
        message.PayloadJson = "{invalid"; Assert.False(DomainIntegrationEvents.HasConsistentEnvelope(message));
        message.PayloadJson = JsonSerializer.Serialize(new { schemaVersion = 1, eventType, aggregate = new { resource, id, version = 4 }, transition = new { to = status } });
        Assert.False(DomainIntegrationEvents.HasConsistentEnvelope(message));
    }
}
