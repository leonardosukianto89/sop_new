using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

internal sealed record VerifiedMonetaryItem(OpenItem Item, Guid BaseCurrencyId, Guid SourceJournalId,
    Guid ControlAccountId, string Side, int ControlSign, decimal OriginalBase,
    MonetaryItemBalance Balance, string SettlementHistoryHash, string CarryingHistoryHash, DateOnly LatestHistoryDate);

/// <summary>
/// Invariant reader for a source already authorized by its caller. The complete
/// immutable history is required even when a reporting cutoff is earlier.
/// </summary>
internal sealed class MonetaryOpenItemReader(ApplicationDbContext db)
{
    internal static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JournalScheduleSnapshot.Serialize(value))));
    internal static string OpeningKey(Guid id) => "foreign-opening:" + id.ToString("N");
    internal static string ValuationKey(Guid id) => "fx-valuation:" + id.ToString("N");

    public async Task<VerifiedMonetaryItem> ReadAsync(OpenItem item, DateOnly asOf, CancellationToken token, decimal? settledControl = null)
    {
        var side = item.ItemType switch
        {
            OpenItemTypes.Receivable or OpenItemTypes.CreditNote => "AR",
            OpenItemTypes.Payable or OpenItemTypes.DebitNote => "AP",
            _ => throw new OperationalPostingException("FX valuation supports monetary AR/AP invoices and credit/debit notes; advances require their own classification.")
        };
        var sign = (side == "AR" ? 1 : -1) * (item.ItemType is OpenItemTypes.CreditNote or OpenItemTypes.DebitNote ? -1 : 1);
        var baseCurrency = await (from b in db.Branches.IgnoreQueryFilters() join c in db.Companies.IgnoreQueryFilters() on b.CompanyId equals c.Id
            where b.Id == item.BranchId select c.BaseCurrencyId).SingleOrDefaultAsync(token);
        if (baseCurrency == Guid.Empty || item.Status == OpenItemStatuses.Cancelled || item.NonCashSettledAmount < 0 || item.NonCashSettledAmount > item.SettledAmount)
            throw new OperationalPostingException("The monetary item requires a configured base currency and consistent source/settlement status.");

        var control = await db.OperationalAccountMappings.AsNoTracking().Where(x => x.Role == side).Select(x => x.FinanceAccountId).SingleOrDefaultAsync(token);
        var sourceId = item.SourceId ?? item.Id;
        var legacyOpening = item.SourceId.HasValue ? ControlBalanceReconciliation.OpeningInvoiceKey(sourceId) : ControlBalanceReconciliation.OpeningItemKey(sourceId);
        var operationalKey = item.SourceType switch
        {
            "SalesInvoice" => "sales-invoice:" + sourceId.ToString("N"),
            "SupplierInvoice" => "supplier-invoice:" + sourceId.ToString("N"),
            "TradeReturn" => "return:" + sourceId.ToString("N"),
            _ => ""
        };
        var typedKey = item.SourceType == "ForeignCurrencyOpening" ? OpeningKey(sourceId) : "";
        var sources = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().Where(j => j.BranchId == item.BranchId && j.SourceId == sourceId &&
            (j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed) &&
            (j.SourceType == JournalEntrySources.Opening && (j.IdempotencyKey == legacyOpening || typedKey != "" && j.IdempotencyKey == typedKey) ||
             j.SourceType == JournalEntrySources.Operational && operationalKey != "" && j.IdempotencyKey == operationalKey)).ToArrayAsync(token);
        if (sources.Length != 1 || sources[0].PostingDate != item.DocumentDate)
            throw new OperationalPostingException("The monetary item needs one verified original control journal on its document date. Reconcile its source before valuation.");
        var source = sources[0];
        ForeignCurrencyOpening? opening = null;
        if (typedKey != "")
        {
            opening = await db.ForeignCurrencyOpenings.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == sourceId && x.JournalEntryId == source.Id, token);
            if (opening is null || opening.OpenItemId != item.Id || opening.BranchId != item.BranchId || opening.BusinessPartnerId != item.BusinessPartnerId ||
                opening.CurrencyId != item.CurrencyId || opening.BaseCurrencyId != baseCurrency || opening.ForeignAmount != item.OriginalAmount || opening.Side != side)
                throw new OperationalPostingException("The foreign opening and its monetary source do not reconcile.");
            control = opening.ControlAccountId;
        }
        if (control == Guid.Empty) throw new OperationalPostingException("Configure the monetary control account before valuation.");
        var originalLines = await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.JournalEntryId == source.Id && x.FinanceAccountId == control)
            .OrderBy(x => x.LineNumber).ToArrayAsync(token);
        var originalBase = originalLines.Sum(x => x.BaseDebitAmount - x.BaseCreditAmount) * sign;
        if (originalBase <= 0 || originalLines.Any(x => x.BusinessPartnerId.HasValue && x.BusinessPartnerId != item.BusinessPartnerId) ||
            item.CurrencyId == baseCurrency && originalBase != item.OriginalAmount || opening is not null &&
            (originalBase != opening.OriginalBaseAmount || originalBase != MonetaryItemCarryingValue.Money(opening.ForeignAmount * opening.RateSnapshot)))
            throw new OperationalPostingException("The original monetary control amount does not reconcile to its source evidence.");

        var history = await db.OpenItemSettlementEvents.IgnoreQueryFilters().AsNoTracking().Where(x => x.OpenItemId == item.Id)
            .OrderBy(x => x.EffectiveDate).ThenBy(x => x.Id).Take(10001).ToArrayAsync(token);
        var valuations = await (from l in db.FxValuationLines.IgnoreQueryFilters().AsNoTracking()
            join r in db.FxValuationRuns.IgnoreQueryFilters().AsNoTracking() on l.FxValuationRunId equals r.Id
            join j in db.JournalEntries.IgnoreQueryFilters().AsNoTracking() on r.JournalEntryId equals j.Id
            where l.OpenItemId == item.Id && (j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed)
            orderby r.ValuationDate, r.CreatedAt, r.Id
            select new { Line = l, Run = r, Journal = j }).Take(10001).ToArrayAsync(token);
        if (history.Length > 10000 || valuations.Length > 10000) throw new OperationalPostingException("Monetary history exceeds the supported review limit; narrow and reconcile the source history.");
        var adjustments = new List<MonetaryValuationFact>();
        foreach (var row in valuations)
        {
            if (row.Run.BranchId != item.BranchId || row.Run.CurrencyId != item.CurrencyId || row.Run.BaseCurrencyId != baseCurrency ||
                row.Line.ControlAccountId != control || row.Line.ControlSign != sign || row.Journal.SourceType != JournalEntrySources.Operational ||
                row.Journal.SourceId != row.Run.Id || row.Journal.IdempotencyKey != ValuationKey(row.Run.Id) || row.Journal.PostingDate != row.Run.ValuationDate)
                throw new OperationalPostingException("The monetary valuation history has inconsistent source evidence.");
            if (row.Line.BaseDelta != 0) adjustments.Add(new(row.Run.ValuationDate, row.Line.BaseDelta));
            if (row.Run.ReversalJournalEntryId.HasValue)
            {
                var reverse = await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == row.Run.ReversalJournalEntryId, token);
                if (reverse is null || reverse.Status != JournalEntryStatuses.Posted || reverse.ReversalOfJournalEntryId != row.Journal.Id ||
                    row.Journal.ReversalJournalEntryId != reverse.Id || reverse.PostingDate != row.Run.ReversalDate)
                    throw new OperationalPostingException("The monetary valuation reversal does not reconcile to its original journal.");
                if (row.Line.BaseDelta != 0) adjustments.Add(new(reverse.PostingDate, -row.Line.BaseDelta));
            }
        }
        MonetaryItemBalance balance;
        try
        {
            balance = MonetaryItemCarryingValue.Calculate(item.OriginalAmount, originalBase, item.DocumentDate, settledControl ?? item.SettledAmount,
                history.Select(x => new MonetarySettlementFact(x.EffectiveDate, x.Amount, x.BaseAmount)).ToArray(), adjustments, asOf, item.CurrencyId == baseCurrency);
        }
        catch(InvalidOperationException error) { throw new OperationalPostingException(error.Message); }
        var settlementHash = Hash(history.Select(x => new { x.Id, x.SourceType, x.SourceId, x.EffectiveDate, x.Amount, x.BaseAmount }).ToArray());
        var carryingHash = Hash(new { SourceJournal = source.Id, Control = control, Original = originalBase, Settlement = settlementHash,
            Valuations = valuations.Select(x => new { LineId = x.Line.Id, RunId = x.Run.Id, x.Run.ValuationDate, x.Line.BaseDelta, x.Run.ReversalJournalEntryId, x.Run.ReversalDate }).ToArray() });
        var latest = history.Select(x => x.EffectiveDate).Concat(adjustments.Select(x => x.Date)).Append(item.DocumentDate).Max();
        return new(item, baseCurrency, source.Id, control, side, sign, originalBase, balance, settlementHash, carryingHash, latest);
    }

    internal static async Task<OpenItem?> LockAsync(ApplicationDbContext db, Guid id, CancellationToken token)
    {
        IQueryable<OpenItem> query = db.OpenItems;
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is not null)
            query = db.Database.IsNpgsql() ? db.OpenItems.FromSqlInterpolated($"SELECT * FROM \"OpenItems\" WHERE \"Id\" = {id} FOR UPDATE") :
                db.OpenItems.FromSqlInterpolated($"SELECT * FROM `OpenItems` WHERE `Id` = {id} FOR UPDATE");
        return await query.SingleOrDefaultAsync(x => x.Id == id, token);
    }
}
