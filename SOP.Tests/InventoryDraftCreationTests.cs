using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData("stock-count")] [InlineData("adjustment")] [InlineData("transfer")]
    public async Task Draft_creation_saves_three_lines_with_audit_and_idempotent_retry(string type)
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db);
        var first = new Product { Code = "QA-DRAFT-2", Name = "Draft 2", IsInventoryItem = true, IsActive = true };
        var second = new Product { Code = "QA-DRAFT-3", Name = "Draft 3", IsInventoryItem = true, IsActive = true };
        var reason = SeedReason(db, "Increase", false); db.AddRange(first, second); await db.SaveChangesAsync();
        var command = new CreateInventoryDraftCommand(type, seed.Warehouse.Id, type == "transfer" ? seed.DestinationWarehouse.Id : null,
            type == "adjustment" ? reason.Id : null, new(2026, 11, 1), "QA three lines", "Full", "Snapshot", false,
            [new(seed.Product.Id, 1, 1000), new(first.Id, 1, 1000), new(second.Id, 1, 1000)], Guid.NewGuid());
        var service = Service(db); var created = await service.CreateDraftAsync(command, Principal(seed.User));
        Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        Assert.Equivalent(created, await service.CreateDraftAsync(command, Principal(seed.User)));
        Assert.False((await service.CreateDraftAsync(command with { Note = "Different request" }, Principal(seed.User))).Succeeded);
        Assert.Single(await db.AuditLogs.ToListAsync()); Assert.Single(await db.IdempotencyKeys.ToListAsync());
        if (type == "stock-count") { Assert.Equal("Draft", (await db.InventoryStockCounts.SingleAsync()).Status); Assert.Equal(3, await db.InventoryStockCountLines.CountAsync()); Assert.Equal(10, (await db.InventoryStockCountLines.OrderBy(x => x.LineNumber).FirstAsync()).SystemQuantity); }
        if (type == "adjustment") { Assert.Equal("Draft", (await db.InventoryAdjustments.SingleAsync()).Status); Assert.Equal(3, await db.InventoryAdjustmentLines.CountAsync()); Assert.Equal(3000, await db.InventoryAdjustmentLines.SumAsync(x => x.UnitCost * x.AdjustedQuantity)); }
        if (type == "transfer") { Assert.Equal("Draft", (await db.InventoryTransfers.SingleAsync()).Status); Assert.Equal(3, await db.InventoryTransferLines.CountAsync()); }
        Assert.Equal(10, (await db.StockBalances.SingleAsync()).OnHandQuantity); Assert.Empty(await db.StockLedgerEntries.ToListAsync()); Assert.Empty(await db.JournalEntries.ToListAsync());
    }

    [Theory]
    [InlineData("stock-count")] [InlineData("adjustment")] [InlineData("transfer")]
    public async Task Draft_invalid_product_does_not_save_partial_header_or_number(string type)
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db); var reason = SeedReason(db, "Increase", false); await db.SaveChangesAsync();
        var result = await Service(db).CreateDraftAsync(new(type, seed.Warehouse.Id, seed.DestinationWarehouse.Id, reason.Id,
            new(2026, 11, 1), "QA invalid", "Full", "Snapshot", false, [new(Guid.NewGuid(), 1, 1000)], Guid.NewGuid()), Principal(seed.User));
        Assert.False(result.Succeeded); Assert.Empty(await db.InventoryStockCounts.ToListAsync()); Assert.Empty(await db.InventoryAdjustments.ToListAsync());
        Assert.Empty(await db.InventoryTransfers.ToListAsync()); Assert.Empty(await db.TransactionSequences.ToListAsync()); Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Draft_create_audit_failure_rolls_back_header_lines_and_sequence()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); await using var failure = SspRelationalTestDatabase.OpenExisting(db, new RejectReservationAudit());
            var service = DispatchProxy.Create<IInventoryPostingService, AtomicDomainService<IInventoryPostingService>>();
            var adapter = (AtomicDomainService<IInventoryPostingService>)(object)service; adapter.Database = failure; adapter.Target = Service(failure);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateDraftAsync(new("stock-count", seed.Warehouse.Id, null, null,
                new(2026, 11, 1), "QA rollback", "Full", "Snapshot", false, [new(seed.Product.Id, 1, 0)], Guid.NewGuid()), Principal(seed.User)));
            db.ChangeTracker.Clear(); Assert.Empty(await db.InventoryStockCounts.ToListAsync()); Assert.Empty(await db.InventoryStockCountLines.ToListAsync());
            Assert.Empty(await db.TransactionSequences.ToListAsync()); Assert.Empty(await db.IdempotencyKeys.ToListAsync()); Assert.Empty(await db.AuditLogs.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
