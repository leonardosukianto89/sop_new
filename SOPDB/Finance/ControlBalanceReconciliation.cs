using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed record ControlBalanceRow(Guid BranchId, string Side, decimal? SubledgerAmount, decimal LedgerAmount,
    decimal? Difference, int IncompleteHistories, int ForeignCurrencyItems, int MissingSourceJournals, int SourceAmountMismatches = 0)
{
    public bool Reconciled => Difference == 0 && IncompleteHistories == 0 && ForeignCurrencyItems == 0 && MissingSourceJournals == 0 && SourceAmountMismatches == 0;
}

public sealed record VerifiedForeignControlBalance(Guid BaseCurrencyId, Guid ControlAccountId,
    decimal OriginalBase, decimal SettledBase, decimal OutstandingBase);

/// <summary>Shared, signed AR/AP arithmetic for the report and explicit opening-import gate.</summary>
public static class ControlBalanceReconciliation
{
    public static string OpeningItemKey(Guid id) => "demo-finance-opening:item:" + id.ToString("N");
    public static string OpeningInvoiceKey(Guid id) => "demo-finance-opening:invoice:" + id.ToString("N");

    public static ControlBalanceRow Calculate(Guid branch, Guid baseCurrency, string side, Guid controlAccount, DateOnly asOf,
        IReadOnlyCollection<OpenItem> items, IReadOnlyCollection<OpenItemSettlementEvent> events,
        IReadOnlyCollection<JournalEntry> journals, IReadOnlyCollection<JournalEntryLine> lines,
        IReadOnlyDictionary<Guid, VerifiedForeignControlBalance>? verifiedForeign = null)
    {
        if (side is not "AR" and not "AP" || branch == Guid.Empty || baseCurrency == Guid.Empty || controlAccount == Guid.Empty || asOf == default)
            throw new ArgumentException("A branch, base currency, AR/AP control account and cutoff date are required.");
        var types = side == "AR" ? new[] { OpenItemTypes.Receivable, OpenItemTypes.CreditNote } : [OpenItemTypes.Payable, OpenItemTypes.DebitNote];
        var source = items.Where(x => x.BranchId == branch && types.Contains(x.ItemType) && x.DocumentDate <= asOf && x.Status != OpenItemStatuses.Cancelled).ToArray();
        var history = events.GroupBy(x => x.OpenItemId).ToDictionary(x => x.Key, x => x.ToArray());
        var posted = journals.Where(x => x.BranchId == branch && x.PostingDate <= asOf &&
            x.Status is JournalEntryStatuses.Posted or JournalEntryStatuses.Reversed).ToDictionary(x => x.Id);
        var controlLines = lines.Where(x => posted.ContainsKey(x.JournalEntryId) && x.FinanceAccountId == controlAccount).ToArray();
        var sourceAmounts = controlLines.Where(x => posted[x.JournalEntryId].SourceId.HasValue &&
                posted[x.JournalEntryId].SourceType is JournalEntrySources.Operational or JournalEntrySources.Opening)
            .GroupBy(x => (posted[x.JournalEntryId].SourceId!.Value, posted[x.JournalEntryId].IdempotencyKey))
            .ToDictionary(x => x.Key, x => x.Sum(line => line.BaseDebitAmount - line.BaseCreditAmount) * (side == "AR" ? 1 : -1));
        var incomplete = 0; var foreign = 0; var missing = 0; var mismatched = 0; decimal subledger = 0;
        foreach (var item in source)
        {
            var itemEvents = history.GetValueOrDefault(item.Id) ?? [];
            if (item.OriginalAmount < 0 || item.SettledAmount < 0 || item.SettledAmount > item.OriginalAmount ||
                item.NonCashSettledAmount < 0 || item.NonCashSettledAmount > item.SettledAmount || itemEvents.Sum(x => x.Amount) != item.SettledAmount)
                incomplete++;
            var sign = item.ItemType is OpenItemTypes.CreditNote or OpenItemTypes.DebitNote ? -1 : 1;
            if (item.CurrencyId != baseCurrency && verifiedForeign?.TryGetValue(item.Id, out var evidence) == true &&
                evidence.BaseCurrencyId == baseCurrency && evidence.ControlAccountId == controlAccount && evidence.OriginalBase > 0)
            {
                subledger += sign * evidence.OutstandingBase;
                continue;
            }
            if (item.CurrencyId != baseCurrency) foreign++;
            // NonCashSettledAmount is a subset of SettledAmount, not another deduction.
            subledger += sign * (item.OriginalAmount - itemEvents.Where(x => x.EffectiveDate <= asOf).Sum(x => x.Amount));
            var sourceId = item.SourceId ?? item.Id;
            var opening = item.SourceId.HasValue ? OpeningInvoiceKey(sourceId) : OpeningItemKey(sourceId);
            var operational = item.SourceType switch
            {
                "SalesInvoice" => "sales-invoice:", "SupplierInvoice" => "supplier-invoice:", "TradeReturn" => "return:", _ => null
            };
            var hasOpening = sourceAmounts.TryGetValue((sourceId, opening), out var openingAmount);
            decimal operationalAmount = 0;
            var hasOperational = operational is not null && sourceAmounts.TryGetValue((sourceId, operational + sourceId.ToString("N")), out operationalAmount);
            if (!hasOpening && !hasOperational) missing++;
            else if (item.CurrencyId == baseCurrency && openingAmount + operationalAmount != sign * item.OriginalAmount) mismatched++;
        }
        var balance = controlLines.Sum(x => x.BaseDebitAmount - x.BaseCreditAmount) * (side == "AR" ? 1 : -1);
        decimal? amount = incomplete == 0 && foreign == 0 ? subledger : null;
        return new(branch, side, amount, balance, amount - balance, incomplete, foreign, missing, mismatched);
    }
}
