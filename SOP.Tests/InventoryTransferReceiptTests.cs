using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Inventory;
using SOPDB.Services;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Integration;
using SOPDB.Security;
using SOPAPPLICATION.Integration;
using System.Security.Claims;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData("FIFO")]
    [InlineData("MovingAverage")]
    public async Task Transfer_partial_receipts_preserve_shipment_cost_and_clear_transit_only_when_complete(string method)
    {
        await using var db = CreateDatabase();await VerifyTransferValueAsync(db, method);
    }

    [Fact]
    public async Task Transfer_receipt_rounding_uses_cumulative_value_and_clears_the_original_transit_journal()
    {
        await using var db = CreateDatabase();await VerifyTransferValueAsync(db, "FIFO", .335m);
    }

    private static async Task VerifyTransferValueAsync(ApplicationDbContext db, string method, decimal cost = 200)
    {
        var (seed, transfer, line) = await TransferFinancialSeedAsync(db, method, cost);
        var user = Principal(seed.User);var service = db.Database.IsRelational() ? AtomicInventory(db) : Service(db);
        if (db.Database.IsRelational()) await db.ConfigureRecordScopeAsync(user);
        var ship = await service.ShipTransferAsync(transfer.Id, 1, user);
        Assert.True(ship.Succeeded, string.Join("; ", ship.Errors ?? []));
        Assert.Equal(cost, (await db.StockLedgerEntries.SingleAsync()).UnitCost);
        Assert.Equal(0, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
        var request = new ReceiveInventoryTransferCommand(transfer.Id, 2, [new(line.Id, 1)], Guid.NewGuid());
        var receive = await service.ReceiveTransferAsync(request, user);
        Assert.True(receive.Succeeded, string.Join("; ", receive.Errors ?? []));
        var count = await db.StockLedgerEntries.CountAsync();var journals = await db.JournalEntries.CountAsync();
        var replay = await service.ReceiveTransferAsync(request, user);Assert.True(replay.Succeeded);Assert.Equal(receive.Id, replay.Id);Assert.Equal(receive.Version, replay.Version);
        Assert.Equal(count, await db.StockLedgerEntries.CountAsync());Assert.Equal(journals, await db.JournalEntries.CountAsync());
        Assert.False((await service.ReceiveTransferAsync(request with { Lines = [new(line.Id, 2)] }, user)).Succeeded);
        Assert.Equal(InventoryTransferStatuses.PartiallyReceived, (await db.InventoryTransfers.SingleAsync()).Status);
        Assert.Equal(2, (await db.StockBalances.SingleAsync(x => x.WarehouseId == seed.DestinationWarehouse.Id)).InTransitQuantity);
        Assert.Equal(cost, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
        var second = await service.ReceiveTransferAsync(new(transfer.Id, 3, [new(line.Id, 1)], Guid.NewGuid()), user);
        Assert.True(second.Succeeded, string.Join("; ", second.Errors ?? []));
        var last = await service.ReceiveTransferAsync(transfer.Id, 4, user);Assert.True(last.Succeeded, string.Join("; ", last.Errors ?? []));
        Assert.True((await service.ReceiveTransferAsync(transfer.Id, 4, user)).Succeeded);
        Assert.Equal(InventoryTransferStatuses.Received, (await db.InventoryTransfers.SingleAsync()).Status);
        var destination = await db.StockBalances.SingleAsync(x => x.WarehouseId == seed.DestinationWarehouse.Id);
        Assert.Equal(3, destination.OnHandQuantity);Assert.Equal(0, destination.InTransitQuantity);
        Assert.Equal(3 * cost, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
        Assert.Equal(4, await db.StockLedgerEntries.CountAsync());Assert.Equal(4, await db.JournalEntries.CountAsync());
        Assert.Equal(3, await db.AuditLogs.CountAsync(x => x.Action == "RECEIVE"));
        var transit = (await db.OperationalAccountMappings.SingleAsync(x => x.Role == "IN_TRANSIT")).FinanceAccountId;
        Assert.Equal(0, await db.JournalEntryLines.Where(x => x.FinanceAccountId == transit).SumAsync(x => x.DebitAmount - x.CreditAmount));
        Assert.All(await db.StockLedgerEntries.ToListAsync(), x => Assert.Equal(cost, x.UnitCost));
    }

    [Theory]
    [InlineData("Reserved")]
    [InlineData("Quarantine")]
    [InlineData("Blocked")]
    public async Task Transfer_shipment_cannot_consume_protected_stock_even_in_a_negative_stock_warehouse(string protection)
    {
        await using var db = CreateDatabase();var seed = await SeedAsync(db, true);var balance = SeedBalance(db, seed, 5);
        if (protection == "Reserved") balance.ReservedQuantity = 3;
        if (protection == "Quarantine") balance.QuarantineQuantity = 3;
        if (protection == "Blocked") balance.BlockedQuantity = 3;
        var transfer = SeedTransfer(db, seed, InventoryTransferStatuses.Draft, 1);SeedTransferLine(db, transfer, seed.Product, 3);await db.SaveChangesAsync();
        var result = await Service(db).ShipTransferAsync(transfer.Id, 1, Principal(seed.User));Assert.False(result.Succeeded);
        Assert.Equal(5, balance.OnHandQuantity);Assert.Equal(1, transfer.Version);Assert.Empty(await db.StockLedgerEntries.ToListAsync());
    }

    [Fact]
    public async Task Transfer_receipt_rejects_legacy_header_without_shipment_and_tampered_received_quantity()
    {
        await using var db = CreateDatabase();var seed = await SeedAsync(db, false);SeedBalance(db, seed, 5);
        var transfer = SeedTransfer(db, seed, InventoryTransferStatuses.InTransit, 1);var line = SeedTransferLine(db, transfer, seed.Product, 3);line.ShippedQuantity = 3;
        db.StockBalances.Add(new StockBalance { ProductId = seed.Product.Id, WarehouseId = seed.DestinationWarehouse.Id, InTransitQuantity = 3 });await db.SaveChangesAsync();
        var service = Service(db);Assert.False((await service.ReceiveTransferAsync(transfer.Id, 1, Principal(seed.User))).Succeeded);
        Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Equal(1, transfer.Version);
        transfer.Status = InventoryTransferStatuses.Draft;line.ShippedQuantity = 0;await db.SaveChangesAsync();
        Assert.True((await service.ShipTransferAsync(transfer.Id, 1, Principal(seed.User))).Succeeded);
        line.ReceivedQuantity = 1;await db.SaveChangesAsync();
        Assert.False((await service.ReceiveTransferAsync(transfer.Id, 2, Principal(seed.User))).Succeeded);
        Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Equal(2, transfer.Version);
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_transfer_partial_receipts_preserve_cost_and_financial_rounding()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyTransferValueAsync(db, "FIFO", .335m); } finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_competing_transfer_receipts_commit_only_remaining_stock_and_can_replay_the_winner()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, transfer, line) = await TransferFinancialSeedAsync(db, "FIFO", 200);var user = Principal(seed.User);
            await db.ConfigureRecordScopeAsync(user);Assert.True((await AtomicInventory(db).ShipTransferAsync(transfer.Id, 1, user)).Succeeded);
            var other = new ApplicationUser { UserName = "other-receiver", NormalizedUserName = "OTHER-RECEIVER", Email = "receiver@example.test", EmailCanonical = "receiver@example.test", FullName = "Other receiver", Status = UserStatuses.Active, IsBuiltinAdmin = true };
            db.Users.Add(other);await db.SaveChangesAsync();var secondUser = Principal(other);
            await using var one = SspRelationalTestDatabase.OpenExisting(db);await using var two = SspRelationalTestDatabase.OpenExisting(db);
            await one.ConfigureRecordScopeAsync(user);await two.ConfigureRecordScopeAsync(secondUser);
            var first = new ReceiveInventoryTransferCommand(transfer.Id, 2, [new(line.Id, 2)], Guid.NewGuid());var second = first with { RequestId = Guid.NewGuid() };
            var results = await Task.WhenAll(AtomicInventory(one).ReceiveTransferAsync(first, user), AtomicInventory(two).ReceiveTransferAsync(second, secondUser));
            Assert.Single(results.Where(x => x.Succeeded));db.ChangeTracker.Clear();
            Assert.Equal(2, await db.StockLedgerEntries.CountAsync());Assert.Equal(2, await db.JournalEntries.CountAsync());
            Assert.Equal(1, (await db.StockBalances.SingleAsync(x => x.WarehouseId == seed.DestinationWarehouse.Id)).InTransitQuantity);
            Assert.Equal(2, (await db.InventoryTransferLines.SingleAsync()).ReceivedQuantity);
            var actor = results[0].Succeeded ? seed.User.Id : other.Id;
            Assert.Equal(actor, (await db.AuditLogs.SingleAsync(x => x.Action == "RECEIVE")).ActorUserId);
            var winner = results[0].Succeeded ? first : second;var winnerUser = results[0].Succeeded ? user : secondUser;
            await using var retry = SspRelationalTestDatabase.OpenExisting(db);await retry.ConfigureRecordScopeAsync(winnerUser);
            Assert.True((await AtomicInventory(retry).ReceiveTransferAsync(winner, winnerUser)).Succeeded);
            Assert.Equal(2, await db.StockLedgerEntries.CountAsync());
            Assert.True((await AtomicInventory(db).ReceiveTransferAsync(transfer.Id, 3, user)).Succeeded);
            Assert.Equal(600, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_transfer_receipt_audit_failure_rolls_back_stock_layers_journals_and_retry_key()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, transfer, line) = await TransferFinancialSeedAsync(db, "FIFO", 200);var user = Principal(seed.User);
            await db.ConfigureRecordScopeAsync(user);Assert.True((await AtomicInventory(db).ShipTransferAsync(transfer.Id, 1, user)).Succeeded);
            var request = new ReceiveInventoryTransferCommand(transfer.Id, 2, [new(line.Id, 2)], Guid.NewGuid());
            await using (var fail = SspRelationalTestDatabase.OpenExisting(db, new RejectTransferReceiptAudit()))
            { await fail.ConfigureRecordScopeAsync(user);await Assert.ThrowsAsync<InvalidOperationException>(() => AtomicInventory(fail).ReceiveTransferAsync(request, user)); }
            db.ChangeTracker.Clear();Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Single(await db.JournalEntries.ToListAsync());
            Assert.Empty(await db.IdempotencyKeys.ToListAsync());Assert.Equal(2, (await db.InventoryTransfers.SingleAsync()).Version);
            var destination = await db.StockBalances.SingleAsync(x => x.WarehouseId == seed.DestinationWarehouse.Id);
            Assert.Equal(0, destination.OnHandQuantity);Assert.Equal(3, destination.InTransitQuantity);
            Assert.Equal(0, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
            Assert.True((await AtomicInventory(db).ReceiveTransferAsync(request, user)).Succeeded);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static IInventoryPostingService AtomicInventory(ApplicationDbContext db)
    { var proxy = DispatchProxy.Create<IInventoryPostingService, AtomicDomainService<IInventoryPostingService>>();var adapter = (AtomicDomainService<IInventoryPostingService>)(object)proxy;adapter.Database = db;adapter.Target = Service(db);return proxy; }

    [Fact]
    public async Task Transfer_posting_applies_both_warehouse_scopes_and_api_role_fields_instead_of_audit_actor_bypass()
    {
        await using var db = CreateDatabase();await VerifyTransferApiBoundaryAsync(db);
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_transfer_api_scope_and_field_boundaries_do_not_inherit_the_administrator_audit_actor()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyTransferApiBoundaryAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task VerifyTransferApiBoundaryAsync(ApplicationDbContext db)
    {
        var (seed, transfer, line) = await TransferFinancialSeedAsync(db, "FIFO", 200);
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "TRANSFER-API", Name = "Transfer API" };db.Roles.Add(role);
        foreach (var resource in new[] { "INVENTORY", "WAREHOUSE", "PRODUCT" })
            db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = resource == "INVENTORY" ? "POST" : "VIEW", IsAllowed = true });
        var client = new ApiClient { ClientId = "transfer-test-client", Name = "Transfer test", RoleId = role.Id, SecretHash = "test-only", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id, ValidFrom = DateTime.UtcNow.AddMinutes(-1) };db.ApiClients.Add(client);
        foreach (var key in new[] { "quantity", "warehouseId", "productId" })
        {
            var field = new FieldDefinition { Resource = "INVENTORY", FieldKey = key, Name = key, IsSensitive = key == "quantity" };db.FieldDefinitions.Add(field);
            db.RoleFieldAccesses.Add(new() { RoleId = role.Id, FieldDefinitionId = field.Id, FormVisible = true, TableVisible = true, CanViewUnmasked = true });
        }
        await db.SaveChangesAsync();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, seed.User.Id.ToString()), new(IntegrationClaimTypes.ApiClientId, client.Id.ToString())], "SOP_API"));
        var service = new SOPDB.Inventory.InventoryPostingService(db, new PermissionChecker(db), new AuditService(db));
        // The client has permission and readable fields, but no warehouse scopes.
        Assert.False((await service.ShipTransferAsync(transfer.Id, 1, user)).Succeeded);
        Assert.Empty(await db.StockLedgerEntries.IgnoreQueryFilters().ToListAsync());
        var branch = new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = role.Id, DimensionType = "BRANCH", ScopeMode = "ALL" };
        var warehouse = new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = role.Id, DimensionType = "WAREHOUSE", ScopeMode = "SELECTED" };
        db.AddRange(branch, warehouse, new UserRoleScopeValue { ScopePolicyId = warehouse.Id, ScopeId = seed.Warehouse.Id });await db.SaveChangesAsync();
        Assert.False((await service.ShipTransferAsync(transfer.Id, 1, user)).Succeeded);
        db.UserRoleScopeValues.Add(new() { ScopePolicyId = warehouse.Id, ScopeId = seed.DestinationWarehouse.Id });await db.SaveChangesAsync();
        Assert.True((await service.ShipTransferAsync(transfer.Id, 1, user)).Succeeded);
        var quantity = await db.FieldDefinitions.SingleAsync(x => x.Resource == "INVENTORY" && x.FieldKey == "quantity");
        var access = await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == quantity.Id);access.CanViewUnmasked = false;await db.SaveChangesAsync();
        Assert.False((await service.ReceiveTransferAsync(new(transfer.Id, 2, [new(line.Id, 1)], Guid.NewGuid()), user)).Succeeded);
        Assert.Single(await db.StockLedgerEntries.IgnoreQueryFilters().ToListAsync());
        access.CanViewUnmasked = true;access.IsReadOnly = true;await db.SaveChangesAsync();
        Assert.False((await service.ReceiveTransferAsync(new(transfer.Id, 2, [new(line.Id, 1)], Guid.NewGuid()), user)).Succeeded);
        access.IsReadOnly = false;await db.SaveChangesAsync();
        var result = await service.ReceiveTransferAsync(new(transfer.Id, 2, [new(line.Id, 1)], Guid.NewGuid()), user);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(2, await db.StockLedgerEntries.IgnoreQueryFilters().CountAsync());
        var remembered = await db.IdempotencyKeys.SingleAsync();Assert.Equal(IntegrationOwnerTypes.ApiClient, remembered.OwnerType);Assert.Equal(client.Id.ToString(), remembered.OwnerId);
    }

    private static async Task<(SeedState Seed, InventoryTransfer Transfer, InventoryTransferLine Line)> TransferFinancialSeedAsync(ApplicationDbContext db, string method, decimal cost)
    {
        var seed = await SeedAsync(db, false);seed.Product.ValuationMethod = method;SeedBalance(db, seed, 3);
        var type = new FinanceAccountType { Code = "TR-AST", Name = "Assets", SystemType = "Asset", NormalBalance = "Debit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var subtype = new FinanceAccountSubtype { Code = "TR-STOCK", Name = "Stock", AccountTypeId = type.Id, SystemBehaviorKey = "STOCK", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };db.AddRange(type, subtype);
        foreach (var role in new[] { "INVENTORY", "IN_TRANSIT" })
        {
            var account = new FinanceAccount { Code = role, AccountNumber = role, Name = role, AccountTypeId = type.Id, AccountSubtypeId = subtype.Id, IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
            db.AddRange(account, new OperationalAccountMapping { Role = role, FinanceAccountId = account.Id });
        }
        var date = DateOnly.FromDateTime(DateTime.UtcNow);var start = new DateOnly(date.Year, 1, 1);var end = new DateOnly(date.Year, 12, 31);
        var year = new FiscalYear { Code = "TR-FY", Name = "Transfer year", StartDate = start, EndDate = end, Status = "Open", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(year, new FiscalPeriod { FiscalYearId = year.Id, PeriodNo = 1, Name = "Transfer period", StartDate = start, EndDate = end, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id });
        db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "transfer-opening", ReceivedQuantity = 3, RemainingQuantity = 3, UnitCost = cost, ReceivedAt = DateTime.UtcNow.AddDays(-1) });
        var transfer = SeedTransfer(db, seed, InventoryTransferStatuses.Draft, 1);transfer.TransferDate = date;var line = SeedTransferLine(db, transfer, seed.Product, 3);
        await db.SaveChangesAsync();return (seed, transfer, line);
    }

    private sealed class RejectTransferReceiptAudit : SaveChangesInterceptor
    { public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        { if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "RECEIVE")) throw new InvalidOperationException("Injected transfer receipt audit failure.");return ValueTask.FromResult(result); } }
}
