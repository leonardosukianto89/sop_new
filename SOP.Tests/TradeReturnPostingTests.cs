using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Inventory;
using SOPDB.Finance;
using SOPDB.Services;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Fact]
    public async Task Serialized_purchase_return_reduces_stock_and_offsets_its_payable_once()
    {
        await using var db = CreateDatabase();await VerifySerializedPurchaseExchangeAsync(db);
    }
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_supplier_exchange_preserves_invoice_payable_identity_and_actual_cost_and_rolls_back_failure()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifySerializedPurchaseExchangeAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }
    private async Task VerifySerializedPurchaseExchangeAsync(SOPDB.Persistence.ApplicationDbContext db)
    {
        var seed = await SeedAsync(db); seed.User.IsBuiltinAdmin = true; seed.Product.TrackingType = "Serial"; await db.SaveChangesAsync();
        if (db.Database.IsRelational()) { await db.ConfigureRecordScopeAsync(Principal(seed.User));await StockSwapTestAccounting.ConfigureAsync(db, seed.User.Id); }
        var service = Service(db); var user = Principal(seed.User);
        var pr = await service.CreatePurchaseRequestAsync(new(seed.Branch.Id, seed.Department.Id, seed.Warehouse.Id, seed.Currency.Id, null, new(2026, 7, 1), new(2026, 7, 1), "Manual", null, null, null), user);
        Assert.True(pr.Succeeded, string.Join(";", pr.Errors ?? []));
        Assert.True((await service.AddPurchaseRequestLineAsync(new(pr.Id!.Value, seed.Product.Id, "Stock", "PCS", 2, new(2026, 7, 1), seed.Supplier.Id, 100, null), user)).Succeeded);
        var request = await db.PurchaseRequests.SingleAsync();
        Assert.True((await service.SubmitPurchaseRequestAsync(request.Id, request.Version, user)).Succeeded);
        Assert.True((await service.ApprovePurchaseRequestAsync(request.Id, request.Version, user)).Succeeded);
        var prLine = await db.PurchaseRequestLines.SingleAsync();
        var po = await service.CreatePurchaseOrderFromRequestAsync(new(request.Id, seed.Supplier.Id, seed.PaymentTerm.Id, new(2026, 7, 2), new(2026, 7, 2), 1, 0, null, null, [new(prLine.Id, 2, 100, 0, 0, null)]), user);
        Assert.True(po.Succeeded, string.Join(";", po.Errors ?? []));
        var order = await db.PurchaseOrders.SingleAsync(); Assert.True((await service.ApprovePurchaseOrderAsync(order.Id, order.Version, user)).Succeeded);
        var poLine = await db.PurchaseOrderLines.SingleAsync();
        ReceivedSerialUnit[] units = [new(null, "111111111111111", null, null, null, null), new(null, "222222222222222", null, null, null, null)];
        var receipt = await service.CreatePurchaseReceiptAsync(new(order.Id, "Goods", new(2026, 7, 3), null, null, [new(poLine.Id, 1, 1, 0, 100, null, null, SerialUnits: [units[0]])]), user);
        Assert.True(receipt.Succeeded, string.Join(";", receipt.Errors ?? []));
        var otherReceipt = await service.CreatePurchaseReceiptAsync(new(order.Id, "Goods", new(2026, 7, 3), null, null, [new(poLine.Id, 1, 1, 0, 100, null, null, SerialUnits: [units[1]])]), user);
        Assert.True(otherReceipt.Succeeded, string.Join(";", otherReceipt.Errors ?? []));
        var unitIds = await db.StockLotSerials.Select(x => x.Id).ToArrayAsync();
        var invoiceResult = await service.CreateSupplierInvoiceAsync(new(order.Id, "SUP-RET", new(2026, 7, 4), new(2026, 8, 4), 0, null, null, [new(poLine.Id, null, 2, 100, 0, null, unitIds)]), user);
        Assert.True(invoiceResult.Succeeded, string.Join(";", invoiceResult.Errors ?? []));
        var invoice = await db.SupplierInvoices.SingleAsync(); Assert.True((await service.ApproveSupplierInvoiceAsync(invoice.Id, invoice.Version, user)).Succeeded);
        var line = await db.SupplierInvoiceLines.SingleAsync(); var unit = await db.StockLotSerials.OrderBy(x => x.Number).FirstAsync();
        var swapService = db.Database.IsRelational() ? StockSwapTestAccounting.Atomic(db) : new SOPDB.Inventory.StockUnitSwapService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        var command = new SwapStockUnitCommand("Purchase", unit.Id, unit.Version, line.Id, new(2026, 7, 5), "Replace defective unit", Replacement: new(null, "333333333333333", null, null, null, null));
        if (db.Database.IsRelational())
        {
            unit.UnitCost = 999;await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(user);
            var before = await db.StockLedgerEntries.CountAsync();var journals = await db.JournalEntries.CountAsync();
            await using (var failing = SspRelationalTestDatabase.OpenExisting(db, new StockSwapTestAccounting.RejectSwapAudit()))
            { await failing.ConfigureRecordScopeAsync(user);await Assert.ThrowsAsync<InvalidOperationException>(() => StockSwapTestAccounting.Atomic(failing).SwapAsync(command, user)); }
            Assert.Equal(before, await db.StockLedgerEntries.CountAsync());Assert.Equal(journals, await db.JournalEntries.CountAsync());
            Assert.False(await db.StockSerialIdentifiers.AnyAsync(x => x.Value == "333333333333333"));
            var numbers = new TransactionNumberService(db);var sequence = await db.TransactionSequences.SingleAsync(x => x.DocumentType == "SUPPLIER_INVOICE_OPEN_ITEM");
            sequence.NextNumber = 1;await db.SaveChangesAsync();var original = await db.OpenItems.SingleAsync();
            Assert.NotEqual(original.Number, await numbers.PeekAsync(sequence.DocumentType, sequence.Prefix, sequence.NumericLength));
            Assert.NotEqual(original.Number, await numbers.NextAsync(sequence.DocumentType, sequence.Prefix, sequence.NumericLength));Assert.Equal(200, original.OutstandingAmount);
        }
        var swapped = await swapService.SwapAsync(command, user);
        Assert.True(swapped.Succeeded, swapped.Error);
        Assert.Equal("ReturnedToSupplier", unit.Status);
        unit = await db.StockLotSerials.SingleAsync(x => x.Id == swapped.UnitId);
        Assert.Equal(100, unit.UnitCost);
        if (db.Database.IsRelational())
        {
            var layers = await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost);Assert.Equal(200, layers);
            Assert.All(await db.StockLedgerEntries.Where(x => x.SourceType == "StockUnitSwap").ToListAsync(), x => Assert.Equal(100, x.UnitCost));
            await using (var retry = SspRelationalTestDatabase.OpenExisting(db))
            { await retry.ConfigureRecordScopeAsync(user);Assert.False((await StockSwapTestAccounting.Atomic(retry).SwapAsync(command, user)).Succeeded); }
            Assert.Equal(2, await db.StockLedgerEntries.CountAsync(x => x.SourceType == "StockUnitSwap"));
            Assert.Equal(200, (await db.OpenItems.SingleAsync()).OutstandingAmount);
            Assert.Contains(await new SOPDB.Inventory.StockUnitSwapGuidanceService(db, new SOPDB.Security.PermissionChecker(db)).ExamplesAsync(user), x => x.UnitId == unit.Id && x.InvoiceId == invoice.Id);
            await StockSwapTestAccounting.VerifyAccessAsync(db, user, unit.Id);
        }
        Assert.Equal(2, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        var returns = new TradeReturnService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        var created = await returns.CreateAsync(new("Purchase", invoice.Id, seed.Warehouse.Id, new(2026, 7, 5), "Damaged", null, null, null, [new(line.Id, 1, null, [unit.Id], null)]), user);
        Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        var returned = await db.TradeReturns.SingleAsync();
        var overview = await LoadPurchaseOrderOverviewAsync(db, service, user, order.Id);
        var returnLink = Assert.Single(overview.Relations.Single(x => x.Key == "supplier-return").Items);
        Assert.Equal(returned.Id, returnLink.Id);
        Assert.Equal(invoice.Number, returnLink.Name);
        Assert.Equal("/Returns/Overview", returnLink.TargetPage);
        var firstReceiptOverview = await LoadPurchasingOverviewAsync(db, service, user, receipt.Id!.Value, "receipt");
        var otherReceiptOverview = await LoadPurchasingOverviewAsync(db, service, user, otherReceipt.Id!.Value, "receipt");
        Assert.Equal(invoice.Id, Assert.Single(firstReceiptOverview.Relations.Single(x => x.Key == "invoice").Items).Id);
        Assert.Equal(invoice.Id, Assert.Single(otherReceiptOverview.Relations.Single(x => x.Key == "invoice").Items).Id);
        Assert.Equal(returned.Id, Assert.Single(firstReceiptOverview.Relations.Single(x => x.Key == "supplier-return").Items).Id);
        Assert.Empty(otherReceiptOverview.Relations.Single(x => x.Key == "supplier-return").Items);
        var otherReceiptLine = Assert.Single(otherReceiptOverview.Relations.Single(x => x.Key == "line").Items);
        Assert.Equal("222222222222222", Assert.Single(otherReceiptOverview.ReceivedSerials[otherReceiptLine.Id]).Number);
        var issueLocation = await db.WarehouseProductLocations.SingleAsync();
        issueLocation.IsDefaultIssue = false; await db.SaveChangesAsync();
        var blocked = await returns.PostAsync(returned.Id, returned.Version, user);
        Assert.False(blocked.Succeeded); Assert.Contains("Lokasi produk", string.Join(";", blocked.Errors ?? []));
        Assert.Equal("Draft", returned.Status); Assert.Equal(2, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.False(await db.StockLedgerEntries.AnyAsync(x => x.SourceType == "TradeReturn"));
        issueLocation.IsDefaultIssue = true; await db.SaveChangesAsync();
        var posted = await returns.PostAsync(returned.Id, returned.Version, user);
        Assert.True(posted.Succeeded, string.Join(";", posted.Errors ?? []));
        Assert.Equal(1, (await db.StockBalances.SingleAsync()).OnHandQuantity); Assert.Equal("ReturnedToSupplier", unit.Status); Assert.Equal(0, unit.Quantity);
        Assert.Equal(100, (await db.OpenItems.SingleAsync(x => x.Id == returned.CreditOpenItemId)).OriginalAmount);
        Assert.False((await returns.PostAsync(returned.Id, returned.Version, user)).Succeeded);
        var offset = await returns.OffsetAsync(returned.Id, returned.Version, invoice.OpenItemId!.Value, new(2026, 7, 5), 100, null, user);
        Assert.True(offset.Succeeded, string.Join(";", offset.Errors ?? []));
        Assert.Equal(100, (await db.OpenItems.SingleAsync(x => x.Id == invoice.OpenItemId)).OutstandingAmount);
        Assert.Equal(2, await db.OpenItemSettlementEvents.CountAsync());
    }
}
