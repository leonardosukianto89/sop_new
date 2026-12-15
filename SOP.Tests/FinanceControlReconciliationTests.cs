using SOPDB.Finance;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed class FinanceControlReconciliationTests
{
    [Fact]
    public void As_of_controls_use_signed_credit_notes_count_noncash_once_and_keep_reversed_originals_in_their_original_period()
    {
        var branch = Guid.NewGuid(); var currency = Guid.NewGuid(); var account = Guid.NewGuid();
        var invoice = new OpenItem { BranchId = branch, CurrencyId = currency, OriginalAmount = 100, SettledAmount = 60,
            NonCashSettledAmount = 20, DocumentDate = new(2026, 7, 1), SourceType = "SalesInvoice", SourceId = Guid.NewGuid() };
        var credit = new OpenItem { BranchId = branch, CurrencyId = currency, OriginalAmount = 20, SettledAmount = 20,
            NonCashSettledAmount = 20, DocumentDate = new(2026, 7, 15), ItemType = OpenItemTypes.CreditNote, SourceType = "TradeReturn", SourceId = Guid.NewGuid() };
        var payment = Guid.NewGuid(); var otherPayment = Guid.NewGuid();
        OpenItemSettlementEvent Event(OpenItem item, Guid source, DateOnly date, decimal amount) => new() { OpenItemId = item.Id, SourceId = source, Amount = amount, EffectiveDate = date };
        var events = new[] { Event(invoice, payment, new(2026, 7, 20), 30), Event(invoice, payment, new(2026, 8, 1), -30),
            Event(invoice, credit.SourceId!.Value, new(2026, 7, 16), 20), Event(credit, invoice.SourceId!.Value, new(2026, 7, 16), 20), Event(invoice, otherPayment, new(2026, 8, 5), 40) };
        JournalEntry Journal(Guid? source, string key, DateOnly date, string status = "Posted") => new() { BranchId = branch, SourceId = source, IdempotencyKey = key,
            PostingDate = date, Status = status, SourceType = JournalEntrySources.Operational };
        var sale = Journal(invoice.SourceId, "sales-invoice:" + invoice.SourceId.Value.ToString("N"), invoice.DocumentDate);
        var returned = Journal(credit.SourceId, "return:" + credit.SourceId.Value.ToString("N"), credit.DocumentDate);
        var paid = Journal(payment, "payment:" + payment.ToString("N"), new(2026, 7, 20), "Reversed");
        var reversal = Journal(paid.Id, "reversal", new(2026, 8, 1));
        var later = Journal(otherPayment, "payment:" + otherPayment.ToString("N"), new(2026, 8, 5));
        JournalEntryLine Line(JournalEntry journal, decimal debit, decimal cr) => new() { JournalEntryId = journal.Id, FinanceAccountId = account, BaseDebitAmount = debit, BaseCreditAmount = cr };
        var journals = new[] { sale, returned, paid, reversal, later };
        var lines = new[] { Line(sale, 100, 0), Line(returned, 0, 20), Line(paid, 0, 30), Line(reversal, 30, 0), Line(later, 0, 40) };
        var july = ControlBalanceReconciliation.Calculate(branch, currency, "AR", account, new(2026, 7, 31), [invoice, credit], events, journals, lines);
        Assert.True(july.Reconciled); Assert.Equal(50, july.SubledgerAmount); Assert.Equal(50, july.LedgerAmount);
        var august = ControlBalanceReconciliation.Calculate(branch, currency, "AR", account, new(2026, 8, 31), [invoice, credit], events, journals, lines);
        Assert.True(august.Reconciled); Assert.Equal(40, august.SubledgerAmount); Assert.Equal(40, august.LedgerAmount);
        var payable = new OpenItem { BranchId = branch, CurrencyId = currency, ItemType = OpenItemTypes.Payable, OriginalAmount = 80,
            DocumentDate = new(2026, 7, 1), SourceType = "SupplierInvoice" };
        var opening = new JournalEntry { BranchId = branch, SourceType = JournalEntrySources.Opening, SourceId = payable.Id,
            IdempotencyKey = ControlBalanceReconciliation.OpeningItemKey(payable.Id), PostingDate = payable.DocumentDate, Status = "Posted" };
        var ap = ControlBalanceReconciliation.Calculate(branch, currency, "AP", account, new(2026, 7, 31), [payable], [], [opening], [Line(opening, 0, 80)]);
        Assert.True(ap.Reconciled); Assert.Equal(80, ap.LedgerAmount);
    }

    [Fact]
    public void Opposite_source_amount_errors_cannot_hide_behind_a_zero_aggregate_difference()
    {
        var branch = Guid.NewGuid(); var currency = Guid.NewGuid(); var account = Guid.NewGuid();
        var first = new OpenItem { BranchId = branch, CurrencyId = currency, DocumentDate = new(2026, 7, 1), OriginalAmount = 100 };
        var second = new OpenItem { BranchId = branch, CurrencyId = currency, DocumentDate = first.DocumentDate, OriginalAmount = 100 };
        JournalEntry Opening(OpenItem item) => new() { BranchId = branch, PostingDate = item.DocumentDate, SourceType = JournalEntrySources.Opening,
            SourceId = item.Id, Status = "Posted", IdempotencyKey = ControlBalanceReconciliation.OpeningItemKey(item.Id) };
        var one = Opening(first); var two = Opening(second);
        var result = ControlBalanceReconciliation.Calculate(branch, currency, "AR", account, new(2026, 7, 31), [first, second], [], [one, two],
            [new() { JournalEntryId = one.Id, FinanceAccountId = account, BaseDebitAmount = 110 }, new() { JournalEntryId = two.Id, FinanceAccountId = account, BaseDebitAmount = 90 }]);
        Assert.Equal(0, result.Difference); Assert.Equal(2, result.SourceAmountMismatches); Assert.False(result.Reconciled);
    }

    [Fact]
    public void Missing_history_foreign_carrying_values_and_unlinked_balancing_plugs_cannot_be_reported_as_reconciled()
    {
        var item = new OpenItem { BranchId = Guid.NewGuid(), CurrencyId = Guid.NewGuid(), DocumentDate = new(2026, 7, 1), OriginalAmount = 100, SettledAmount = 20 };
        var account = Guid.NewGuid();
        var plug = new JournalEntry { BranchId = item.BranchId, PostingDate = item.DocumentDate, SourceType = JournalEntrySources.Manual, Status = "Posted" };
        var line = new JournalEntryLine { JournalEntryId = plug.Id, FinanceAccountId = account, BaseDebitAmount = 80 };
        var incomplete = ControlBalanceReconciliation.Calculate(item.BranchId, item.CurrencyId, "AR", account, new(2026, 7, 31), [item], [], [plug], [line]);
        Assert.False(incomplete.Reconciled); Assert.Null(incomplete.Difference); Assert.Null(incomplete.SubledgerAmount);
        Assert.Equal(1, incomplete.IncompleteHistories); Assert.Equal(1, incomplete.MissingSourceJournals);
        item.SettledAmount = 0;
        var foreign = ControlBalanceReconciliation.Calculate(item.BranchId, Guid.NewGuid(), "AR", account, new(2026, 7, 31), [item], [], [plug], [line]);
        Assert.Null(foreign.Difference); Assert.Equal(1, foreign.ForeignCurrencyItems); Assert.False(foreign.Reconciled);
        line.BaseDebitAmount = 100;
        var balancedPlug = ControlBalanceReconciliation.Calculate(item.BranchId, item.CurrencyId, "AR", account, new(2026, 7, 31), [item], [], [plug], [line]);
        Assert.Equal(0, balancedPlug.Difference); Assert.False(balancedPlug.Reconciled); Assert.Equal(1, balancedPlug.MissingSourceJournals);
    }
}
