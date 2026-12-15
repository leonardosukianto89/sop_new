using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Integration;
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
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_transfer_demo_prepares_real_stages_then_finishes_with_reconciled_stock_layers_transit_and_journals()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, balance) = await TransferDemoSeedAsync(db);var user = Principal(seed.User);var service = DemoTransfers(db);
            var beforeLegacy = await db.InventoryTransfers.AsNoTracking().SingleAsync();
            var command = new PrepareTransferDemoCommand(balance.Id, balance.Version, seed.DestinationWarehouse.Id, seed.DestinationWarehouse.Version);
            var result = await service.PrepareAsync(command, user);Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
            db.ChangeTracker.Clear();var examples = await service.ExamplesAsync(user);Assert.Equal(4, examples.Count);
            Assert.Equal(new[] { "Draft", "InTransit", "PartiallyReceived", "Received" }, examples.Select(x => x.Status));
            Assert.Equal(new[] { "TR00002", "TR00003", "TR00004", "TR00005" }, examples.Select(x => x.Number));
            Assert.Equal(21, (await db.StockBalances.SingleAsync(x => x.WarehouseId == seed.Warehouse.Id)).OnHandQuantity);
            var destination = await db.StockBalances.SingleAsync(x => x.WarehouseId == seed.DestinationWarehouse.Id);
            Assert.Equal(4, destination.OnHandQuantity);Assert.Equal(5, destination.InTransitQuantity);
            Assert.Equal(5000, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
            var transit = await db.OperationalAccountMappings.SingleAsync(x => x.Role == "IN_TRANSIT");
            Assert.Equal(1000, await db.JournalEntryLines.Where(x => x.FinanceAccountId == transit.FinanceAccountId).SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
            Assert.Equal(6, await db.StockLedgerEntries.CountAsync());Assert.Equal(6, await db.JournalEntries.CountAsync());
            var repeat = await service.PrepareAsync(command, user);Assert.True(repeat.Succeeded);Assert.Equal(result.Id, repeat.Id);
            Assert.Equal(5, await db.InventoryTransfers.CountAsync());Assert.Single(await db.AuditLogs.Where(x => x.Action == "PREPARE_DEMO_TRANSFERS").ToListAsync());
            var legacy = await db.InventoryTransfers.AsNoTracking().SingleAsync(x => x.Id == beforeLegacy.Id);
            Assert.Equal(beforeLegacy.Status, legacy.Status);Assert.Equal(beforeLegacy.Version, legacy.Version);
            var report = await new InventoryReconciliationService(db, new PermissionChecker(db)).ReadAsync(user);Assert.All(report.Rows, x => Assert.True(x.Reconciled, string.Join(";", x.Issues)));
            var date = await BusinessDateClock.CompanyTodayAsync(db);
            Assert.All(await db.StockLedgerEntries.Where(x => x.SourceType == "InventoryTransfer").ToListAsync(), x => Assert.Equal(date, DateOnly.FromDateTime(x.PostedAt)));
            foreach (var example in examples.Where(x => x.Status != "Received"))
            {
                var header = await db.InventoryTransfers.SingleAsync(x => x.Id == example.Id);
                if (header.Status == "Draft") { var shipped = await AtomicInventory(db).ShipTransferAsync(header.Id, header.Version, user);Assert.True(shipped.Succeeded, string.Join(";", shipped.Errors ?? [])); }
                header = await db.InventoryTransfers.SingleAsync(x => x.Id == example.Id);
                var received = await AtomicInventory(db).ReceiveTransferAsync(header.Id, header.Version, user);Assert.True(received.Succeeded, string.Join(";", received.Errors ?? []));
            }
            Assert.All(await service.ExamplesAsync(user), x => Assert.Equal("Received", x.Status));
            Assert.Equal(30, await db.StockBalances.SumAsync(x => x.OnHandQuantity));Assert.Equal(0, await db.StockBalances.SumAsync(x => x.InTransitQuantity));
            Assert.Equal(6000, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
            Assert.Equal(0, await db.JournalEntryLines.Where(x => x.FinanceAccountId == transit.FinanceAccountId).SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_transfer_demo_atomic_audit_failure_rolls_back_every_prepared_document_and_stock_effect()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, balance) = await TransferDemoSeedAsync(db);var user = Principal(seed.User);
            var command = new PrepareTransferDemoCommand(balance.Id, balance.Version, seed.DestinationWarehouse.Id, seed.DestinationWarehouse.Version);
            await using (var failed = SspRelationalTestDatabase.OpenExisting(db, new RejectTransferDemoAudit()))
            {
                var result = await DemoTransfers(failed).PrepareAsync(command, user);Assert.False(result.Succeeded);Assert.Contains("Injected", string.Join(";", result.Errors ?? []));
            }
            db.ChangeTracker.Clear();Assert.Single(await db.InventoryTransfers.ToListAsync());Assert.Single(await db.StockBalances.ToListAsync());
            Assert.Equal(30, (await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Single(await db.StockLedgerEntries.ToListAsync());
            Assert.Single(await db.JournalEntries.ToListAsync());Assert.Empty(await db.IdempotencyKeys.ToListAsync());Assert.Empty(await db.TransactionSequences.ToListAsync());
            var success = await DemoTransfers(db).PrepareAsync(command, user);Assert.True(success.Succeeded, string.Join(";", success.Errors ?? []));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_competing_administrators_prepare_only_one_transfer_batch_and_preserve_the_actual_actor()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, balance) = await TransferDemoSeedAsync(db);var first = Principal(seed.User);
            var other = new ApplicationUser { UserName = "other-transfer-preparer", NormalizedUserName = "OTHER-TRANSFER-PREPARER", Email = "preparer@example.test", EmailCanonical = "preparer@example.test", FullName = "Other administrator", Status = UserStatuses.Active, IsBuiltinAdmin = true };db.Add(other);await db.SaveChangesAsync();
            await using var one = SspRelationalTestDatabase.OpenExisting(db);await using var two = SspRelationalTestDatabase.OpenExisting(db);
            var command = new PrepareTransferDemoCommand(balance.Id, balance.Version, seed.DestinationWarehouse.Id, seed.DestinationWarehouse.Version);
            var results = await Task.WhenAll(DemoTransfers(one).PrepareAsync(command, first), DemoTransfers(two).PrepareAsync(command, Principal(other)));
            Assert.All(results, result => Assert.True(result.Succeeded, string.Join(";", result.Errors ?? [])));Assert.Equal(results[0].Id, results[1].Id);
            Assert.Equal(5, await db.InventoryTransfers.CountAsync());Assert.Equal(6, await db.StockLedgerEntries.CountAsync());
            var audit = await db.AuditLogs.SingleAsync(x => x.Action == "PREPARE_DEMO_TRANSFERS");Assert.Contains(audit.ActorUserId, new Guid?[] { seed.User.Id, other.Id });
            var operations = await db.AuditLogs.Where(x => x.Action == "SHIP" || x.Action == "RECEIVE" || x.Action == "CREATE").ToListAsync();Assert.All(operations, x => Assert.Equal(audit.ActorUserId, x.ActorUserId));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Transfer_demo_preparation_requires_demo_builtin_admin_and_rejects_api_audit_actor_bypass()
    {
        await using var db = CreateDatabase();var seed = await SeedAsync(db, false);seed.User.IsBuiltinAdmin = true;
        var service = DemoTransfers(db);var user = Principal(seed.User);
        Assert.False(await service.CanPrepareAsync(user));db.SystemSettings.Add(new() { Module = "Setup", SettingKey = "setup.mode", Value = "Demo" });await db.SaveChangesAsync();
        Assert.True(await service.CanPrepareAsync(user));
        var api = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, seed.User.Id.ToString()), new(IntegrationClaimTypes.ApiClientId, Guid.NewGuid().ToString())], "API"));
        Assert.False(await service.CanPrepareAsync(api));Assert.False((await service.PrepareAsync(new(Guid.NewGuid(), 1, Guid.NewGuid(), 1), api)).Succeeded);
        seed.User.IsBuiltinAdmin = false;await db.SaveChangesAsync();Assert.False(await service.CanPrepareAsync(user));
    }

    private static InventoryTransferDemoService DemoTransfers(ApplicationDbContext db) => new(db, new PermissionChecker(db), AtomicInventory(db), new AuditService(db));
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_transfer_examples_require_both_inventory_warehouse_scopes_and_unmasked_quantities()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, balance) = await TransferDemoSeedAsync(db);
            Assert.True((await DemoTransfers(db).PrepareAsync(new(balance.Id, balance.Version, seed.DestinationWarehouse.Id, seed.DestinationWarehouse.Version), Principal(seed.User))).Succeeded);
            var inventoryRole = new ApplicationRole { Id = Guid.NewGuid(), Code = "TRANSFER-READER", Name = "Transfer reader" };
            var masterRole = new ApplicationRole { Id = Guid.NewGuid(), Code = "WAREHOUSE-READER", Name = "Warehouse reader" };
            var reader = SupplierQualificationTestSupport.Person("transfer.reader");reader.PrimaryRoleId = inventoryRole.Id;
            db.AddRange(inventoryRole, masterRole, reader);
            foreach (var role in new[] { inventoryRole, masterRole }) db.UserRoles.Add(new() { UserId = reader.Id, RoleId = role.Id });
            db.RolePermissions.AddRange(new() { RoleId = inventoryRole.Id, Resource = "INVENTORY", Action = "VIEW", IsAllowed = true },
                new() { RoleId = masterRole.Id, Resource = "WAREHOUSE", Action = "VIEW", IsAllowed = true });
            var warehousePolicy = new UserRoleScopePolicy { UserId = reader.Id, RoleId = inventoryRole.Id, DimensionType = "WAREHOUSE", ScopeMode = "SELECTED" };
            db.Add(warehousePolicy);db.UserRoleScopeValues.Add(new() { ScopePolicyId = warehousePolicy.Id, ScopeId = seed.Warehouse.Id });
            db.UserRoleScopePolicies.Add(new() { UserId = reader.Id, RoleId = inventoryRole.Id, DimensionType = "BRANCH", ScopeMode = "ALL" });
            foreach (var dimension in new[] { "WAREHOUSE", "BRANCH" }) db.UserRoleScopePolicies.Add(new() { UserId = reader.Id, RoleId = masterRole.Id, DimensionType = dimension, ScopeMode = "ALL" });
            foreach (var key in new[] { "warehouseId", "quantity" })
            {
                var field = new FieldDefinition { Resource = "INVENTORY", FieldKey = key, Name = key, IsSensitive = key == "quantity" };db.Add(field);
                db.RoleFieldAccesses.Add(new() { RoleId = inventoryRole.Id, FieldDefinitionId = field.Id, FormVisible = true, TableVisible = true, CanViewUnmasked = true });
            }
            await db.SaveChangesAsync();var user = Principal(reader);await db.ConfigureRecordScopeAsync(user);
            Assert.Empty(await DemoTransfers(db).ExamplesAsync(user)); // Broad master access cannot widen Inventory access.
            db.UserRoleScopeValues.Add(new() { ScopePolicyId = warehousePolicy.Id, ScopeId = seed.DestinationWarehouse.Id });await db.SaveChangesAsync();
            Assert.Equal(4, (await DemoTransfers(db).ExamplesAsync(user)).Count);
            var quantityId = (await db.FieldDefinitions.SingleAsync(x => x.Resource == "INVENTORY" && x.FieldKey == "quantity")).Id;
            (await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == inventoryRole.Id && x.FieldDefinitionId == quantityId)).CanViewUnmasked = false;await db.SaveChangesAsync();
            Assert.Empty(await DemoTransfers(db).ExamplesAsync(user));
            var client = new SOPMODEL.Entities.Integration.ApiClient { ClientId = "demo-read-client", Name = "Demo read client", RoleId = inventoryRole.Id, SecretHash = "test-only", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id, ValidFrom = DateTime.UtcNow.AddMinutes(-1) };db.Add(client);await db.SaveChangesAsync();
            (await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == inventoryRole.Id && x.FieldDefinitionId == quantityId)).CanViewUnmasked = true;await db.SaveChangesAsync();
            var api = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, seed.User.Id.ToString()), new(IntegrationClaimTypes.ApiClientId, client.Id.ToString())], "SOP_API"));
            await db.ConfigureRecordScopeAsync(api);Assert.Empty(await DemoTransfers(db).ExamplesAsync(api));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task<(SeedState Seed, StockBalance Balance)> TransferDemoSeedAsync(ApplicationDbContext db)
    {
        var (seed, original, _) = await TransferFinancialSeedAsync(db, "FIFO", 200);original.Number = "TR00001";
        var balance = await db.StockBalances.SingleAsync();balance.OnHandQuantity = 30;
        var layer = await db.InventoryCostLayers.SingleAsync();layer.ReceivedQuantity = layer.RemainingQuantity = 30;
        var maps = await db.OperationalAccountMappings.ToArrayAsync();db.RemoveRange(maps);await db.SaveChangesAsync();
        db.AddRange(new SystemSetting { Module = "Setup", SettingKey = "setup.mode", Value = "Demo" },
            new StockLedgerEntry { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, MovementType = "Opening", SourceType = "Opening", SourceNumber = "DEMO-OPEN", Quantity = 30, UnitCost = 200, PostedAt = DateTime.UtcNow.Date.AddDays(-1) });
        var equityType = new FinanceAccountType { Code = "DEMO-EQ", Name = "Equity", SystemType = "Equity", NormalBalance = "Credit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var subtype = new FinanceAccountSubtype { Code = "DEMO-EQS", Name = "Opening", AccountTypeId = equityType.Id, SystemBehaviorKey = "OPENING", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var equity = new FinanceAccount { Code = "DEMO-EQ-ACC", AccountNumber = "3000", Name = "Opening equity", AccountTypeId = equityType.Id, AccountSubtypeId = subtype.Id, NormalBalance = "Credit", IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(equityType, subtype, equity);var period = await db.FiscalPeriods.SingleAsync();
        var journal = new JournalEntry { Number = "DEMO-OPEN", BranchId = seed.Warehouse.BranchId, FiscalPeriodId = period.Id, SourceType = "Opening", Description = "Test fixture opening", Status = "Posted", TotalDebit = 6000, TotalCredit = 6000, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id, PostingDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1) };
        db.Add(journal);db.JournalEntryLines.AddRange(new() { JournalEntryId = journal.Id, LineNumber = 1, FinanceAccountId = maps.Single(x => x.Role == "INVENTORY").FinanceAccountId, DebitAmount = 6000, BaseDebitAmount = 6000, CreatedBy = seed.User.Id },
            new() { JournalEntryId = journal.Id, LineNumber = 2, FinanceAccountId = equity.Id, CreditAmount = 6000, BaseCreditAmount = 6000, CreatedBy = seed.User.Id });
        await db.SaveChangesAsync();db.AddRange(maps);await db.SaveChangesAsync();return (seed, balance);
    }
    private sealed class RejectTransferDemoAudit : SaveChangesInterceptor
    { public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        { if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "PREPARE_DEMO_TRANSFERS")) throw new InvalidOperationException("Injected transfer preparation audit failure.");return ValueTask.FromResult(result); } }
}
