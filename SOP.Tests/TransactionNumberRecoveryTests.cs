using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Finance;
namespace SOP.Tests;
public sealed class TransactionNumberRecoveryTests
{
    [Fact]
    public async Task Lead_number_resets_on_business_date_and_preview_does_not_advance_counter()
    {
        await using var db = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var today = await BusinessDateClock.CompanyTodayAsync(db);
        var previousDate = today.AddDays(-1);
        var sequence = new TransactionSequence
        {
            DocumentType = "LEAD", Prefix = "LD", NumericLength = 5,
            LastBusinessDate = previousDate, NextNumber = 99
        };
        db.TransactionSequences.Add(sequence);
        await db.SaveChangesAsync();
        var service = new TransactionNumberService(db);
        var prefix = "LD" + today.ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(prefix + "00001", await service.PeekAsync("LEAD", "LD", 5));
        Assert.Equal(99, sequence.NextNumber);
        Assert.Equal(previousDate, sequence.LastBusinessDate);
        Assert.Equal(prefix + "00001", await service.NextAsync("LEAD", "LD", 5));
        Assert.Equal(today, sequence.LastBusinessDate);
        Assert.Equal(prefix + "00002", await service.NextAsync("LEAD", "LD", 5));
        Assert.Equal(3, sequence.NextNumber);
    }

    [Theory]
    [InlineData("SALES_INVOICE_OPEN_ITEM", "OIAR")]
    [InlineData("SUPPLIER_INVOICE_OPEN_ITEM", "OIAP")]
    [InlineData("RETURN_CREDIT", "RC")]
    public async Task Outstanding_numbers_skip_imported_items_without_renumbering_or_changing_settlement(string type, string prefix)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var sequence = new TransactionSequence { DocumentType = type, Prefix = prefix, NumericLength = 5 };db.Add(sequence);
        foreach (var index in new[] { 1, 2, 4 }) db.OpenItems.Add(new() { Number = prefix + index.ToString("D5"), SourceNumber = "ORIGINAL-" + index, SourceType = "Opening", SourceId = Guid.NewGuid(), ItemType = "Receivable", OriginalAmount = 100, SettledAmount = 25, DocumentDate = new(2026, 11, 1), DueDate = new(2026, 12, 1) });
        await db.SaveChangesAsync();var before = await db.OpenItems.OrderBy(x => x.Number).Select(x => new { x.Id, x.Number, x.SettledAmount }).ToArrayAsync();
        var service = new TransactionNumberService(db);Assert.Equal(prefix + "00003", await service.PeekAsync(type, prefix, 5));Assert.Equal(1, sequence.NextNumber);
        Assert.Equal(prefix + "00003", await service.NextAsync(type, prefix, 5));Assert.Equal(prefix + "00005", await service.NextAsync(type, prefix, 5));
        Assert.Equal(before, await db.OpenItems.OrderBy(x => x.Number).Select(x => new { x.Id, x.Number, x.SettledAmount }).ToArrayAsync());
    }
    [Theory]
    [InlineData("PURCHASE_ORDER", "PO")]
    [InlineData("PURCHASE_RECEIPT", "GR")]
    [InlineData("SUPPLIER_INVOICE", "API")]
    public async Task Purchasing_numbers_recover_from_existing_imported_documents(string type, string prefix)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var sequence = new TransactionSequence { DocumentType = type, Prefix = prefix, NumericLength = 5 };
        db.TransactionSequences.Add(sequence);
        foreach (var index in new[] { 1, 2, 4 })
        {
            var number = prefix + index.ToString("D5");
            if (type == "PURCHASE_ORDER") db.PurchaseOrders.Add(new() { Number = number });
            else if (type == "PURCHASE_RECEIPT") db.PurchaseReceipts.Add(new() { Number = number });
            else db.SupplierInvoices.Add(new() { Number = number, SupplierInvoiceNumber = "REFERENCE-" + number,
                InvoiceDate = new DateOnly(2026, 11, 3), DueDate = new DateOnly(2026, 12, 3), SubtotalAmount = 1, TotalAmount = 1 });
        }
        await db.SaveChangesAsync();var service = new TransactionNumberService(db);
        Assert.Equal(prefix + "00003", await service.PeekAsync(type, prefix, 5));Assert.Equal(1, sequence.NextNumber);
        Assert.Equal(prefix + "00003", await service.NextAsync(type, prefix, 5));
        Assert.Equal(prefix + "00005", await service.NextAsync(type, prefix, 5));Assert.Equal(6, sequence.NextNumber);
    }
    [Fact]
    public async Task Skip_imported_numbers_and_leave_preview_counter_unchanged()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var seq = new TransactionSequence { DocumentType = "PURCHASE_REQUEST", Prefix = "PRQ", NumericLength = 5 };
        db.TransactionSequences.Add(seq);
        db.PurchaseRequests.AddRange(new PurchaseRequest { Number = "PRQ00001" }, new PurchaseRequest { Number = "PRQ00002" }, new PurchaseRequest { Number = "PRQ00004" });
        await db.SaveChangesAsync();
        var service = new TransactionNumberService(db);
        Assert.Equal("PRQ00003", await service.PeekAsync("PURCHASE_REQUEST", "PRQ", 5));
        Assert.Equal(1, seq.NextNumber);
        Assert.Equal("PRQ00003", await service.NextAsync("PURCHASE_REQUEST", "PRQ", 5));
        Assert.Equal("PRQ00005", await service.NextAsync("PURCHASE_REQUEST", "PRQ", 5));
        Assert.Equal(6, seq.NextNumber);
        Assert.Equal(3, await db.PurchaseRequests.CountAsync());
    }
}
