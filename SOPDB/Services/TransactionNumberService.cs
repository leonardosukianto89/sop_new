using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOPDB.Services;

public sealed class TransactionNumberService(ApplicationDbContext db)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();

    public async Task<string> PeekAsync(
        string documentType,
        string fallbackPrefix,
        int fallbackNumericLength)
    {
        var sequence = await GetSequenceAsync(
            documentType, fallbackPrefix, fallbackNumericLength);
        var next = sequence.NextNumber;
        var date = await NumberDateAsync(documentType);
        if (date.HasValue && sequence.LastBusinessDate != date)
            sequence.NextNumber = 1;
        try { return await AvailableNumberAsync(sequence, date); }
        finally { sequence.NextNumber = next; }
    }

    public async Task<string> NextAsync(
        string documentType,
        string fallbackPrefix,
        int fallbackNumericLength)
    {
        var gate = Locks.GetOrAdd(documentType, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            var sequence = await GetSequenceAsync(
                documentType, fallbackPrefix, fallbackNumericLength);
            var date = await NumberDateAsync(documentType);
            if (date.HasValue && sequence.LastBusinessDate != date)
                sequence.NextNumber = 1;
            var result = await AvailableNumberAsync(sequence, date);
            sequence.NextNumber++;
            sequence.LastBusinessDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            sequence.UpdatedAt = DateTime.UtcNow;
            sequence.Version++;
            await db.SaveChangesAsync();
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    // Demo imports can contain documents beyond the stored counter. Never reuse
    // their numbers, including archived documents whose unique keys are retained.
    private async Task<DateOnly?> NumberDateAsync(string documentType) =>
        documentType == "LEAD" ? await BusinessDateClock.CompanyTodayAsync(db) : null;

    private async Task<string> AvailableNumberAsync(TransactionSequence sequence, DateOnly? date)
    {
        var candidate = Format(sequence, date);
        while (await IsUsedAsync(sequence.DocumentType, candidate))
        {
            sequence.NextNumber++;
            candidate = Format(sequence, date);
        }
        return candidate;
    }

    private Task<bool> IsUsedAsync(string documentType, string number) => documentType switch
    {
        "GENERAL_JOURNAL" => db.JournalEntries.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "JOURNAL_SCHEDULE" => db.JournalSchedules.IgnoreQueryFilters().AnyAsync(x => x.Code == number),
        "BUDGET" => db.BudgetVersions.IgnoreQueryFilters().AnyAsync(x => x.Code == number),
        "BUDGET_COMMITMENT" => db.BudgetCommitments.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "FX_VALUATION" => db.FxValuationRuns.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "FOREIGN_CURRENCY_OPENING" => db.ForeignCurrencyOpenings.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "PURCHASE_REQUEST" => db.PurchaseRequests.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "PURCHASE_ORDER" => db.PurchaseOrders.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "PURCHASE_RECEIPT" => db.PurchaseReceipts.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SALES_GOODS_ISSUE" => db.SalesGoodsIssues.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "CUSTOMER_RETURN" or "SUPPLIER_RETURN" => db.TradeReturns.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SUPPLIER_REFUND" => db.SupplierRefunds.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SUPPLIER_INVOICE" => db.SupplierInvoices.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SALES_INVOICE" => db.SalesInvoices.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SALES_ORDER" => db.SalesOrders.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "LEAD" => db.Leads.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "QUOTATION" => db.Quotations.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SALES_INVOICE_OPEN_ITEM" or "SUPPLIER_INVOICE_OPEN_ITEM" or "RETURN_CREDIT" => db.OpenItems.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "PURCHASE_RFQ" => db.PurchaseRfqs.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SUPPLIER_BID" => db.SupplierBids.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "SUPPLIER_QUALIFICATION" => db.SupplierQualificationReviews.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "PAYMENT" => db.Payments.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "INVENTORY_RESERVATION" => db.InventoryReservations.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "INVENTORY_TRANSFER" => db.InventoryTransfers.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "INVENTORY_ADJUSTMENT" => db.InventoryAdjustments.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "STOCK_COUNT" => db.InventoryStockCounts.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        "TASK" => db.WorkTasks.IgnoreQueryFilters().AnyAsync(x => x.Number == number),
        _ => Task.FromResult(false)
    };

    private async Task<TransactionSequence> GetSequenceAsync(
        string documentType,
        string fallbackPrefix,
        int fallbackNumericLength)
    {
        var sequence = await db.TransactionSequences.SingleOrDefaultAsync(
            x => x.DocumentType == documentType);
        if (sequence is not null) return sequence;

        sequence = new TransactionSequence
        {
            DocumentType = documentType,
            Prefix = fallbackPrefix,
            NumericLength = fallbackNumericLength
        };
        db.TransactionSequences.Add(sequence);
        await db.SaveChangesAsync();
        return sequence;
    }

    private static string Format(TransactionSequence sequence, DateOnly? date)
    {
        var limit = (long)Math.Pow(10, sequence.NumericLength) - 1;
        if (sequence.NextNumber > limit)
        {
            throw new InvalidOperationException(
                $"Sequence {sequence.DocumentType} telah mencapai batas {sequence.NumericLength} digit.");
        }
        var datePart = date?.ToString("yyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        return $"{sequence.Prefix}{datePart}{sequence.NextNumber.ToString($"D{sequence.NumericLength}")}";
    }
}
