using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesOrderServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Sales_goods_issue_posts_actual_cost_without_inventory_list_permission(bool serial)
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        seed.ProductOne.TrackingType = serial ? "Serial" : "None";
        var asset = new FinanceAccountType { Code = "STOCK-ASSET", Name = "Asset", SystemType = "Asset", NormalBalance = "Debit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var expense = new FinanceAccountType { Code = "STOCK-EXPENSE", Name = "Expense", SystemType = "Expense", NormalBalance = "Debit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(asset, expense);
        foreach (var pair in new[] { (Role: "INVENTORY", Type: asset), (Role: "COGS", Type: expense) })
        {
            var subtype = new FinanceAccountSubtype { Code = pair.Role, Name = pair.Role, AccountTypeId = pair.Type.Id, SystemBehaviorKey = pair.Role, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
            var account = new FinanceAccount { Code = pair.Role, AccountNumber = pair.Role, Name = pair.Role, AccountTypeId = pair.Type.Id, AccountSubtypeId = subtype.Id, IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
            db.AddRange(subtype, account, new OperationalAccountMapping { Role = pair.Role, FinanceAccountId = account.Id });
        }
        var year = new FiscalYear { Code = "STOCK-FY", Name = "Stock year", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Status = "Open", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(year, new FiscalPeriod { FiscalYearId = year.Id, PeriodNo = 7, Name = "July", StartDate = new(2026, 7, 1), EndDate = new(2026, 7, 31), CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id });
        StockLotSerial? unit = serial ? new() { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Number = "SALES-SCOPE-SERIAL", Quantity = 1, Status = "Available", Shelf = "ISSUE", UnitCost = 25 } : null;
        if (unit is not null) db.Add(unit);
        db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, StockLotSerialId = unit?.Id, SourceKey = "sales-scope-cost", ReceivedQuantity = serial ? 1 : 100, RemainingQuantity = serial ? 1 : 100, UnitCost = 25, ReceivedAt = new(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc) });
        if (serial) db.InventoryCostLayers.Add(new InventoryCostLayer { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "other-opening", ReceivedQuantity = 99, RemainingQuantity = 99, UnitCost = 25, ReceivedAt = new(2026, 7, 1, 0, 0, 0, DateTimeKind.Utc) });
        (await db.WarehouseProductLocations.SingleAsync(x => x.ProductId == seed.ProductOne.Id && x.WarehouseId == seed.Warehouse.Id)).Shelf = "ISSUE";
        await db.SaveChangesAsync();
        var created = await Service(db).CreateFromQuotationAsync(new(seed.Quotation.Id, new(2026, 7, 29), seed.Warehouse.Id,
            new Dictionary<Guid, decimal> { [seed.LineOne.Id] = 1 }, null, "stock-scope-issue"), Principal(seed.User));
        Assert.True(created.Succeeded); await SalesOnlyAccessAsync(db, seed);
        var user = Principal(seed.User); var checker = new PermissionChecker(db); var service = new SalesOrderService(db, checker, new TransactionNumberService(db), new AuditService(db));
        var order = await db.SalesOrders.SingleAsync(); Assert.True((await service.SubmitAsync(new(order.Id, order.Version), user)).Succeeded);
        var line = await db.SalesOrderLines.SingleAsync();
        Assert.False(await checker.HasPermissionAsync(user, "INVENTORY", "VIEW")); Assert.Empty(await db.StockBalances.ToListAsync());
        if (serial)
        {
            var choices = await SOP.Services.SerialUnitChoices.ForLineAsync(db, line.Id, false, user);
            Assert.True(choices.Required); Assert.Equal(unit!.Id.ToString(), choices.Items.Single().Value);
            Assert.Empty(await db.StockLotSerials.ToListAsync());
        }
        var result = await service.CreateGoodsIssueAsync(new(order.Id, order.Version, new(2026, 7, 29), null, "sales-scope-issue-once", [new(line.Id, 1, unit is null ? null : [unit.Id])]), user);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
        Assert.Equal(99, (await db.StockBalances.IgnoreQueryFilters().SingleAsync(x => x.ProductId == seed.ProductOne.Id)).OnHandQuantity);
        Assert.Equal(0, await db.StockBalances.IgnoreQueryFilters().SumAsync(x => x.ReservedQuantity));
        var movement = await db.StockLedgerEntries.IgnoreQueryFilters().SingleAsync(); Assert.Equal(-1, movement.Quantity); Assert.Equal(25, movement.UnitCost);
        var journal = await db.JournalEntries.IgnoreQueryFilters().SingleAsync(); Assert.Equal(25, journal.TotalDebit); Assert.Equal(25, journal.TotalCredit); Assert.Equal(seed.User.Id, journal.CreatedBy);
        Assert.Equal(99, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
        Assert.Empty(await db.StockBalances.ToListAsync());
        if (unit is not null) { Assert.Equal("Sold", unit.Status); Assert.Equal(0, unit.Quantity); }
    }

    [Fact]
    public async Task Sales_submit_reserves_visible_order_stock_without_granting_inventory_list_access_and_cancel_releases_it()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var created = await Service(db).CreateFromQuotationAsync(new(seed.Quotation.Id, new(2026, 7, 29), seed.Warehouse.Id,
            new Dictionary<Guid, decimal> { [seed.LineOne.Id] = 2 }, null, "stock-scope-submit"), Principal(seed.User));
        Assert.True(created.Succeeded);
        await SalesOnlyAccessAsync(db, seed);
        var checker = new PermissionChecker(db); var user = Principal(seed.User);
        Assert.False(await checker.HasPermissionAsync(user, "INVENTORY", "VIEW")); Assert.Empty(await db.StockBalances.ToListAsync());
        var service = new SalesOrderService(db, checker, new TransactionNumberService(db), new AuditService(db));
        var order = await db.SalesOrders.SingleAsync();
        var submitted = await service.SubmitAsync(new(order.Id, order.Version), user);
        Assert.True(submitted.Succeeded, string.Join(";", submitted.Errors ?? []));
        Assert.Equal("Confirmed", order.Status);
        Assert.Equal(2, (await db.StockBalances.IgnoreQueryFilters().SingleAsync(x => x.ProductId == seed.ProductOne.Id)).ReservedQuantity);
        Assert.Equal(2, (await db.SalesOrderLines.SingleAsync()).ReservedQuantity);
        Assert.Single(await db.InventoryReservations.IgnoreQueryFilters().ToListAsync());
        Assert.Empty(await db.StockBalances.ToListAsync());
        var cancelled = await service.CancelAsync(new(order.Id, "Customer cancelled before delivery", order.Version), user);
        Assert.True(cancelled.Succeeded, string.Join(";", cancelled.Errors ?? []));
        Assert.Equal(0, await db.StockBalances.IgnoreQueryFilters().SumAsync(x => x.ReservedQuantity));
        Assert.Equal("Released", (await db.InventoryReservations.IgnoreQueryFilters().SingleAsync()).Status);
        Assert.Empty(await db.StockLedgerEntries.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Confirmed_backorder_can_reserve_replenished_stock_once_without_duplicate_backorder_tasks()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var balance = await db.StockBalances.SingleAsync(x => x.ProductId == seed.ProductOne.Id); balance.OnHandQuantity = 0; await db.SaveChangesAsync();
        var created = await Service(db).CreateFromQuotationAsync(new(seed.Quotation.Id, new(2026, 7, 29), seed.Warehouse.Id,
            new Dictionary<Guid, decimal> { [seed.LineOne.Id] = 2 }, null, "stock-scope-backorder"), Principal(seed.User));
        Assert.True(created.Succeeded); await SalesOnlyAccessAsync(db, seed);
        var user = Principal(seed.User); var service = new SalesOrderService(db, new PermissionChecker(db), new TransactionNumberService(db), new AuditService(db));
        var order = await db.SalesOrders.SingleAsync(); Assert.True((await service.SubmitAsync(new(order.Id, order.Version), user)).Succeeded);
        Assert.Equal("Backordered", (await db.SalesOrderLines.SingleAsync()).FulfillmentStatus);
        var tasks = await db.WorkTasks.IgnoreQueryFilters().CountAsync(); var version = order.Version;
        var noStock = await service.ReserveAvailableStockAsync(new(order.Id, version), user);
        Assert.False(noStock.Succeeded); Assert.Contains("No available stock", string.Join(";", noStock.Errors ?? [])); Assert.Equal(version, order.Version);
        balance.OnHandQuantity = 2; await db.SaveChangesAsync(); // Replenishment fixture; no receipt posting is claimed.
        var reserved = await service.ReserveAvailableStockAsync(new(order.Id, version), user);
        Assert.True(reserved.Succeeded, string.Join(";", reserved.Errors ?? [])); Assert.Equal(version + 1, order.Version);
        Assert.Equal(2, balance.ReservedQuantity); Assert.Equal("Reserved", (await db.SalesOrderLines.SingleAsync()).FulfillmentStatus);
        Assert.Single(await db.InventoryReservations.IgnoreQueryFilters().ToListAsync()); Assert.Equal(tasks, await db.WorkTasks.IgnoreQueryFilters().CountAsync());
        Assert.False((await service.ReserveAvailableStockAsync(new(order.Id, version), user)).Succeeded);
        Assert.False((await service.ReserveAvailableStockAsync(new(order.Id, order.Version), user)).Succeeded);
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "RESERVE_STOCK").ToListAsync()); Assert.Equal(2, balance.ReservedQuantity);
    }

    [Theory]
    [InlineData("BRANCH")]
    [InlineData("WAREHOUSE")]
    [InlineData("OWNERSHIP")]
    public async Task Sales_stock_scope_denial_cannot_turn_into_a_false_backorder_or_reservation(string dimension)
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var created = await Service(db).CreateFromQuotationAsync(new(seed.Quotation.Id, new(2026, 7, 29), seed.Warehouse.Id,
            new Dictionary<Guid, decimal> { [seed.LineOne.Id] = 2 }, null, "stock-scope-denied"), Principal(seed.User));
        Assert.True(created.Succeeded); await SalesOnlyAccessAsync(db, seed);
        (await db.UserRoleScopePolicies.SingleAsync(x => x.UserId == seed.User.Id && x.DimensionType == dimension)).ScopeMode = "NONE";
        await db.SaveChangesAsync();
        var service = new SalesOrderService(db, new PermissionChecker(db), new TransactionNumberService(db), new AuditService(db));
        var result = await service.SubmitAsync(new(created.Id!.Value, 1), Principal(seed.User));
        Assert.False(result.Succeeded); Assert.Equal("Draft", (await db.SalesOrders.IgnoreQueryFilters().SingleAsync()).Status);
        Assert.Equal(0, await db.StockBalances.IgnoreQueryFilters().SumAsync(x => x.ReservedQuantity));
        Assert.Empty(await db.InventoryReservations.IgnoreQueryFilters().ToListAsync()); Assert.Empty(await db.WorkTasks.IgnoreQueryFilters().ToListAsync());
    }

    private static async Task SalesOnlyAccessAsync(ApplicationDbContext db, SeedState seed)
    {
        seed.User.IsBuiltinAdmin = false;
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "SALESONLY", Name = "Sales order operations only" };
        db.Add(role); db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = seed.User.Id });
        foreach (var resource in new[] { "SALES_ORDER", "PRODUCT", "WAREHOUSE", "QUOTATION", "BUSINESS_PARTNER", "OPPORTUNITY" })
        foreach (var action in resource == "SALES_ORDER" ? new[] { "VIEW", "EDIT", "SUBMIT", "APPROVE", "CANCEL" } : new[] { "VIEW" })
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = resource, Action = action, IsAllowed = true });
        foreach (var dimension in ScopeDimensions.All)
            db.UserRoleScopePolicies.Add(new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = role.Id, DimensionType = dimension, ScopeMode = "ALL" });
        await db.SaveChangesAsync();
    }
}
