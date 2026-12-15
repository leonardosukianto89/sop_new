using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Services;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    private static StandaloneTransactionService Direct(SOPDB.Persistence.ApplicationDbContext db) =>
        new(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
    private static StandaloneTransactionCommand DirectCommand(SeedState s, string kind, decimal quantity = 1,
        decimal price = 100, decimal cost = 80, string? serial = null) => new(Guid.NewGuid(), kind, s.Supplier.Id,
            s.Branch.Id, s.Currency.Id, s.Warehouse.Id, new(2026, 11, 13), new(2026, 11, 13),
            "EXT-" + Guid.NewGuid().ToString("N"), "Transaksi historis langsung", [new(s.Product.Id, quantity, price, UnitCost: cost, SerialNumbers: serial)]);

    [Fact]
    public async Task Standalone_stock_documents_change_stock_and_credit_without_creating_orders_or_invoices()
    {
        await using var db = CreateDatabase(); var s = await SeedAsync(db);
        s.User.IsBuiltinAdmin = true; s.Supplier.PartnerType = "Both"; s.Product.IsSellable = true; await db.SaveChangesAsync();
        var direct = Direct(db); var user = Principal(s.User);
        var receipt = DirectCommand(s, "receipt", 5);
        var created = await direct.CreateAsync(receipt, user); Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        Assert.True((await direct.CreateAsync(receipt, user)).Succeeded);
        Assert.False((await direct.CreateAsync(receipt with { Note = "Changed" }, user)).Succeeded);
        Assert.Equal(5, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.Null((await db.PurchaseReceipts.SingleAsync()).PurchaseOrderId);
        Assert.True((await direct.CreateAsync(DirectCommand(s, "issue", 2), user)).Succeeded);
        Assert.True((await direct.CreateAsync(DirectCommand(s, "customer-return", 1, 150), user)).Succeeded);
        Assert.True((await direct.CreateAsync(DirectCommand(s, "supplier-return", 1), user)).Succeeded);
        Assert.Equal(3, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.Equal(2, await db.OpenItems.CountAsync());
        Assert.Equal(250, await db.OpenItems.SumAsync(x => x.OriginalAmount));
        Assert.All(await db.TradeReturns.ToListAsync(), x => { Assert.Null(x.SourceInvoiceId); Assert.Equal("Posted", x.Status); });
        Assert.Empty(await db.PurchaseOrders.ToListAsync()); Assert.Empty(await db.SalesOrders.ToListAsync());
        Assert.Empty(await db.SupplierInvoices.ToListAsync());
        var before = await db.StockLedgerEntries.CountAsync();
        Assert.False((await direct.CreateAsync(DirectCommand(s, "issue", 100), user)).Succeeded);
        Assert.Equal(before, await db.StockLedgerEntries.CountAsync());
    }

    [Fact]
    public async Task Standalone_receipt_draft_persists_edits_before_posting_once()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        await db.SaveChangesAsync();
        var service = Direct(db);
        var user = Principal(seed.User);
        var command = DirectCommand(seed, "receipt", 3);
        var saved = await service.CreateAsync(command with { SaveReceiptDraft = true }, user);
        Assert.True(saved.Succeeded, string.Join("; ", saved.Errors ?? []));
        var receipt = await db.PurchaseReceipts.SingleAsync();
        Assert.Equal("Draft", receipt.Status);
        Assert.Empty(await db.StockLedgerEntries.ToListAsync());
        var edit = command with { SaveReceiptDraft = true, ReceiptDraftVersion = receipt.Version, Note = "QA edit" };
        Assert.True((await service.CreateAsync(edit, user)).Succeeded);
        Assert.False((await service.CreateAsync(edit, user)).Succeeded);
        Assert.Equal("QA edit", receipt.Note);

        var posting = edit with { SaveReceiptDraft = false, ReceiptDraftVersion = receipt.Version };
        var result = await service.CreateAsync(posting, user);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(saved.Number, result.Number);
        Assert.True((await service.CreateAsync(posting, user)).Succeeded);
        Assert.Equal("Posted", receipt.Status);
        Assert.Equal(3m, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.Single(await db.StockLedgerEntries.ToListAsync());
    }

    [Theory]
    [InlineData("AB", false)]
    [InlineData("ABC", true)]
    [InlineData("SN!@#-漢字", true)]
    [InlineData("12345678901234567890123456789012345678901234567890", true)]
    [InlineData("123456789012345678901234567890123456789012345678901", false)]
    public async Task Standalone_receipt_validates_serial_length_and_preserves_unit_history(string serial, bool valid)
    {
        await using var db = CreateDatabase(); var s = await SeedAsync(db);
        s.User.IsBuiltinAdmin = true; s.Supplier.PartnerType = "Both"; s.Product.IsSellable = true; s.Product.TrackingType = "Serial"; await db.SaveChangesAsync();
        var direct = Direct(db); var user = Principal(s.User);
        var result = await direct.CreateAsync(DirectCommand(s, "receipt", serial: serial), user);
        Assert.Equal(valid, result.Succeeded);
        if (!valid) { Assert.Empty(await db.PurchaseReceipts.ToListAsync()); return; }
        Assert.Equal(serial, (await db.StockLotSerials.SingleAsync()).Number);
        Assert.True((await direct.CreateAsync(DirectCommand(s, "issue", serial: serial), user)).Succeeded);
        Assert.Equal("Sold", (await db.StockLotSerials.SingleAsync()).Status);
        Assert.True((await direct.CreateAsync(DirectCommand(s, "customer-return", serial: serial), user)).Succeeded);
        Assert.Equal(1, (await db.StockBalances.SingleAsync()).OnHandQuantity);
        Assert.True((await db.StockUnitSales.SingleAsync()).IsReturned);
        Assert.False((await direct.CreateAsync(DirectCommand(s, "receipt", serial: serial), user)).Succeeded);
    }

    [Fact]
    public async Task Standalone_supplier_invoices_are_separate_and_refund_can_select_multiple_invoices_once()
    {
        await using var db = CreateDatabase(); var s = await SeedAsync(db); s.User.IsBuiltinAdmin = true; await db.SaveChangesAsync();
        var direct = Direct(db); var user = Principal(s.User);
        for (var i = 0; i < 2; i++) {
            var result = await direct.CreateAsync(DirectCommand(s, "invoice", 2, 100), user);
            Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
            var invoice = await db.SupplierInvoices.SingleAsync(x => x.Id == result.Id);
            Assert.Null(invoice.PurchaseOrderId);
            Assert.True((await Service(db).ApproveSupplierInvoiceAsync(invoice.Id, invoice.Version, user)).Succeeded);
        }
        Assert.Equal(2, await db.OpenItems.CountAsync()); Assert.Empty(await db.PurchaseReceipts.ToListAsync());
        var lines = await db.SupplierInvoiceLines.ToListAsync();
        var claim = DirectCommand(s, "refund") with { Lines = lines.Select(x => new StandaloneTransactionLine(x.ProductId, 2, 80, InvoiceLineId: x.Id)).ToArray() };
        var created = await direct.CreateAsync(claim, user); Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        Assert.Equal(80, (await db.SupplierRefunds.SingleAsync()).TotalAmount); Assert.Equal(2, await db.SupplierRefundLines.CountAsync());
        Assert.True((await direct.CreateAsync(claim, user)).Succeeded);
        Assert.False((await direct.CreateAsync(claim with { RequestId = Guid.NewGuid() }, user)).Succeeded);
        Assert.Empty(await db.PurchaseOrders.ToListAsync());
        await StockSwapTestAccounting.ConfigureAsync(db, s.User.Id);
        var type = new SOPMODEL.Entities.MasterData.FinanceAccountType { Code = "DIRECT-REF-REV", Name = "Refund income", SystemType = "Revenue", NormalBalance = "Credit", CreatedBy = s.User.Id, UpdatedBy = s.User.Id };
        var subtype = new SOPMODEL.Entities.MasterData.FinanceAccountSubtype { Code = "DIRECT-REF-S", Name = "Refund income", AccountTypeId = type.Id, SystemBehaviorKey = "SUPPLIER_REFUND", CreatedBy = s.User.Id, UpdatedBy = s.User.Id };
        db.AddRange(type, subtype, new SOPMODEL.Entities.MasterData.FinanceAccount { Code = "DIRECT-REF", AccountNumber = "DIRECT-REF", Name = "Refund income", SystemAccountKey = "SUPPLIER_REFUND", AccountTypeId = type.Id, AccountSubtypeId = subtype.Id, NormalBalance = "Credit", IsPostable = true, Status = "Active", CreatedBy = s.User.Id, UpdatedBy = s.User.Id });
        await db.SaveChangesAsync();
        var refundService = DomainIntegrationEventAssertions.Atomic<SOPAPPLICATION.Purchasing.ISupplierRefundService>(db,
            new SOPDB.Purchasing.SupplierRefundService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db)));
        var payable = await db.OpenItems.FirstAsync();
        var offset = new SOPAPPLICATION.Purchasing.ApplySupplierRefundCommand(Guid.NewGuid(), created.Id!.Value, payable.Id, claim.Date, 80);
        var applied = await refundService.ApplyAsync(offset, user); Assert.True(applied.Succeeded, string.Join(";", applied.Errors ?? []));
        Assert.True((await refundService.ApplyAsync(offset, user)).Succeeded);
        Assert.Equal(120, payable.OutstandingAmount); Assert.Single(await db.SupplierRefundOffsets.ToListAsync());
        Assert.False((await refundService.ApplyAsync(offset with { RequestId = Guid.NewGuid(), Amount = 1 }, user)).Succeeded);
    }

    [Fact]
    public async Task Standalone_postings_preserve_inventory_cost_and_balance_the_journal()
    {
        await using var db = CreateDatabase(); var s = await SeedAsync(db);
        s.User.IsBuiltinAdmin = true; s.Supplier.PartnerType = "Both"; s.Product.IsSellable = true;
        await db.SaveChangesAsync(); await StockSwapTestAccounting.ConfigureAsync(db, s.User.Id);
        var direct = DomainIntegrationEventAssertions.Atomic<IStandaloneTransactionService>(db, Direct(db));
        var user = Principal(s.User);
        foreach (var c in new[] { DirectCommand(s, "receipt", 5), DirectCommand(s, "issue", 2),
            DirectCommand(s, "customer-return", 1, 150), DirectCommand(s, "supplier-return", 1) }) {
            var result = await direct.CreateAsync(c, user); Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
        }
        Assert.Equal(240, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity * x.UnitCost));
        Assert.Equal(6, await db.JournalEntries.CountAsync());
        var ledger = await db.JournalEntryLines.ToListAsync();
        Assert.Equal(ledger.Sum(x => x.DebitAmount), ledger.Sum(x => x.CreditAmount));
    }

    [Fact]
    public async Task Standalone_partial_lot_return_keeps_the_remaining_lot_available()
    {
        await using var db = CreateDatabase(); var s = await SeedAsync(db);
        s.User.IsBuiltinAdmin = true; s.Product.TrackingType = "Lot"; await db.SaveChangesAsync();
        var direct = Direct(db); var user = Principal(s.User);
        var receipt = DirectCommand(s, "receipt", 5);
        receipt = receipt with { Lines = receipt.Lines.Select(x => x with { LotNumber = "LOT-001" }).ToArray() };
        Assert.True((await direct.CreateAsync(receipt, user)).Succeeded);
        var returned = DirectCommand(s, "supplier-return", 2);
        returned = returned with { Lines = returned.Lines.Select(x => x with { LotNumber = "LOT-001" }).ToArray() };
        Assert.True((await direct.CreateAsync(returned, user)).Succeeded);
        var lot = await db.StockLotSerials.SingleAsync(); Assert.Equal(3, lot.Quantity); Assert.Equal("Available", lot.Status);
    }
}
