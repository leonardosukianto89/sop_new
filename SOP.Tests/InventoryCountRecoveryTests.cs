using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task Untracked_count_gain_uses_weighted_warehouse_carrying_cost_instead_of_zero_or_first_layer_price()
    {
        await using var db = CreateDatabase();var seed = await SeedAsync(db, false);
        db.InventoryCostLayers.AddRange(new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "count-cost-a", ReceivedQuantity = 12, RemainingQuantity = 12, UnitCost = 100 },
            new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "count-cost-b", ReceivedQuantity = 18, RemainingQuantity = 18, UnitCost = 300 });await db.SaveChangesAsync();
        var movement = new StockLedgerEntry { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceType = "InventoryStockCount", MovementType = "StockCountIncrease", SourceNumber = "COUNT-WEIGHTED", Quantity = 3 };
        await new InventoryValuationService(db).ApplyAsync(movement, default);
        Assert.Equal(220, movement.UnitCost);Assert.Equal(7260, db.InventoryCostLayers.Local.Sum(x => x.RemainingQuantity * x.UnitCost));
        Assert.Equal(3, db.InventoryCostLayers.Local.Single(x => x.SourceLedgerId == movement.Id).RemainingQuantity);
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_count_and_adjustment_round_trips_preserve_carrying_value_and_use_adjustment_account()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, balance, account) = await CountRecoverySeedAsync(db);var user = Principal(seed.User);await db.ConfigureRecordScopeAsync(user);
            var service = AtomicInventory(db);var today = await BusinessDateClock.CompanyTodayAsync(db);
            foreach (var quantity in new[] { 29m, 30m })
            {
                var draft = await service.CreateDraftAsync(new("stock-count", seed.Warehouse.Id, null, null, today, null, "Cycle", "Snapshot", false, [new(seed.Product.Id, quantity, 0)], Guid.NewGuid()), user);
                Assert.True(draft.Succeeded, string.Join(";", draft.Errors ?? []));var posted = await service.PostStockCountAsync(draft.Id!.Value, draft.Version!.Value, user);Assert.True(posted.Succeeded, string.Join(";", posted.Errors ?? []));
                Assert.Equal(quantity * 200, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
            }
            foreach (var (direction, quantity) in new[] { ("Decrease", 29m), ("Increase", 30m) })
            {
                var reason = new InventoryAdjustmentReason { Code = "COUNT-" + direction, Name = direction, AllowedType = direction, RequiresApproval = false };db.Add(reason);await db.SaveChangesAsync();
                var draft = await service.CreateDraftAsync(new("adjustment", seed.Warehouse.Id, null, reason.Id, today, null, "Cycle", "Snapshot", false, [new(seed.Product.Id, quantity, 200)], Guid.NewGuid()), user);
                Assert.True(draft.Succeeded, string.Join(";", draft.Errors ?? []));var submitted = await service.SubmitAdjustmentAsync(draft.Id!.Value, draft.Version!.Value, user);Assert.True(submitted.Succeeded);
                var posted = await service.PostAdjustmentAsync(draft.Id.Value, submitted.Version!.Value, user);Assert.True(posted.Succeeded, string.Join(";", posted.Errors ?? []));
            }
            Assert.Equal(30, (await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Equal(6000, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
            Assert.Equal(5, await db.JournalEntries.CountAsync());Assert.Equal(5, await db.StockLedgerEntries.CountAsync());
            var offsets = await db.JournalEntryLines.Where(x => x.FinanceAccountId == account.Id).ToListAsync();Assert.Equal(4, offsets.Count);Assert.Equal(400, offsets.Sum(x => x.BaseDebitAmount));Assert.Equal(400, offsets.Sum(x => x.BaseCreditAmount));
            Assert.All(await db.StockLedgerEntries.Where(x => x.SourceType == "InventoryStockCount").ToListAsync(), x => Assert.Equal(200, x.UnitCost));
            var beforeLedger = await db.StockLedgerEntries.CountAsync();var beforeJournals = await db.JournalEntries.CountAsync();
            var unsupported = await service.CreateDraftAsync(new("stock-count", seed.DestinationWarehouse.Id, null, null, today, null, "Cycle", "Snapshot", false, [new(seed.Product.Id, 1, 0)], Guid.NewGuid()), user);
            var rejected = await service.PostStockCountAsync(unsupported.Id!.Value, unsupported.Version!.Value, user);Assert.False(rejected.Succeeded);Assert.Contains("costed Inventory Adjustment", string.Join(";", rejected.Errors ?? []));
            Assert.Equal(beforeLedger, await db.StockLedgerEntries.CountAsync());Assert.Equal(beforeJournals, await db.JournalEntries.CountAsync());Assert.Single(await db.StockBalances.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_serial_count_loss_and_recovery_keep_identity_actual_cost_and_adjustment_journals()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, _, account) = await CountRecoverySeedAsync(db);var user = Principal(seed.User);var today = await BusinessDateClock.CompanyTodayAsync(db);
            seed.Product.TrackingType = "Serial";seed.Product.ValuationMethod = "SpecificIdentification";
            var original = await db.InventoryCostLayers.SingleAsync();var units = new List<StockLotSerial>();
            for (var i = 0; i < 30; i++)
            {
                var unit = new StockLotSerial { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, Number = "COUNT-SN-" + i, TrackingType = "Serial", Quantity = 1, UnitCost = 999, ReceivedAt = DateTime.SpecifyKind(today.AddDays(-1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc) };db.Add(unit);units.Add(unit);
                if (i == 0) { original.StockLotSerialId = unit.Id;original.ReceivedQuantity = original.RemainingQuantity = 1; }
                else db.InventoryCostLayers.Add(new() { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, StockLotSerialId = unit.Id, SourceKey = "count-unit-opening-" + i, ReceivedQuantity = 1, RemainingQuantity = 1, UnitCost = 200 });
            }
            await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(user);var selected = units[0];
            foreach (var (system, counted) in new[] { (1m, 0m), (0m, 1m) })
            {
                var request = Guid.NewGuid();var command = new CreateInventoryDraftCommand("stock-count", seed.Warehouse.Id, null, null, today, null, "Cycle", "Snapshot", false, [new(seed.Product.Id, counted, 0, selected.Id)], request);
                var header = await AtomicInventory(db).CreateDraftAsync(command, user);Assert.True(header.Succeeded, string.Join(";", header.Errors ?? []));
                Assert.Equal(system, (await db.InventoryStockCountLines.SingleAsync(x => x.InventoryStockCountId == header.Id)).SystemQuantity);
                Assert.Equal(header.Id, (await AtomicInventory(db).CreateDraftAsync(command, user)).Id);
                var changedUnit = await AtomicInventory(db).CreateDraftAsync(command with { Lines = [new(seed.Product.Id, counted, 0, units[1].Id)] }, user);
                Assert.False(changedUnit.Succeeded);Assert.Contains("Idempotency key", string.Join(";", changedUnit.Errors ?? []));
                var result = await AtomicInventory(db).PostStockCountAsync(header.Id!.Value, header.Version!.Value, user);Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
                db.ChangeTracker.Clear();var unit = await db.StockLotSerials.SingleAsync(x => x.Id == selected.Id);Assert.Equal(counted, unit.Quantity);Assert.Equal(200, unit.UnitCost);Assert.Equal(counted == 0 ? "Missing" : "Available", unit.Status);
            }
            Assert.Equal(6000, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));Assert.Equal(30, await db.StockBalances.SumAsync(x => x.OnHandQuantity));
            var multipleUnits = await AtomicInventory(db).CreateDraftAsync(new("stock-count", seed.Warehouse.Id, null, null, today, null, "Cycle", "Snapshot", false,
                [new(seed.Product.Id, 1, 0, units[0].Id), new(seed.Product.Id, 1, 0, units[1].Id)], Guid.NewGuid()), user);
            Assert.True(multipleUnits.Succeeded, string.Join(";", multipleUnits.Errors ?? []));Assert.Equal(2, await db.InventoryStockCountLines.CountAsync(x => x.InventoryStockCountId == multipleUnits.Id));
            Assert.Equal(2, await db.StockUnitEvents.CountAsync());Assert.Equal(0, await db.JournalEntryLines.Where(x => x.FinanceAccountId == account.Id).SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
            var resultReport = await new InventoryReconciliationService(db, new PermissionChecker(db)).ReadAsync(user);Assert.All(resultReport.Rows, x => Assert.True(x.Reconciled, string.Join(";", x.Issues)));
            var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "COUNT-API", Name = "Count API" };db.Add(role);
            foreach (var resource in new[] { "INVENTORY", "PRODUCT", "WAREHOUSE" }) db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = resource == "INVENTORY" ? "CREATE" : "VIEW", IsAllowed = true });
            var client = new SOPMODEL.Entities.Integration.ApiClient { ClientId = "count-test-client", Name = "Count API test", RoleId = role.Id, SecretHash = "test-only", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id, ValidFrom = DateTime.UtcNow.AddMinutes(-1) };db.Add(client);
            var field = new FieldDefinition { Resource = "INVENTORY", FieldKey = "lotSerial", Name = "Unit", IsSensitive = true };db.Add(field);
            var access = new RoleFieldAccess { RoleId = role.Id, FieldDefinitionId = field.Id, FormVisible = true, TableVisible = true };db.Add(access);await db.SaveChangesAsync();
            var api = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity([new(System.Security.Claims.ClaimTypes.NameIdentifier, seed.User.Id.ToString()), new(SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId, client.Id.ToString())], "SOP_API"));
            await db.ConfigureRecordScopeAsync(api);
            var apiCommand = new CreateInventoryDraftCommand("stock-count", seed.Warehouse.Id, null, null, today, null, "Cycle", "Snapshot", false, [new(seed.Product.Id, 1, 0, selected.Id)], Guid.NewGuid());
            Assert.Contains("field access", string.Join(";", (await AtomicInventory(db).CreateDraftAsync(apiCommand, api)).Errors ?? []));
            (await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == field.Id)).CanViewUnmasked = true;
            await db.SaveChangesAsync();Assert.False((await AtomicInventory(db).CreateDraftAsync(apiCommand, api)).Succeeded);
            foreach (var dimension in new[] { "BRANCH", "WAREHOUSE" }) db.UserRoleScopePolicies.Add(new() { UserId = seed.User.Id, RoleId = role.Id, DimensionType = dimension, ScopeMode = "ALL" });await db.SaveChangesAsync();
            var allowedApi = await AtomicInventory(db).CreateDraftAsync(apiCommand, api);Assert.True(allowedApi.Succeeded, string.Join(";", allowedApi.Errors ?? []));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_count_audit_failure_rolls_back_stock_valuation_and_journals_then_can_retry()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, _, _) = await CountRecoverySeedAsync(db);var user = Principal(seed.User);await db.ConfigureRecordScopeAsync(user);
            var header = SeedStockCount(db, seed, "Draft", 1);header.CountDate = await BusinessDateClock.CompanyTodayAsync(db);SeedStockCountLine(db, header, seed.Product, 30, 29);await db.SaveChangesAsync();
            await using (var failed = SspRelationalTestDatabase.OpenExisting(db, new RejectCountAudit()))
            { await failed.ConfigureRecordScopeAsync(user);await Assert.ThrowsAsync<InvalidOperationException>(() => AtomicInventory(failed).PostStockCountAsync(header.Id, 1, user)); }
            db.ChangeTracker.Clear();Assert.Equal(30, (await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Single(await db.JournalEntries.ToListAsync());Assert.Equal("Draft", (await db.InventoryStockCounts.SingleAsync()).Status);
            Assert.Equal(6000, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));Assert.True((await AtomicInventory(db).PostStockCountAsync(header.Id, 1, user)).Succeeded);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_count_guide_detects_stale_snapshot_and_obeys_inventory_scope_and_sensitive_fields()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, _, _) = await CountRecoverySeedAsync(db);var admin = Principal(seed.User);var service = new InventoryCountGuidanceService(db, new PermissionChecker(db));
            var header = SeedStockCount(db, seed, "Draft", 1);SeedStockCountLine(db, header, seed.Product, 29, 30);await db.SaveChangesAsync();
            Assert.True((await service.IssuesAsync(admin, "stock-count", header.Id))!.StaleSnapshot);Assert.Single(await service.ExamplesAsync(admin));Assert.Single(await service.SourcesAsync(admin));
            var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "COUNT-READER", Name = "Count reader" };var reader = SupplierQualificationTestSupport.Person("count.reader");reader.PrimaryRoleId = role.Id;db.AddRange(role, reader);db.UserRoles.Add(new() { UserId = reader.Id, RoleId = role.Id });
            foreach (var resource in new[] { "INVENTORY", "PRODUCT", "WAREHOUSE" })
                db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = "VIEW", IsAllowed = true });
            db.UserRoleScopePolicies.Add(new() { UserId = reader.Id, RoleId = role.Id, DimensionType = "BRANCH", ScopeMode = "ALL" });
            var warehouse = new UserRoleScopePolicy { UserId = reader.Id, RoleId = role.Id, DimensionType = "WAREHOUSE", ScopeMode = "SELECTED" };db.Add(warehouse);db.UserRoleScopeValues.Add(new() { ScopePolicyId = warehouse.Id, ScopeId = seed.DestinationWarehouse.Id });
            foreach (var key in new[] { "productId", "warehouseId", "quantity" })
            {
                var field = new FieldDefinition { Resource = "INVENTORY", FieldKey = key, Name = key, IsSensitive = key == "quantity" };db.Add(field);db.RoleFieldAccesses.Add(new() { RoleId = role.Id, FieldDefinitionId = field.Id, FormVisible = true, TableVisible = true, CanViewUnmasked = true });
            }
            await db.SaveChangesAsync();var user = Principal(reader);await db.ConfigureRecordScopeAsync(user);
            Assert.Empty(await service.SourcesAsync(user));Assert.Empty(await service.ExamplesAsync(user));Assert.Null(await service.IssuesAsync(user, "stock-count", header.Id));
            db.UserRoleScopeValues.Add(new() { ScopePolicyId = warehouse.Id, ScopeId = seed.Warehouse.Id });await db.SaveChangesAsync();Assert.Single(await service.SourcesAsync(user));
            var quantityId = (await db.FieldDefinitions.SingleAsync(x => x.Resource == "INVENTORY" && x.FieldKey == "quantity")).Id;
            (await db.RoleFieldAccesses.SingleAsync(x => x.FieldDefinitionId == quantityId && x.RoleId == role.Id)).CanViewUnmasked = false;await db.SaveChangesAsync();Assert.False(await service.CanReadAsync(user));Assert.Empty(await service.SourcesAsync(user));Assert.Null(await service.IssuesAsync(user, "stock-count", header.Id));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task<(SeedState, StockBalance, FinanceAccount)> CountRecoverySeedAsync(ApplicationDbContext db)
    {
        var (seed, balance) = await TransferDemoSeedAsync(db);
        var type = new FinanceAccountType { Code = "COUNT-PL", Name = "Stock adjustments", SystemType = "Expense", NormalBalance = "Debit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var subtype = new FinanceAccountSubtype { Code = "COUNT-PL-S", Name = "Stock adjustments", AccountTypeId = type.Id, SystemBehaviorKey = "ADJUSTMENT", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var account = new FinanceAccount { Code = "COUNT-ADJ", AccountNumber = "5999", Name = "Inventory adjustments", AccountTypeId = type.Id, AccountSubtypeId = subtype.Id, NormalBalance = "Debit", IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(type, subtype, account, new OperationalAccountMapping { Role = "ADJUSTMENT", FinanceAccountId = account.Id });await db.SaveChangesAsync();return (seed, balance, account);
    }
    private sealed class RejectCountAudit : SaveChangesInterceptor
    { public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        { if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "POST" && x.Entity.Resource == "INVENTORY")) throw new InvalidOperationException("Injected count audit failure.");return ValueTask.FromResult(result); } }
}
