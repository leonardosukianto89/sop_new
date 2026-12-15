using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Inventory;
using SOPDB.Sales;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOP.Tests;

public sealed partial class SalesInvoiceServiceTests
{
    [Fact]
    public async Task Serialized_sale_can_swap_twice_then_return_and_offset_without_rewriting_unit_history()
    {
        await using var db = CreateDatabase();await VerifySerializedSalesExchangeAsync(db);
    }
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_customer_exchange_twice_preserves_invoice_receivable_serial_history_and_carrying_cost()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifySerializedSalesExchangeAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }
    private async Task VerifySerializedSalesExchangeAsync(SOPDB.Persistence.ApplicationDbContext db)
    {
        var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true; seed.ProductOne.TrackingType = "Serial";
        seed.OrderOneLineOne.ReservedQuantity = 1;
        var old = new StockLotSerial { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Number = "444444444444444", Quantity = 1, UnitCost = 80, ReceivedAt = new DateTime(2026, 7, 28, 0, 0, 0, DateTimeKind.Utc) };
        var next = new StockLotSerial { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Number = "555555555555555", Quantity = 1, UnitCost = 90, ReceivedAt = old.ReceivedAt };
        var balance = new StockBalance { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, OnHandQuantity = 2, ReservedQuantity = 1 };
        db.AddRange(old, next, balance, new WarehouseProductLocation { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, Shelf = "A" }, new StockSerialIdentifier { StockLotSerialId = old.Id, IdentifierType = "IMEI", SlotNo = 1, IsPrimary = true, Value = old.Number }, new StockSerialIdentifier { StockLotSerialId = next.Id, IdentifierType = "IMEI", SlotNo = 1, IsPrimary = true, Value = next.Number });
        db.InventoryReservations.Add(new InventoryReservation { Number = "RES-SERIAL", ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, SourceType = "SalesOrder", SourceNumber = seed.OrderOne.Number + "/001", RequestedQuantity = 1, ReservedQuantity = 1 });
        await db.SaveChangesAsync(); var user = Principal(seed.User);
        if (db.Database.IsRelational())
        {
            await StockSwapTestAccounting.ConfigureAsync(db, seed.User.Id);
            foreach (var unit in new[] { old, next }) db.InventoryCostLayers.Add(new() { ProductId = unit.ProductId, WarehouseId = unit.WarehouseId, StockLotSerialId = unit.Id, SourceKey = "swap-opening-" + unit.Id, ReceivedQuantity = 1, RemainingQuantity = 1, UnitCost = unit.UnitCost, ReceivedAt = unit.ReceivedAt!.Value });
            await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(user);
        }
        var orders = new SalesOrderService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        var issued = await orders.CreateGoodsIssueAsync(new(seed.OrderOne.Id, seed.OrderOne.Version, new(2026, 7, 29), null, null, [new(seed.OrderOneLineOne.Id, 1, [old.Id])]), user);
        Assert.True(issued.Succeeded, string.Join(";", issued.Errors ?? []));
        var invoices = Service(db);
        var created = await invoices.CreateAsync(new(seed.Branch.Id, new(2026, 7, 30), new(2026, 8, 30), 0, null, null, [new(seed.OrderOneLineOne.Id, 1, null, [old.Id])]), user);
        Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        var invoice = await db.SalesInvoices.SingleAsync(); Assert.True((await invoices.ApproveAsync(new(invoice.Id, invoice.Version), user)).Succeeded);
        var line = await db.SalesInvoiceLines.SingleAsync(); var originalSnapshot = await db.StockUnitSales.SingleAsync();
        SOPAPPLICATION.Inventory.IStockUnitSwapService swaps = db.Database.IsRelational() ? StockSwapTestAccounting.Atomic(db) : new StockUnitSwapService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        if (db.Database.IsRelational()) { old.UnitCost = 999;await db.SaveChangesAsync(); }
        var command = new SOPAPPLICATION.Inventory.SwapStockUnitCommand("Sales", old.Id, old.Version, line.Id, new(2026, 7, 31), "Replacement", next.Id, next.Version);
        SOPAPPLICATION.Inventory.StockUnitOperationResult first;
        if (db.Database.IsRelational())
        {
            var other = User("other-swap-operator");other.EmailCanonical = other.Email!;other.IsBuiltinAdmin = true;db.Add(other);await db.SaveChangesAsync();var otherUser = Principal(other);
            await using var one = SspRelationalTestDatabase.OpenExisting(db);await using var two = SspRelationalTestDatabase.OpenExisting(db);
            await one.ConfigureRecordScopeAsync(user);await two.ConfigureRecordScopeAsync(otherUser);
            var competing = await Task.WhenAll(StockSwapTestAccounting.Atomic(one).SwapAsync(command, user), StockSwapTestAccounting.Atomic(two).SwapAsync(command, otherUser));
            Assert.Single(competing.Where(x => x.Succeeded));first = competing.Single(x => x.Succeeded);
            await db.Entry(old).ReloadAsync();await db.Entry(next).ReloadAsync();await db.Entry(balance).ReloadAsync();
            var audit = await db.AuditLogs.SingleAsync(x => x.Action == "SWAP_UNIT");Assert.Contains(audit.ActorUserId, new Guid?[] { seed.User.Id, other.Id });
        }
        else first = await swaps.SwapAsync(command, user);
        Assert.True(first.Succeeded, first.Error); Assert.Equal("Available", old.Status); Assert.Equal("Sold", next.Status); Assert.Equal(1, balance.OnHandQuantity);
        if (db.Database.IsRelational())
        {
            Assert.Equal(80, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
            Assert.Equal(80, (await db.StockLedgerEntries.SingleAsync(x => x.MovementType == "SalesSwapIn")).UnitCost);
        }
        var second = await swaps.SwapAsync(new("Sales", next.Id, next.Version, line.Id, new(2026, 8, 1), "Restore original unit", old.Id, old.Version), user);
        Assert.True(second.Succeeded, second.Error);
        Assert.Equal(3, await db.StockUnitSales.CountAsync()); Assert.Equal(1, await db.StockUnitSales.CountAsync(x => !x.IsReturned));
        Assert.Equal(old.Number, originalSnapshot.Imei1);
        if (db.Database.IsRelational())
        {
            Assert.Equal(90, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));Assert.Equal(4, await db.StockLedgerEntries.CountAsync(x => x.SourceType == "StockUnitSwap"));
            Assert.Equal(invoice.TotalAmount, (await db.OpenItems.SingleAsync()).OutstandingAmount);
        }
        var returns = new TradeReturnService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        var returned = await returns.CreateAsync(new("Sales", invoice.Id, seed.Warehouse.Id, new(2026, 8, 2), "Return", null, null, null, [new(line.Id, 1, null, [old.Id], null)]), user);
        Assert.True(returned.Succeeded, string.Join(";", returned.Errors ?? []));
        var document = await db.TradeReturns.SingleAsync();
        var receiptLocation = await db.WarehouseProductLocations.SingleAsync();
        receiptLocation.IsDefaultReceipt = false; await db.SaveChangesAsync();
        var blocked = await returns.PostAsync(document.Id, document.Version, user);
        Assert.False(blocked.Succeeded); Assert.Contains("Lokasi produk", string.Join(";", blocked.Errors ?? []));
        Assert.Equal("Draft", document.Status); Assert.Equal(1, balance.OnHandQuantity); Assert.Equal("Sold", old.Status);
        Assert.False(await db.StockLedgerEntries.AnyAsync(x => x.SourceType == "TradeReturn"));
        receiptLocation.IsDefaultReceipt = true; await db.SaveChangesAsync();
        var posted = await returns.PostAsync(document.Id, document.Version, user);
        Assert.True(posted.Succeeded, string.Join(";", posted.Errors ?? [])); Assert.Equal(2, balance.OnHandQuantity);
        Assert.Equal(80, (await db.StockLedgerEntries.SingleAsync(x => x.SourceType == "TradeReturn")).UnitCost);
        var offset = await returns.OffsetAsync(document.Id, document.Version, invoice.OpenItemId!.Value, new(2026, 8, 2), document.TotalAmount, null, user);
        Assert.True(offset.Succeeded, string.Join(";", offset.Errors ?? [])); Assert.Equal(0, (await db.OpenItems.SingleAsync(x => x.Id == invoice.OpenItemId)).OutstandingAmount);
    }
}
