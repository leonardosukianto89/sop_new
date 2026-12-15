using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Seeding;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed class DemoLocationSeedDataTests
{
    [Fact]
    public async Task Preparation_covers_stock_units_order_and_return_pairs_without_changing_business_balances()
    {
        await using var db = Database();
        var (admin, product, warehouses) = await SeedAsync(db);
        var stock = new StockBalance { ProductId = product.Id, WarehouseId = warehouses[0].Id, OnHandQuantity = 8, ReservedQuantity = 2, Shelf = "ACTUAL-A", Version = 6 };
        var unit = new StockLotSerial { ProductId = product.Id, WarehouseId = warehouses[1].Id, Number = "EXISTING-UNIT", Quantity = 1, TrackingType = "Serial", Shelf = "ACTUAL-B", Version = 4 };
        var order = new SalesOrder { Number = "EXISTING-SO", CreatedBy = admin.Id, OrderDate = new(2026, 10, 1), Subtotal = 100, GrandTotal = 100, Version = 3 };
        var orderLine = new SalesOrderLine { SalesOrderId = order.Id, ProductId = product.Id, WarehouseId = warehouses[2].Id, Quantity = 1, UnitPrice = 100, BaseUnitPrice = 100, LineNumber = 1, Description = "Existing item", LineTotal = 100 };
        var returned = new TradeReturn { Number = "EXISTING-SR", WarehouseId = warehouses[3].Id, CreatedBy = admin.Id };
        db.AddRange(stock, unit, order, orderLine, returned, new TradeReturnLine { TradeReturnId = returned.Id, ProductId = product.Id, Quantity = 1 });
        await db.SaveChangesAsync();
        await DemoLocationSeedData.EnsureAsync(db);
        var locations = await db.WarehouseProductLocations.OrderBy(x => x.Shelf).ToListAsync();
        Assert.Equal(4, locations.Count);
        Assert.All(locations, x => { Assert.True(x.IsActive && x.IsDefaultIssue && x.IsDefaultReceipt); Assert.Equal(admin.Id, x.UpdatedBy); });
        Assert.Contains(locations, x => x.WarehouseId == warehouses[0].Id && x.Shelf == "ACTUAL-A");
        Assert.Contains(locations, x => x.WarehouseId == warehouses[1].Id && x.Shelf == "ACTUAL-B");
        Assert.Contains(locations, x => x.WarehouseId == warehouses[3].Id && x.Shelf == "DEMO-WH4-PR1");
        Assert.Equal(8, stock.OnHandQuantity); Assert.Equal(2, stock.ReservedQuantity); Assert.Equal(6, stock.Version);
        Assert.Equal(1, unit.Quantity); Assert.Equal("ACTUAL-B", unit.Shelf); Assert.Equal(4, unit.Version);
        Assert.Equal("Draft", order.Status); Assert.Equal(3, order.Version); Assert.Equal("Draft", returned.Status);
        Assert.Empty(await db.StockLedgerEntries.ToListAsync()); Assert.Empty(await db.InventoryCostLayers.ToListAsync()); Assert.Empty(await db.JournalEntries.ToListAsync());
        Assert.Equal(4, await db.AuditLogs.CountAsync(x => x.Action == "SEED" && x.ActorUserId == admin.Id));
        Assert.Single(await db.SystemSettings.Where(x => x.SettingKey == DemoLocationSeedData.Marker).ToListAsync());
    }

    [Fact]
    public async Task Existing_inactive_custom_mapping_and_later_administrator_removal_are_preserved()
    {
        await using var db = Database();
        var (admin, product, warehouses) = await SeedAsync(db);
        var custom = new WarehouseProductLocation { WarehouseId = warehouses[0].Id, ProductId = product.Id, Shelf = "ADMIN-KEEP", IsActive = false, IsDefaultIssue = false, IsDefaultReceipt = false, Version = 9, UpdatedBy = admin.Id };
        db.AddRange(custom, new StockBalance { ProductId = product.Id, WarehouseId = warehouses[0].Id, OnHandQuantity = 3 }, new StockBalance { ProductId = product.Id, WarehouseId = warehouses[1].Id, OnHandQuantity = 2 });
        await db.SaveChangesAsync();
        await DemoLocationSeedData.EnsureAsync(db);
        Assert.Equal(2, await db.WarehouseProductLocations.CountAsync());
        Assert.Equal("ADMIN-KEEP", custom.Shelf); Assert.False(custom.IsActive); Assert.False(custom.IsDefaultIssue); Assert.Equal(9, custom.Version);
        var added = await db.WarehouseProductLocations.SingleAsync(x => x.WarehouseId == warehouses[1].Id);
        db.Remove(added); await db.SaveChangesAsync();
        var auditCount = await db.AuditLogs.CountAsync();
        await DemoLocationSeedData.EnsureAsync(db);
        Assert.Single(await db.WarehouseProductLocations.ToListAsync()); Assert.Equal(auditCount, await db.AuditLogs.CountAsync());
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Demo", false)]
    public async Task Preparation_requires_demo_mode_and_an_active_administrator(string mode, bool activeAdmin)
    {
        await using var db = Database(); var (admin, product, warehouses) = await SeedAsync(db);
        (await db.SystemSettings.SingleAsync()).Value = mode; admin.Status = activeAdmin ? "Active" : "Disabled";
        db.StockBalances.Add(new StockBalance { ProductId = product.Id, WarehouseId = warehouses[0].Id, OnHandQuantity = 1 });
        await db.SaveChangesAsync(); await DemoLocationSeedData.EnsureAsync(db);
        Assert.Empty(await db.WarehouseProductLocations.ToListAsync()); Assert.False(await db.SystemSettings.AnyAsync(x => x.SettingKey == DemoLocationSeedData.Marker));
    }

    [Fact]
    public async Task Conflicting_physical_shelves_and_inactive_or_nonstock_masters_need_administrator_configuration()
    {
        await using var db = Database(); var (_, product, warehouses) = await SeedAsync(db);
        warehouses[1].IsActive = false;
        var service = new Product { Code = "SERVICE", Name = "Service", IsInventoryItem = false, ProductType = "Service" };
        db.AddRange(service, new StockBalance { ProductId = product.Id, WarehouseId = warehouses[0].Id, OnHandQuantity = 3, Shelf = "A" },
            new StockLotSerial { ProductId = product.Id, WarehouseId = warehouses[0].Id, Number = "AT-B", Quantity = 1, Shelf = "B" },
            new StockBalance { ProductId = product.Id, WarehouseId = warehouses[1].Id, OnHandQuantity = 2 },
            new StockBalance { ProductId = service.Id, WarehouseId = warehouses[2].Id, OnHandQuantity = 1 });
        await db.SaveChangesAsync(); await DemoLocationSeedData.EnsureAsync(db);
        Assert.Empty(await db.WarehouseProductLocations.ToListAsync());
        Assert.Equal(6, await db.StockBalances.SumAsync(x => x.OnHandQuantity));
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("demo-locations-" + Guid.NewGuid()).Options);
    private static async Task<(ApplicationUser Admin, Product Product, Warehouse[] Warehouses)> SeedAsync(ApplicationDbContext db)
    {
        var admin = new ApplicationUser { UserName = "admin-locations", FullName = "Administrator", IsBuiltinAdmin = true, Status = "Active" };
        var product = new Product { Code = "PR1", Name = "Existing stock", TrackingType = "None", IsInventoryItem = true };
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        var branches = Enumerable.Range(1, 4).Select(x => new Branch { Code = "BR" + x, Name = "Branch " + x, CompanyId = company.Id }).ToArray();
        var warehouses = branches.Select((item, index) => new Warehouse { Code = "WH" + (index + 1), Name = "Warehouse " + (index + 1), BranchId = item.Id }).ToArray();
        db.Add(company);
        db.AddRange(branches);
        db.AddRange(admin, product, new SystemSetting { Module = "Setup", SettingKey = "setup.mode", Value = "Demo" }); db.AddRange(warehouses);
        await db.SaveChangesAsync(); return (admin, product, warehouses);
    }
}
