using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Purchasing;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Direct_po_relational_saves_nullable_source_and_retries_once()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true; await db.SaveChangesAsync();
            var service = DomainIntegrationEventAssertions.Atomic<IPurchasingService>(db, Service(db));
            var command = DirectCommand(seed);
            var result = await service.CreateDirectPurchaseOrderAsync(command, Principal(seed.User));
            Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
            Assert.True((await service.CreateDirectPurchaseOrderAsync(command, Principal(seed.User))).Succeeded);
            Assert.Single(db.PurchaseOrders); Assert.Null((await db.PurchaseOrderLines.SingleAsync()).PurchaseRequestLineId);
            Assert.Empty(db.PurchaseRequestPurchaseOrders);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Direct_po_audit_failure_rolls_back_header_lines_and_document_number()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true; await db.SaveChangesAsync();
            await using var failing = SspRelationalTestDatabase.OpenExisting(db, new RejectDirectPoAudit());
            var service = DomainIntegrationEventAssertions.Atomic<IPurchasingService>(failing, Service(failing));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateDirectPurchaseOrderAsync(DirectCommand(seed), Principal(seed.User)));
            Assert.Empty(await db.PurchaseOrders.AsNoTracking().ToListAsync());
            Assert.Empty(await db.PurchaseOrderLines.AsNoTracking().ToListAsync());
            Assert.Empty(db.PurchaseRequestPurchaseOrders);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class RejectDirectPoAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Summary.StartsWith("Created direct Purchase Order")))
                throw new InvalidOperationException("Injected direct PO audit failure.");
            return ValueTask.FromResult(result);
        }
    }
}
