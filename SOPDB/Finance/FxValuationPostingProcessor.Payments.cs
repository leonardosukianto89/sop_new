using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

internal sealed partial class FxValuationPostingProcessor
{
    private async Task ApplyPaymentFxAsync(Guid id, CancellationToken token)
    {
        var payment = db.Payments.Local.Single(x => x.Id == id);
        var key = "payment-fx:" + id.ToString("N");
        if (payment.Status == PaymentStatuses.Reversed)
        {
            await ReversePaymentFxAsync(payment, key, token); return;
        }
        var primary = db.JournalEntries.Local.SingleOrDefault(x => x.IdempotencyKey == "payment:" + id.ToString("N"));
        if (primary is null || db.Entry(primary).State != EntityState.Added || primary.SourceType != JournalEntrySources.Operational ||
            primary.SourceId != id || primary.Status != JournalEntryStatuses.Posted || primary.PostingDate != payment.TransactionDate)
            throw new OperationalPostingException("The foreign payment requires its newly staged cash/control journal. Reconcile any existing source key before posting.");
        var config = await (from b in db.Branches.IgnoreQueryFilters() join c in db.FxFinanceConfigurations.IgnoreQueryFilters() on b.CompanyId equals c.CompanyId
            where b.Id == payment.BranchId select c).SingleOrDefaultAsync(token)
            ?? throw new OperationalPostingException("Configure company FX gain/loss accounts before posting a foreign payment.");
        foreach(var pair in new[] { (config.GainAccountId, FinanceAccountSystemTypes.Revenue), (config.LossAccountId, FinanceAccountSystemTypes.Expense) })
            if (!await (from a in db.FinanceAccounts.IgnoreQueryFilters() join t in db.FinanceAccountTypes.IgnoreQueryFilters() on a.AccountTypeId equals t.Id
                where a.Id == pair.Item1 && a.IsPostable && !a.IsDeleted && !a.IsControlAccount && a.Status == FinanceAccountStatuses.Active &&
                    (!a.CurrencyId.HasValue || a.CurrencyId == config.BaseCurrencyId) && t.SystemType == pair.Item2 select a.Id).AnyAsync(token))
                throw new OperationalPostingException("The company FX gain/loss posting accounts must remain active and valid.");

        var primaryLines = db.JournalEntryLines.Local.Where(x => x.JournalEntryId == primary.Id).OrderBy(x => x.LineNumber).ToList();
        // The cash journal measures this payment at its own rate. Round once in
        // base currency, then retain any balancing cent in the FX P&L account.
        primary.CurrencyId = config.BaseCurrencyId;
        foreach(var line in primaryLines)
        {
            line.DebitAmount = line.BaseDebitAmount = MonetaryItemCarryingValue.Money(line.BaseDebitAmount);
            line.CreditAmount = line.BaseCreditAmount = MonetaryItemCarryingValue.Money(line.BaseCreditAmount);
            line.CurrencyId = config.BaseCurrencyId; line.ExchangeRateSnapshot = 1;
        }
        var roundDelta = primaryLines.Sum(x => x.BaseDebitAmount - x.BaseCreditAmount);
        if (roundDelta != 0)
        {
            var rounding = FxValuationService.BaseLine(primary, primaryLines.Count + 1, roundDelta > 0 ? config.GainAccountId : config.LossAccountId,
                roundDelta < 0 ? -roundDelta : 0, roundDelta > 0 ? roundDelta : 0, payment.BusinessPartnerId!.Value, payment.Id, payment.PostedBy ?? db.ScopeUserId);
            rounding.Description = "FX payment rounding"; db.JournalEntryLines.Add(rounding); primaryLines.Add(rounding);
        }
        primary.TotalDebit = primaryLines.Sum(x => x.BaseDebitAmount); primary.TotalCredit = primaryLines.Sum(x => x.BaseCreditAmount);
        var primaryAccounts = primaryLines.Select(x => x.FinanceAccountId).Distinct().ToArray();
        foreach(var account in await db.FinanceAccounts.IgnoreQueryFilters().Where(x => primaryAccounts.Contains(x.Id)).ToArrayAsync(token))
        { account.HasPostedActivity = true; account.FirstPostedAt ??= DateTime.UtcNow; }
        var desired = new Dictionary<Guid, decimal>();
        var facts = db.ChangeTracker.Entries<OpenItemSettlementEvent>().Where(x => x.State == EntityState.Added && x.Entity.SourceType == "Payment" && x.Entity.SourceId == id)
            .Select(x => x.Entity).ToArray();
        foreach(var fact in facts)
        {
            var item = db.OpenItems.Local.Single(x => x.Id == fact.OpenItemId);
            var source = settlementControls[item.Id];
            desired[source.Account] = desired.GetValueOrDefault(source.Account) - fact.BaseAmount!.Value * source.Sign;
            var allocations=await db.PaymentAllocations.Where(x=>x.PaymentId==payment.Id&&x.OpenItemId==item.Id).OrderBy(x=>x.LineNumber).ToArrayAsync(token);
            decimal remainingBase=fact.BaseAmount.Value;
            for(var index=0;index<allocations.Length;index++)
            {
                var allocation=allocations[index];var nominal=allocation.Amount+allocation.DiscountAmount+allocation.WriteOffAmount;
                var baseShare=index==allocations.Length-1?remainingBase:MonetaryItemCarryingValue.Money(fact.BaseAmount.Value*nominal/fact.Amount);
                remainingBase-=baseShare;
                var gain=MonetaryItemCarryingValue.RealizedGain(baseShare,MonetaryItemCarryingValue.Money(nominal*payment.ExchangeRateSnapshot),payment.IsCashInbound);
                if(allocation.RealizedFxGainLoss!=gain){allocation.RealizedFxGainLoss=gain;allocation.Version++;}
            }
        }
        foreach(var line in primaryLines.Where(x => x.Description is "AR" or "AP"))
            desired[line.FinanceAccountId] = desired.GetValueOrDefault(line.FinanceAccountId) - (line.BaseDebitAmount - line.BaseCreditAmount);
        var adjustments = desired.Where(x => x.Value != 0).OrderBy(x => x.Key).ToArray();
        if (adjustments.Length == 0) return;
        if (db.JournalEntries.Local.Any(x => x.IdempotencyKey == key) || await db.JournalEntries.IgnoreQueryFilters().AnyAsync(x => x.IdempotencyKey == key, token))
            throw new OperationalPostingException("A foreign payment realization can be posted only once with its parent cash journal.");
        var actor = payment.PostedBy ?? db.ScopeUserId;
        var journal = FxValuationService.NewJournal("FX-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(), payment.BranchId,
            primary.FiscalPeriodId, config.BaseCurrencyId, payment.TransactionDate, JournalEntrySources.Operational, payment.Id,
            payment.Number, key, "Realized FX " + payment.Number, actor);
        journal.Status = JournalEntryStatuses.Posted; journal.PostedBy = actor; journal.PostedAt = DateTime.UtcNow;
        var rows = adjustments.Select((x,i) => FxValuationService.BaseLine(journal, i + 1, x.Key, x.Value > 0 ? x.Value : 0,
            x.Value < 0 ? -x.Value : 0, payment.BusinessPartnerId!.Value, payment.Id, actor)).ToList();
        var delta = adjustments.Sum(x => x.Value);
        if (delta != 0) rows.Add(FxValuationService.BaseLine(journal, rows.Count + 1, delta > 0 ? config.GainAccountId : config.LossAccountId,
            delta < 0 ? -delta : 0, delta > 0 ? delta : 0, payment.BusinessPartnerId!.Value, payment.Id, actor));
        journal.TotalDebit = rows.Sum(x => x.BaseDebitAmount); journal.TotalCredit = rows.Sum(x => x.BaseCreditAmount);
        db.JournalEntries.Add(journal); db.JournalEntryLines.AddRange(rows);
        var usedAccounts = rows.Select(x => x.FinanceAccountId).Distinct().ToArray();
        foreach(var account in await db.FinanceAccounts.IgnoreQueryFilters().Where(x => usedAccounts.Contains(x.Id)).ToArrayAsync(token))
        { account.HasPostedActivity = true; account.FirstPostedAt ??= DateTime.UtcNow; }
        Audit(actor, "POST_REALIZED_FX", journal.Id, "Reconciled " + payment.Number + " at payment-rate cash and verified carried AR/AP; source settlement/base evidence is retained.");
    }

    private async Task ReversePaymentFxAsync(Payment payment, string key, CancellationToken token)
    {
        var original = await db.JournalEntries.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.IdempotencyKey == key, token);
        if (original is null) return;
        if (original.Status != JournalEntryStatuses.Posted || original.SourceType != JournalEntrySources.Operational || original.SourceId != payment.Id ||
            original.ReversalJournalEntryId.HasValue || !payment.ReversalDate.HasValue || !payment.ReversalJournalEntryId.HasValue)
            throw new OperationalPostingException("The foreign payment realization must be reversed once with its original parent payment.");
        var primary = db.JournalEntries.Local.SingleOrDefault(x => x.Id == payment.ReversalJournalEntryId);
        if (primary is null || primary.Status != JournalEntryStatuses.Posted || primary.PostingDate != payment.ReversalDate)
            throw new OperationalPostingException("The foreign payment's cash reversal is required in the same transaction.");
        var rows = await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.JournalEntryId == original.Id).OrderBy(x => x.LineNumber).ToArrayAsync(token);
        var actor = payment.ReversedBy ?? db.ScopeUserId;
        var reversal = FxValuationService.NewJournal("REV-FX-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(), payment.BranchId,
            primary.FiscalPeriodId, original.CurrencyId!.Value, payment.ReversalDate.Value, JournalEntrySources.Reversal, original.Id, original.Number,
            "payment-fx-reversal:" + payment.Id.ToString("N"), "Reversal realized FX " + payment.Number, actor);
        reversal.Status = JournalEntryStatuses.Posted; reversal.ReversalOfJournalEntryId = original.Id; reversal.PostedBy = actor; reversal.PostedAt = DateTime.UtcNow;
        reversal.TotalDebit = original.TotalCredit; reversal.TotalCredit = original.TotalDebit;
        db.JournalEntries.Add(reversal); db.JournalEntryLines.AddRange(rows.Select(x => new JournalEntryLine { JournalEntryId = reversal.Id,
            LineNumber = x.LineNumber, FinanceAccountId = x.FinanceAccountId, CurrencyId = x.CurrencyId, BusinessPartnerId = x.BusinessPartnerId,
            DebitAmount = x.CreditAmount, CreditAmount = x.DebitAmount, BaseDebitAmount = x.BaseCreditAmount, BaseCreditAmount = x.BaseDebitAmount,
            ExchangeRateSnapshot = x.ExchangeRateSnapshot, SourceLineId = x.Id, Description = reversal.Description, CreatedBy = actor }));
        original.Status = JournalEntryStatuses.Reversed; original.ReversalJournalEntryId = reversal.Id; original.Version++;
        original.ReversedAt = original.UpdatedAt = DateTime.UtcNow; original.ReversedBy = original.UpdatedBy = actor;
        Audit(actor, "REVERSE_REALIZED_FX", original.Id, "Reversed realized FX with " + payment.Number + "; original signed settlement/base amounts are restored.");
    }
}
