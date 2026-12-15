using Microsoft.EntityFrameworkCore;
using SOPDB.Inventory;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData("FIFO", 10, 200)]
    [InlineData("MovingAverage", 15, 150)]
    public async Task Issue_cost_and_remaining_layers_reconcile_for_fifo_and_average(string method, decimal expectedUnitCost, decimal expectedRemainingValue)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        seed.Product.ValuationMethod = method;
        var balance = SeedBalance(db, seed, 20);
        db.InventoryCostLayers.AddRange(
            new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "first", ReceivedQuantity = 10, RemainingQuantity = 10, UnitCost = 10, ReceivedAt = DateTime.UtcNow.AddDays(-2) },
            new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "second", ReceivedQuantity = 10, RemainingQuantity = 10, UnitCost = 20, ReceivedAt = DateTime.UtcNow.AddDays(-1) });
        await db.SaveChangesAsync();
        var movement = new StockLedgerEntry { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id,
            MovementType = "SalesGoodsIssue", SourceType = "SalesOrder", SourceNumber = "COST-TEST", Quantity = -10 };
        db.Add(movement);
        await new InventoryValuationService(db).ApplyAsync(movement, CancellationToken.None);
        balance.OnHandQuantity -= 10; balance.Version++;
        await db.SaveChangesAsync();
        Assert.Equal(expectedUnitCost, movement.UnitCost);
        Assert.Equal(10, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
        Assert.Equal(expectedRemainingValue, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
        Assert.Equal(300m, expectedRemainingValue + -movement.Quantity * movement.UnitCost);
        Assert.Equal(10, await db.InventoryCostAllocations.SumAsync(x => x.Quantity));
    }

    [Fact]
    public async Task Moving_average_uses_the_product_pool_when_the_physical_issue_selects_a_lot()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db, false);
        seed.Product.ValuationMethod = "MovingAverage";
        var lot = Guid.NewGuid();
        db.InventoryCostLayers.AddRange(
            new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, StockLotSerialId = lot, SourceKey = "lot-first", ReceivedQuantity = 10, RemainingQuantity = 10, UnitCost = 10, ReceivedAt = DateTime.UtcNow.AddDays(-2) },
            new InventoryCostLayer { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, StockLotSerialId = Guid.NewGuid(), SourceKey = "lot-second", ReceivedQuantity = 10, RemainingQuantity = 10, UnitCost = 20, ReceivedAt = DateTime.UtcNow.AddDays(-1) });
        await db.SaveChangesAsync();
        var movement = new StockLedgerEntry { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, StockLotSerialId = lot, Quantity = -10 };
        await new InventoryValuationService(db).ApplyAsync(movement, CancellationToken.None);
        Assert.Equal(15m, movement.UnitCost);
        Assert.Equal(150m, db.InventoryCostLayers.Local.Sum(x => x.UnitCost * x.RemainingQuantity));
    }
}
