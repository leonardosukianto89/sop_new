using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Invoice_posting_uses_snapshot_tax_account_and_posts_only_once()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        db.OperationalAccountMappings.AddRange(
            new OperationalAccountMapping { Role = "AR", FinanceAccountId = seed.CashAccount.Id },
            new OperationalAccountMapping { Role = "REVENUE", FinanceAccountId = seed.RevenueAccount.Id },
            new OperationalAccountMapping { Role = "OUTPUT_TAX", FinanceAccountId = seed.RevenueAccount.Id });
        await db.SaveChangesAsync();
        var rule = new TaxRuleSnapshot(Guid.NewGuid(), Guid.NewGuid(), "SNAPSHOT-PPN", "PPN", "Document", 12, 0, 11, 12, false, false,
            null, seed.ExpenseAccount.Id, null, null);
        var snapshot = TaxMath.Calculate(new(2026, 7, 10), seed.Currency.CurrencyCode, 2, .01m, [new(Guid.NewGuid(), 100m)], [rule], false);
        var invoice = new SalesInvoice { Number = "SI-TAX-POST", BranchId = seed.Branch.Id, CustomerId = seed.Partner.Id, CurrencyId = seed.Currency.Id,
            InvoiceDate = new(2026, 7, 10), DueDate = new(2026, 7, 30), SubtotalAmount = 100, TaxAmount = 11, TotalAmount = 111,
            TaxCalculationSnapshotJson = JsonSerializer.Serialize(snapshot), Status = SalesInvoiceStatuses.Approved, ApprovedAt = DateTime.UtcNow,
            ApprovedBy = seed.User.Id, OpenItemId = Guid.NewGuid(), CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.Add(invoice); await db.SaveChangesAsync();
        var journal = await db.JournalEntries.SingleAsync();
        Assert.Equal(111m, journal.TotalDebit); Assert.Equal(journal.TotalDebit, journal.TotalCredit);
        var tax = await db.JournalEntryLines.SingleAsync(x => x.JournalEntryId == journal.Id && x.FinanceAccountId == seed.ExpenseAccount.Id);
        Assert.Equal(11m, tax.BaseCreditAmount);
        Assert.Equal(100m, (await db.JournalEntryLines.SingleAsync(x => x.JournalEntryId == journal.Id && x.FinanceAccountId == seed.RevenueAccount.Id)).BaseCreditAmount);
        await db.SaveChangesAsync();
        Assert.Single(await db.JournalEntries.ToListAsync());
    }
}
