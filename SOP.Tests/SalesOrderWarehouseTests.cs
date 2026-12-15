using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesOrderServiceTests
{
    [Fact]
    public async Task Draft_line_without_warehouse_can_be_assigned_and_submit_reserves_that_warehouse()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = DomainIntegrationEventAssertions.Atomic<ISalesOrderService>(db, Service(db));
        var principal = Principal(seed.User);
        var created = await service.CreateFromQuotationAsync(new(seed.Quotation.Id, new(2026, 7, 29), null,
            new Dictionary<Guid, decimal> { [seed.LineOne.Id] = 2 }, null, "warehouse-edit"), principal);
        Assert.True(created.Succeeded);
        var order = await db.SalesOrders.SingleAsync();
        var line = await db.SalesOrderLines.SingleAsync();
        var total = order.GrandTotal;
        var oldVersion = order.Version;
        var result = await service.UpdateLineWarehouseAsync(new(order.Id, line.Id, seed.Warehouse.Id, oldVersion), principal);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
        Assert.Equal(seed.Warehouse.Id, line.WarehouseId);
        Assert.Equal(oldVersion + 1, order.Version);
        Assert.Equal(total, order.GrandTotal);
        Assert.Empty(await db.StockLedgerEntries.ToListAsync());
        Assert.Empty(await db.InventoryReservations.ToListAsync());
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "UPDATE_WAREHOUSE").ToListAsync());
        Assert.True((await service.SubmitAsync(new(order.Id, order.Version), principal)).Succeeded);
        Assert.Equal(2, (await db.StockBalances.SingleAsync(x => x.ProductId == seed.ProductOne.Id)).ReservedQuantity);
        Assert.Equal(2, line.ReservedQuantity);
        var confirmedVersion = order.Version;
        Assert.False((await service.UpdateLineWarehouseAsync(new(order.Id, line.Id, seed.Warehouse.Id, confirmedVersion), principal)).Succeeded);
        Assert.Equal(confirmedVersion, order.Version);
    }

    [Theory]
    [InlineData("stale")]
    [InlineData("inactive")]
    [InlineData("unknown-warehouse")]
    [InlineData("wrong-line")]
    [InlineData("reserved")]
    [InlineData("delivered")]
    [InlineData("invoiced")]
    public async Task Invalid_warehouse_update_does_not_change_order_or_stock(string reason)
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        var line = SalesOrderLine(order, seed.LineOne, 1);
        db.AddRange(order, line);
        if (reason == "inactive") seed.Warehouse.IsActive = false;
        if (reason == "reserved") line.ReservedQuantity = 1;
        if (reason == "delivered") line.DeliveredQuantity = 1;
        if (reason == "invoiced") line.InvoicedQuantity = 1;
        await db.SaveChangesAsync();
        var result = await Service(db).UpdateLineWarehouseAsync(new(order.Id,
            reason == "wrong-line" ? Guid.NewGuid() : line.Id,
            reason == "unknown-warehouse" ? Guid.NewGuid() : seed.Warehouse.Id,
            reason == "stale" ? 0 : order.Version), Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Null(line.WarehouseId);
        Assert.Equal(1, order.Version);
        Assert.Empty(await db.AuditLogs.ToListAsync());
        Assert.Empty(await db.InventoryReservations.ToListAsync());
    }

    [Theory]
    [InlineData("BRANCH")]
    [InlineData("WAREHOUSE")]
    [InlineData("OWNERSHIP")]
    [InlineData("EDIT_PERMISSION")]
    public async Task Warehouse_update_enforces_sales_edit_and_all_scope_dimensions(string denied)
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var order = SalesOrder(seed); var line = SalesOrderLine(order, seed.LineOne, 1);
        db.AddRange(order, line); await db.SaveChangesAsync();
        await SalesOnlyAccessAsync(db, seed);
        if (denied == "EDIT_PERMISSION")
            (await db.RolePermissions.SingleAsync(x => x.Resource == "SALES_ORDER" && x.Action == "EDIT")).IsAllowed = false;
        else (await db.UserRoleScopePolicies.SingleAsync(x => x.DimensionType == denied)).ScopeMode = "NONE";
        await db.SaveChangesAsync();
        var service = new SalesOrderService(db, new PermissionChecker(db), new TransactionNumberService(db), new AuditService(db));
        Assert.False((await service.UpdateLineWarehouseAsync(new(order.Id, line.Id, seed.Warehouse.Id, 1), Principal(seed.User))).Succeeded);
        Assert.Null(line.WarehouseId); Assert.Equal(1, order.Version);
    }

    [Fact]
    public async Task Warehouse_update_changes_only_selected_line_and_rejects_a_line_from_another_order()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var order = SalesOrder(seed); var other = SalesOrder(seed); other.Number = "SO0002";
        var line = SalesOrderLine(order, seed.LineOne, 1, seed.Warehouse.Id);
        var otherLine = SalesOrderLine(other, seed.LineTwo, 1, seed.Warehouse.Id);
        var target = new Warehouse { Code = "WH-SECOND", Name = "Second", BranchId = seed.Warehouse.BranchId };
        db.AddRange(order, other, line, otherLine, target); await db.SaveChangesAsync();
        var service = Service(db); var user = Principal(seed.User);
        Assert.False((await service.UpdateLineWarehouseAsync(new(order.Id, otherLine.Id, target.Id, 1), user)).Succeeded);
        Assert.True((await service.UpdateLineWarehouseAsync(new(order.Id, line.Id, target.Id, 1), user)).Succeeded);
        Assert.Equal(target.Id, line.WarehouseId); Assert.Equal(seed.Warehouse.Id, otherLine.WarehouseId);
    }
}
