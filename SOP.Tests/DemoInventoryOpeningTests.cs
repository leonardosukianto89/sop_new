using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMIGRATOR;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_demo_opening_import_reconciles_units_physical_ledger_layers_and_branch_control_without_changing_stock_or_value()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await OpeningFixtureAsync(db);var actor = fixture.Seed.User.Id;
            var beforeLedger = await db.StockLedgerEntries.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Quantity, x.UnitCost, x.IdempotencyKey }).ToArrayAsync();
            var preview = await DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date);
            Assert.Equal(preview.Hash, (await DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date)).Hash);
            Assert.Single(preview.OpeningFacts);Assert.Equal(2, preview.OpeningFacts[0].Quantity);Assert.Equal(3, preview.Units.Length);Assert.Equal(2, preview.Units.Count(x => x.IsNew));
            Assert.Equal(fixture.Seed.Warehouse.Id, preview.Units.Single(x => !x.IsNew).WarehouseId);Assert.Single(preview.Journals);
            Assert.Equal(600, preview.Journals[0].Difference);Assert.Equal(2, await db.StockLedgerEntries.CountAsync());Assert.Single(await db.StockLotSerials.ToListAsync());
            var result = await DemoInventoryOpeningMaintenance.ApplyAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date, preview.Hash, "Reconcile imported demo opening fixture", true);
            Assert.True(result.Changed);Assert.Equal(3, result.OnHand);Assert.Equal(600, result.CarryingValue);Assert.Single(result.JournalIds);
            db.ChangeTracker.Clear();var balance = await db.StockBalances.SingleAsync();Assert.Equal(3, balance.OnHandQuantity);Assert.Equal(0, balance.InTransitQuantity);
            var units = await db.StockLotSerials.ToListAsync();Assert.Equal(3, units.Count);Assert.All(units, x => { Assert.Equal(1, x.Quantity);Assert.Equal(200, x.UnitCost);Assert.Equal(fixture.Seed.Warehouse.Id, x.WarehouseId); });
            Assert.Equal(600, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));Assert.Equal(3, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
            Assert.False(await db.InventoryCostLayers.AnyAsync(x => x.RemainingQuantity > 0 && x.StockLotSerialId == null));
            var identifiers = await db.StockSerialIdentifiers.Where(x => x.IdentifierType == "IMEI").ToListAsync();Assert.Equal(4, identifiers.Count);
            Assert.Equal(4, identifiers.Select(x => x.Value).Distinct().Count());Assert.All(identifiers, x => { Assert.Equal(15, x.Value.Length);Assert.StartsWith("999", x.Value); });
            Assert.Equal(3, await db.StockUnitEvents.CountAsync());Assert.Empty(await db.StockUnitSales.ToListAsync());
            Assert.All(await db.StockUnitEvents.ToListAsync(), x => Assert.Equal(fixture.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), x.EffectiveAt));
            foreach (var old in beforeLedger)
            { var current = await db.StockLedgerEntries.AsNoTracking().SingleAsync(x => x.Id == old.Id);Assert.Equal(old.Quantity, current.Quantity);Assert.Equal(old.UnitCost, current.UnitCost);Assert.Equal(old.IdempotencyKey, current.IdempotencyKey); }
            var journal = await db.JournalEntries.SingleAsync();Assert.Equal("Opening", journal.SourceType);Assert.Equal("Posted", journal.Status);
            Assert.Equal(600, journal.TotalDebit);Assert.Equal(journal.TotalDebit, journal.TotalCredit);Assert.Equal(actor, journal.PostedBy);
            Assert.Equal(600, await db.JournalEntryLines.Where(x => x.FinanceAccountId == preview.InventoryAccountId).SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
            Assert.All(await db.FinanceAccounts.Where(x => x.Id == fixture.Equity || x.Id == preview.InventoryAccountId).ToListAsync(), x => Assert.True(x.HasPostedActivity));
            Assert.Single(await db.AuditLogs.Where(x => x.Action == "POST_DEMO_INVENTORY_OPENING").ToListAsync());
            var replay = await DemoInventoryOpeningMaintenance.ApplyAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date, preview.Hash, "Retry the same explicit opening import", true);
            Assert.False(replay.Changed);Assert.Equal(result.OperationId, replay.OperationId);Assert.Single(await db.JournalEntries.ToListAsync());Assert.Equal(3, await db.StockLotSerials.CountAsync());
            Assert.False((await DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date)).HasChanges);
            var report = await new InventoryReconciliationService(db, new PermissionChecker(db)).ReadAsync(Principal(fixture.Seed.User));Assert.All(report.Rows, x => Assert.True(x.Reconciled, string.Join("; ", x.Issues)));
            var utility = new SOP.Pages.Distribution.UtilityModel(db, new PermissionChecker(db))
            { PageContext = new() { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = Principal(fixture.Seed.User) } } };
            await utility.OnGetAsync();Assert.All(utility.Findings, finding => Assert.Equal("OK", finding.Code));
            db.WarehouseProductLocations.AddRange(new() { ProductId = fixture.Seed.Product.Id, WarehouseId = fixture.Seed.Warehouse.Id, Shelf = "OPEN-SOURCE" },
                new() { ProductId = fixture.Seed.Product.Id, WarehouseId = fixture.Seed.DestinationWarehouse.Id, Shelf = "OPEN-TARGET" });await db.SaveChangesAsync();
            var imported = units.First(x => x.Number.StartsWith("OPEN-", StringComparison.Ordinal));
            var outbound = await AtomicUnitOperations(db).ExecuteAsync(new(imported.Id, imported.Version, "Transfer", fixture.Date, "Opening unit can move on its effective date", fixture.Seed.DestinationWarehouse.Id), Principal(fixture.Seed.User));
            Assert.True(outbound.Succeeded, outbound.Error);db.ChangeTracker.Clear();var moved = await db.StockLotSerials.SingleAsync(x => x.Id == imported.Id);
            var inbound = await AtomicUnitOperations(db).ExecuteAsync(new(moved.Id, moved.Version, "Transfer", fixture.Date, "Return imported opening unit on the same date", fixture.Seed.Warehouse.Id), Principal(fixture.Seed.User));
            Assert.True(inbound.Succeeded, inbound.Error);Assert.Equal(600, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
            Assert.Equal(3, await db.StockBalances.SumAsync(x => x.OnHandQuantity));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_demo_opening_rejects_stale_preview_and_audit_failure_rolls_back_raw_facts_units_costs_journals_and_key()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await OpeningFixtureAsync(db);var actor = fixture.Seed.User.Id;
            var stale = await DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date);
            var balance = await db.StockBalances.SingleAsync();balance.Version++;await db.SaveChangesAsync();
            await using (var writer = SspRelationalTestDatabase.OpenExisting(db))
            { var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.ApplyAsync(writer, actor, fixture.Company, fixture.Equity, fixture.Date, stale.Hash, "Reject the stale opening snapshot", true));Assert.Contains("VERSION_CONFLICT", error.Message); }
            var current = await DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date);
            await using (var failed = SspRelationalTestDatabase.OpenExisting(db, new RejectOpeningAudit()))
            { await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.ApplyAsync(failed, actor, fixture.Company, fixture.Equity, fixture.Date, current.Hash, "Inject an opening audit failure", true)); }
            db.ChangeTracker.Clear();Assert.Equal(2, await db.StockLedgerEntries.CountAsync());Assert.Single(await db.StockLotSerials.ToListAsync());
            Assert.Single(await db.InventoryCostLayers.ToListAsync());Assert.Equal(3, (await db.InventoryCostLayers.SingleAsync()).RemainingQuantity);
            Assert.Empty(await db.JournalEntries.ToListAsync());Assert.Empty(await db.IdempotencyKeys.ToListAsync());Assert.Empty(await db.StockUnitEvents.ToListAsync());
            Assert.Equal(5, (await db.StockBalances.SingleAsync()).InTransitQuantity);
            Assert.True((await DemoInventoryOpeningMaintenance.ApplyAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date, current.Hash, "Retry after rolled back opening import", true)).Changed);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_demo_opening_requires_demo_admin_open_period_equity_and_unused_seed_provenance()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await OpeningFixtureAsync(db);var actor = fixture.Seed.User.Id;
            fixture.Seed.User.IsBuiltinAdmin = false;await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date));
            fixture.Seed.User.IsBuiltinAdmin = true;var mode = await db.SystemSettings.SingleAsync();mode.Value = "Production";await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date));
            mode.Value = "Demo";await db.SaveChangesAsync();
            var wrongAccount = await db.OperationalAccountMappings.Where(x => x.Role == "INVENTORY").Select(x => x.FinanceAccountId).SingleAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, wrongAccount, fixture.Date));
            var period = await db.FiscalPeriods.SingleAsync();var module = new FiscalPeriodModuleLock { FiscalPeriodId = period.Id, Module = "Finance", Status = "HardClosed", UpdatedBy = actor };db.Add(module);await db.SaveChangesAsync();
            var closed = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date));Assert.Contains("open inventory and finance", closed.Message);
            module.Status = "Open";module.Version++;await db.SaveChangesAsync();
            db.StockUnitEvents.Add(new() { StockLotSerialId = fixture.Unit.Id, ProductId = fixture.Unit.ProductId, EventType = "Receipt", SourceType = "HistoricalReceipt", SourceId = Guid.NewGuid(), SourceNumber = "OLD-RECEIPT", EffectiveAt = DateTime.UtcNow, CreatedBy = actor });await db.SaveChangesAsync();
            var history = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoInventoryOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, fixture.Date));Assert.Contains("unused", history.Message);
            Assert.Equal(2, await db.StockLedgerEntries.CountAsync());Assert.Empty(await db.JournalEntries.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed record OpeningFixture(SeedState Seed, StockLotSerial Unit, Guid Company, Guid Equity, DateOnly Date);
    private static async Task<OpeningFixture> OpeningFixtureAsync(ApplicationDbContext db)
    {
        var (seed, _, _) = await TransferFinancialSeedAsync(db, "FIFO", 200);seed.Product.Code = "PR0001";seed.Product.TrackingType = "Serial";
        var balance = await db.StockBalances.SingleAsync();balance.InTransitQuantity = 5;
        var layer = await db.InventoryCostLayers.SingleAsync();layer.SourceKey = "opening:" + balance.Id.ToString("N");
        var mappings = await db.OperationalAccountMappings.ToArrayAsync();db.RemoveRange(mappings);await db.SaveChangesAsync();
        var unit = new StockLotSerial { ProductId = seed.Product.Id, WarehouseId = seed.DestinationWarehouse.Id, Number = "SN-PR0001-001", TrackingType = "Serial", Quantity = 1 };
        db.AddRange(unit, new StockSerialIdentifier { StockLotSerialId = unit.Id, IdentifierType = "Serial", Value = unit.Number },
            new SystemSetting { Module = "Setup", SettingKey = "setup.mode", Value = "Demo" },
            new StockLedgerEntry { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, MovementType = "Receipt", SourceType = "LegacyOpening", SourceNumber = "OLD-RECEIPT", Quantity = 1, UnitCost = 200 },
            new StockLedgerEntry { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, MovementType = "Reservation", SourceType = "LegacyReservation", SourceNumber = "OLD-RESERVATION", Quantity = -1, UnitCost = 200 });
        var type = new FinanceAccountType { Code = "OPEN-EQ", Name = "Equity", SystemType = "Equity", NormalBalance = "Credit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var subtype = new FinanceAccountSubtype { Code = "OPEN-BASE", Name = "Opening equity", AccountTypeId = type.Id, SystemBehaviorKey = "OPENING", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var equity = new FinanceAccount { Code = "OPEN-EQUITY", AccountNumber = "3000", Name = "Opening equity", AccountTypeId = type.Id, AccountSubtypeId = subtype.Id,
            NormalBalance = "Credit", IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(type, subtype, equity);await db.SaveChangesAsync();db.AddRange(mappings);await db.SaveChangesAsync();
        return new(seed, unit, (await db.Branches.SingleAsync()).CompanyId, equity.Id, DateOnly.FromDateTime(DateTime.UtcNow));
    }
    private sealed class RejectOpeningAudit : SaveChangesInterceptor
    { public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        { if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "POST_DEMO_INVENTORY_OPENING")) throw new InvalidOperationException("Injected opening audit failure.");return ValueTask.FromResult(result); } }
}
