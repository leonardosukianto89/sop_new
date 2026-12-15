using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Partner_custom_create_audit_failure_rolls_back_record_indexes_number_request_and_audit_head()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var admin = await PartnerAdminAsync(db);
            await PublishAsync(db, admin, Command("segment", "Text", Version(searchable: true)) with { Resource = "BUSINESS_PARTNER" });
            var auditCount = await db.AuditLogs.CountAsync();
            var head = (await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash;
            var command = new CreateBusinessPartnerCommand(Guid.NewGuid(), "Atomic customer", "Customer", null, null, null, null,
                CustomDataPatch: """{"segment":"Retail"}""");
            await using (var failed = SspRelationalTestDatabase.OpenExisting(db, new RejectPartnerCreateAudit()))
                await Assert.ThrowsAsync<InvalidOperationException>(() => AtomicPartner(failed).CreateBusinessPartnerAsync(command, Principal(admin)));
            Assert.False(await db.BusinessPartners.AnyAsync()); Assert.False(await db.CustomFieldIndexes.AnyAsync());
            Assert.False(await db.IdempotencyKeys.AnyAsync()); Assert.False(await db.CodeSequences.AnyAsync(x => x.EntityType == "BUSINESS_PARTNER"));
            Assert.Equal(auditCount, await db.AuditLogs.CountAsync()); Assert.Equal(head, (await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);
            var recovered = await AtomicPartner(db).CreateBusinessPartnerAsync(command, Principal(admin));
            Assert.True(recovered.Succeeded, string.Join("; ", recovered.Errors ?? []));
            Assert.Equal("BP0001", recovered.Code); Assert.Single(await db.CustomFieldIndexes.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Competing_partner_custom_unique_values_from_two_accounts_commit_one_complete_record()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var admin = await PartnerAdminAsync(db); var other = User("other-partner-admin", builtin: true);
            db.Users.Add(other); await db.SaveChangesAsync();
            await PublishAsync(db, admin, Command("legacyCode", "Text", Version(searchable: true, unique: true)) with { Resource = "BUSINESS_PARTNER" });
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = new[] { admin, other }.Select(async actor =>
            {
                await using var writer = SspRelationalTestDatabase.OpenExisting(db); await start.Task;
                return await AtomicPartner(writer).CreateBusinessPartnerAsync(new(Guid.NewGuid(), actor.UserName!, "Customer", null, null, null, null,
                    CustomDataPatch: """{"legacyCode":" SHARED-001 "}"""), Principal(actor));
            }).ToArray(); start.SetResult(); var results = await Task.WhenAll(tasks);
            Assert.Single(results.Where(x => x.Succeeded)); Assert.Single(results.Where(x => !x.Succeeded));
            Assert.Single(await db.BusinessPartners.ToListAsync()); Assert.Single(await db.CustomFieldIndexes.ToListAsync());
            Assert.Single(await db.IdempotencyKeys.ToListAsync());
            Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Resource == "BUSINESS_PARTNER" && x.Action == "CREATE"));
            Assert.Equal(2, (await db.CodeSequences.AsNoTracking().SingleAsync(x => x.EntityType == "BUSINESS_PARTNER")).NextNumber);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Simultaneous_partner_custom_create_retry_returns_one_record_one_index_and_one_audit()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var admin = await PartnerAdminAsync(db);
            await PublishAsync(db, admin, Command("segment", "Text", Version(searchable: true)) with { Resource = "BUSINESS_PARTNER" });
            var command = new CreateBusinessPartnerCommand(Guid.NewGuid(), "Retry customer", "Customer", null, null, null, null,
                CustomDataPatch: """{"segment":"Retail"}""");
            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks = Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var writer = SspRelationalTestDatabase.OpenExisting(db); await start.Task;
                return await AtomicPartner(writer).CreateBusinessPartnerAsync(command, Principal(admin));
            }).ToArray(); start.SetResult(); var results = await Task.WhenAll(tasks);
            Assert.All(results, x => Assert.True(x.Succeeded, string.Join("; ", x.Errors ?? [])));
            Assert.All(results, x => Assert.Equal(command.RequestId, x.Id));
            Assert.Single(await db.BusinessPartners.ToListAsync()); Assert.Single(await db.CustomFieldIndexes.ToListAsync());
            Assert.Single(await db.IdempotencyKeys.ToListAsync());
            Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Resource == "BUSINESS_PARTNER" && x.Action == "CREATE"));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static IOperationalMasterService AtomicPartner(ApplicationDbContext db)
    {
        var service = DispatchProxy.Create<IOperationalMasterService, AtomicDomainService<IOperationalMasterService>>();
        var adapter = (AtomicDomainService<IOperationalMasterService>)(object)service;
        adapter.Target = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db)); adapter.Database = db;
        return service;
    }
    private sealed class RejectPartnerCreateAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Resource == "BUSINESS_PARTNER" && x.Entity.Action == "CREATE"))
                throw new InvalidOperationException("Injected partner create audit failure");
            return ValueTask.FromResult(result);
        }
    }
}
