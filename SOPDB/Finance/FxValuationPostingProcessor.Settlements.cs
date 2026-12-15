using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

internal sealed partial class FxValuationPostingProcessor
{
    private readonly Dictionary<Guid, (Guid Account, int Sign)> settlementControls = [];
    private async Task ApplySettlementFactsAsync(CancellationToken token)
    {
        var facts = db.ChangeTracker.Entries<OpenItemSettlementEvent>().Where(x => x.State == EntityState.Added).Select(x => x.Entity).ToArray();
        if (facts.Length == 0) return;
        var foreignPayments = new HashSet<Guid>();
        foreach(var group in facts.GroupBy(x => x.OpenItemId).OrderBy(x => x.Key))
        {
            var item = db.OpenItems.Local.SingleOrDefault(x => x.Id == group.Key) ?? await MonetaryOpenItemReader.LockAsync(db, group.Key, token)
                ?? throw new OperationalPostingException("The settlement's monetary source is unavailable.");
            var baseCurrency = await (from b in db.Branches.IgnoreQueryFilters() join c in db.Companies.IgnoreQueryFilters() on b.CompanyId equals c.Id
                where b.Id == item.BranchId select c.BaseCurrencyId).SingleOrDefaultAsync(token);
            if (baseCurrency == Guid.Empty) throw new OperationalPostingException("The settlement branch requires a company base currency.");
            if (item.CurrencyId == baseCurrency)
            {
                foreach(var fact in group)
                {
                    if (fact.BaseAmount.HasValue && fact.BaseAmount != fact.Amount) throw new OperationalPostingException("A base-currency settlement must retain its exact nominal carrying value.");
                    fact.BaseAmount = fact.Amount;
                }
                continue;
            }
            var pending = group.OrderBy(x => x.EffectiveDate).ThenBy(x => x.CreatedAt).ThenBy(x => x.Id).ToArray();
            if (pending.All(x => x.SourceType == "ForeignOpeningReversal" && x.BaseAmount.HasValue)) continue;
            if (pending.Any(x => x.SourceType != "Payment"))
                throw new OperationalPostingException("This foreign settlement needs verified carrying-value posting. Use a monetary payment or reconcile its source before applying an advance/offset.");
            var before = await new MonetaryOpenItemReader(db).ReadAsync(item, pending[0].EffectiveDate, token, item.SettledAmount - pending.Sum(x => x.Amount));
            settlementControls[item.Id] = (before.ControlAccountId, before.ControlSign);
            if (before.LatestHistoryDate > pending[0].EffectiveDate)
                throw new OperationalPostingException("Settlement cannot be inserted ahead of later monetary history. Choose a date on or after that history.");
            decimal foreign = before.Balance.ForeignOutstanding, carrying = before.Balance.BaseCarrying;
            foreach(var fact in pending)
            {
                var payment = db.Payments.Local.SingleOrDefault(x => x.Id == fact.SourceId) ?? await db.Payments.SingleOrDefaultAsync(x => x.Id == fact.SourceId, token);
                if (payment is null || payment.BranchId != item.BranchId || payment.BusinessPartnerId != item.BusinessPartnerId ||
                    payment.CurrencyId != item.CurrencyId || payment.WithholdingAmount != 0 ||
                    payment.Status != (fact.Amount > 0 ? PaymentStatuses.Posted : PaymentStatuses.Reversed) ||
                    fact.EffectiveDate != (fact.Amount > 0 ? payment.TransactionDate : payment.ReversalDate))
                    throw new OperationalPostingException("The foreign settlement must reconcile to its posted or reversed payment source; foreign withholding needs separate carrying evidence.");
                // A valuation is an end-of-day position. Cash later that day must
                // follow its dated reversal, or use the next transaction date.
                if (await (from line in db.FxValuationLines.IgnoreQueryFilters() join run in db.FxValuationRuns.IgnoreQueryFilters() on line.FxValuationRunId equals run.Id
                    join journal in db.JournalEntries.IgnoreQueryFilters() on run.JournalEntryId equals journal.Id
                    where line.OpenItemId == item.Id && (journal.Status == JournalEntryStatuses.Posted || journal.Status == JournalEntryStatuses.Reversed) &&
                        (run.ValuationDate > fact.EffectiveDate || run.ValuationDate == fact.EffectiveDate &&
                            (!run.ReversalDate.HasValue || run.ReversalDate > fact.EffectiveDate)) select line.Id).AnyAsync(token))
                    throw new OperationalPostingException("Choose a payment/correction date after the active end-of-day FX valuation, or reverse that valuation first.");
                decimal baseAmount;
                if (fact.Amount > 0)
                {
                    try { baseAmount = MonetaryItemCarryingValue.SettlementBase(foreign, carrying, fact.Amount); }
                    catch(InvalidOperationException error) { throw new OperationalPostingException(error.Message); }
                }
                else
                {
                    var originals = await db.OpenItemSettlementEvents.IgnoreQueryFilters().AsNoTracking().Where(x => x.OpenItemId == item.Id &&
                        x.SourceType == "Payment" && x.SourceId == payment.Id).ToArrayAsync(token);
                    if (originals.Length == 0 || originals.Any(x => !x.BaseAmount.HasValue) || originals.Sum(x => x.Amount) != -fact.Amount)
                        throw new OperationalPostingException("The foreign payment reversal requires its exact original signed settlement/base evidence.");
                    baseAmount = -originals.Sum(x => x.BaseAmount!.Value);
                }
                if (fact.BaseAmount.HasValue && fact.BaseAmount != baseAmount) throw new OperationalPostingException("The foreign settlement carrying amount does not match its immutable source evidence.");
                fact.BaseAmount = baseAmount; foreign -= fact.Amount; carrying -= baseAmount;
                if (foreign < 0 || foreign > item.OriginalAmount || carrying < 0 || foreign == 0 && carrying != 0 || foreign > 0 && carrying == 0)
                    throw new OperationalPostingException("The foreign settlement would leave an inconsistent monetary exposure or carrying residual.");
                foreignPayments.Add(payment.Id);
            }
        }
        foreach(var id in foreignPayments.Order()) await ApplyPaymentFxAsync(id, token);
    }
}
