using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task Serial_count_records_missing_and_restoration_with_cost_and_history()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db, false); seed.Product.TrackingType = "Serial";
        var balance = SeedBalance(db, seed, 1);
        var unit = new StockLotSerial { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Number = "COUNT-1", Quantity = 1, UnitCost = 125, ReceivedAt = new(2026, 8, 1) };
        db.Add(unit);
        var count = SeedStockCount(db, seed, "Draft", 1); var line = SeedStockCountLine(db, count, seed.Product, 1, 0); line.StockLotSerialId = unit.Id;
        await db.SaveChangesAsync(); var service = Service(db); var principal = Principal(seed.User);
        var missing = await service.PostStockCountAsync(count.Id, count.Version, principal);
        Assert.True(missing.Succeeded, string.Join(";", missing.Errors ?? []));
        Assert.Equal("Missing", unit.Status); Assert.Equal(0, balance.OnHandQuantity); Assert.Equal(2, unit.Version);
        Assert.Equal(125, (await db.StockLedgerEntries.SingleAsync()).UnitCost);
        var restore = SeedStockCount(db, seed, "Draft", 1); restore.Number += "-RESTORE"; restore.CountDate = new(2026, 8, 4);
        var restoreLine = SeedStockCountLine(db, restore, seed.Product, 0, 1); restoreLine.StockLotSerialId = unit.Id;
        await db.SaveChangesAsync(); var result = await service.PostStockCountAsync(restore.Id, restore.Version, principal);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
        Assert.Equal("Available", unit.Status); Assert.Equal(1, balance.OnHandQuantity); Assert.Equal(2, await db.StockUnitEvents.CountAsync());
        Assert.Equal(0, await db.StockLedgerEntries.SumAsync(x => x.Quantity));
    }

    [Fact]
    public async Task Serial_adjustment_rejects_aggregate_quantity_and_never_restores_sold_unit()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db, true); seed.Product.TrackingType = "Serial";
        var reason = SeedReason(db, InventoryAdjustmentTypes.Increase, false);
        var adjustment = SeedAdjustment(db, seed, reason, "Draft", 1);
        var line = SeedAdjustmentLine(db, adjustment, seed.Product, 0, 1);
        await db.SaveChangesAsync(); var service = Service(db); var principal = Principal(seed.User);
        Assert.False((await service.PostAdjustmentAsync(adjustment.Id, adjustment.Version, principal)).Succeeded);
        var sold = new StockLotSerial { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Number = "SOLD", Quantity = 0, Status = "Sold" };
        db.Add(sold); line.StockLotSerialId = sold.Id; await db.SaveChangesAsync();
        Assert.False((await service.PostAdjustmentAsync(adjustment.Id, adjustment.Version, principal)).Succeeded);
        Assert.Equal(0, sold.Quantity); Assert.Empty(db.StockLedgerEntries.Local);
        var transfer = SeedTransfer(db, seed, "Draft", 1); SeedTransferLine(db, transfer, seed.Product, 1); SeedBalance(db, seed, 10); await db.SaveChangesAsync();
        Assert.False((await service.ShipTransferAsync(transfer.Id, transfer.Version, principal)).Succeeded);
    }

    [Fact]
    public async Task Blocked_serial_count_releases_blocked_balance_but_reservations_prevent_missing()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db, false); seed.Product.TrackingType = "Serial";
        var condition = new DistributionReference { Kind = "Condition", Code = "BAD", Name = "Damaged", CanSell = false };
        var balance = SeedBalance(db, seed, 1); balance.BlockedQuantity = 1;
        var unit = new StockLotSerial { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Number = "BLOCKED", Quantity = 1, Status = "Blocked", ConditionId = condition.Id };
        db.AddRange(unit, condition);
        var count = SeedStockCount(db, seed, "Draft", 1); var line = SeedStockCountLine(db, count, seed.Product, 1, 0); line.StockLotSerialId = unit.Id;
        var reservation = new InventoryReservation { Number = "RES-COUNT", ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, StockLotSerialId = unit.Id, RequestedQuantity = 1, ReservedQuantity = 1 };
        db.Add(reservation); await db.SaveChangesAsync(); var service = Service(db); var principal = Principal(seed.User);
        Assert.False((await service.PostStockCountAsync(count.Id, count.Version, principal)).Succeeded);
        reservation.ReleasedQuantity = 1; reservation.Status = "Released"; reservation.Version++; await db.SaveChangesAsync();
        var result = await service.PostStockCountAsync(count.Id, count.Version, principal);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? [])); Assert.Equal(0, balance.BlockedQuantity); Assert.Equal(0, balance.AvailableQuantity);
    }
}
