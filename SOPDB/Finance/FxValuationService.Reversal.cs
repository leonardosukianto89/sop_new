using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed partial class FxValuationService
{
    public async Task<FxValuationResult> ReverseAsync(ReverseFxValuationCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Reverse, false, token);
        var actor = Actor(user); var hash = MonetaryOpenItemReader.Hash(new { Actor = actor, Command = command });
        var run = await db.FxValuationRuns.SingleOrDefaultAsync(x => x.Id == command.RunId, token);
        if (run is null) return FxValuationResult.Failure("The FX valuation is unavailable.");
        if (run.ReversalRequestId == command.RequestId && run.ReversalJournalEntryId.HasValue)
            return run.ReversalRequestHash == hash ? FxValuationResult.Success(run.Id, run.ReversalJournalEntryId) : FxValuationResult.Failure("This FX reversal request was already used with different values.");
        if (command.RequestId == Guid.Empty || run.Version != command.BaseVersion || !run.JournalEntryId.HasValue || run.ReversalJournalEntryId.HasValue)
            return FxValuationResult.Failure("Reload the latest posted original FX valuation before reversal.");
        var reason = command.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length is < 8 or > 500 || command.ReversalDate < run.ValuationDate)
            return FxValuationResult.Failure("Give a reversal reason of 8–500 characters and a correction date on or after valuation.");
        await BranchAsync(run.BranchId, user, PermissionActions.Reverse, token); await CompleteScopeAsync(run.BranchId, token);
        var period = await PeriodAsync(run.BranchId, command.ReversalDate, token);
        var original = await db.JournalEntries.SingleOrDefaultAsync(x => x.Id == run.JournalEntryId, token);
        if (original is null || original.Status != JournalEntryStatuses.Posted || original.ReversalJournalEntryId.HasValue)
            return FxValuationResult.Failure("Only the posted original FX journal can be reversed.");
        var lines = await db.FxValuationLines.Where(x => x.FxValuationRunId == run.Id).OrderBy(x => x.OpenItemId).ToArrayAsync(token);
        if (lines.Length != await db.FxValuationLines.IgnoreQueryFilters().CountAsync(x => x.FxValuationRunId == run.Id, token)) throw new UnauthorizedAccessException();
        foreach(var line in lines)
        {
            var item = await MonetaryOpenItemReader.LockAsync(db, line.OpenItemId, token) ?? throw new UnauthorizedAccessException();
            var source = await new MonetaryOpenItemReader(db).ReadAsync(item, command.ReversalDate, token);
            if (source.LatestHistoryDate > command.ReversalDate ||
                source.Balance.ForeignOutstanding != line.ForeignOutstanding || source.Balance.BaseCarrying != line.TranslatedBase)
                return FxValuationResult.Failure("The valued item has dependent settlement or valuation history. Reverse later valuations first, or create a new dated valuation for its current exposure.");
            if (await (from l in db.FxValuationLines.IgnoreQueryFilters() join r in db.FxValuationRuns.IgnoreQueryFilters() on l.FxValuationRunId equals r.Id
                join j in db.JournalEntries.IgnoreQueryFilters() on r.JournalEntryId equals j.Id
                where l.OpenItemId == item.Id && r.Id != run.Id && j.Status == JournalEntryStatuses.Posted &&
                    (r.ValuationDate > run.ValuationDate || r.ValuationDate == run.ValuationDate && j.PostedAt > original.PostedAt)
                select r.Id).AnyAsync(token)) return FxValuationResult.Failure("Reverse later active FX valuations for this item before reversing this valuation.");
        }
        var reversal = await CorrectionAsync(original, period.Id, command.ReversalDate, reason, "fx-valuation-reversal:" + run.Id.ToString("N"), actor, token);
        run.ReversalJournalEntryId = reversal.Id; run.ReversalDate = command.ReversalDate; run.ReversalReason = reason;
        run.ReversalRequestId = command.RequestId; run.ReversalRequestHash = hash; run.Version++;
        foreach(var line in lines)
        {
            var item = db.OpenItems.Local.Single(x => x.Id == line.OpenItemId); item.Version++; item.UpdatedAt = DateTime.UtcNow; item.UpdatedBy = actor;
        }
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "REVERSE_FX", PermissionResources.GeneralJournal, original.Id.ToString(), "Reversed the dated FX carrying adjustment without settling foreign exposure.",
            after: new { RunId = run.Id, OriginalJournalId = original.Id, ReversalJournalId = reversal.Id, command.ReversalDate, Reason = reason }, cancellationToken: token);
        return FxValuationResult.Success(run.Id, reversal.Id);
    }

    public async Task<FxValuationResult> ReverseOpeningAsync(ReverseForeignCurrencyOpeningCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Reverse, true, token);
        var actor = Actor(user); var hash = MonetaryOpenItemReader.Hash(new { Actor = actor, Command = command });
        var opening = await db.ForeignCurrencyOpenings.SingleOrDefaultAsync(x => x.Id == command.OpeningId, token);
        if (opening is null) return FxValuationResult.Failure("The foreign opening is unavailable.");
        if (opening.ReversalRequestId == command.RequestId && opening.ReversalJournalEntryId.HasValue)
            return opening.ReversalRequestHash == hash ? FxValuationResult.Success(opening.Id, opening.ReversalJournalEntryId) : FxValuationResult.Failure("This opening reversal request was already used with different values.");
        if (command.RequestId == Guid.Empty || opening.Version != command.BaseVersion || opening.ReversalJournalEntryId.HasValue)
            return FxValuationResult.Failure("Reload the latest original foreign opening before reversal.");
        var reason = command.Reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length is < 8 or > 500 || command.ReversalDate < opening.DocumentDate)
            return FxValuationResult.Failure("Give a reversal reason of 8–500 characters and a date on or after the opening.");
        await BranchAsync(opening.BranchId, user, PermissionActions.Reverse, token); await CompleteScopeAsync(opening.BranchId, token);
        var period = await PeriodAsync(opening.BranchId, command.ReversalDate, token);
        var item = await MonetaryOpenItemReader.LockAsync(db, opening.OpenItemId, token);
        var original = await db.JournalEntries.SingleOrDefaultAsync(x => x.Id == opening.JournalEntryId, token);
        if (item is null || original is null || original.Status != JournalEntryStatuses.Posted || original.ReversalJournalEntryId.HasValue)
            return FxValuationResult.Failure("Only a posted original monetary opening can be reversed.");
        if (item.SettledAmount != 0 || item.NonCashSettledAmount != 0)
            return FxValuationResult.Failure("Reverse active settlements first. A foreign opening can be corrected only after its full original exposure has been restored.");
        var source = await new MonetaryOpenItemReader(db).ReadAsync(item, command.ReversalDate, token);
        if (source.LatestHistoryDate > command.ReversalDate || source.Balance.ForeignOutstanding != opening.ForeignAmount || source.Balance.BaseCarrying != opening.OriginalBaseAmount ||
            await (from l in db.FxValuationLines.IgnoreQueryFilters() join r in db.FxValuationRuns.IgnoreQueryFilters() on l.FxValuationRunId equals r.Id
                join j in db.JournalEntries.IgnoreQueryFilters() on r.JournalEntryId equals j.Id
                where l.OpenItemId == item.Id && j.Status == JournalEntryStatuses.Posted select r.Id).AnyAsync(token))
            return FxValuationResult.Failure("Reverse active FX valuations and choose a correction date after their history before reversing the opening.");
        var reversal = await CorrectionAsync(original, period.Id, command.ReversalDate, reason, "foreign-opening-reversal:" + opening.Id.ToString("N"), actor, token);
        opening.ReversalJournalEntryId = reversal.Id; opening.ReversalDate = command.ReversalDate; opening.ReversalReason = reason;
        opening.ReversalRequestId = command.RequestId; opening.ReversalRequestHash = hash; opening.Version++;
        // Keep the source present for historical reports; its dated correction
        // closes exposure instead of hiding all dates behind Cancelled status.
        db.OpenItemSettlementEvents.Add(new OpenItemSettlementEvent { OpenItemId = item.Id, SourceType = "ForeignOpeningReversal", SourceId = opening.Id,
            SourceNumber = opening.Number, EffectiveDate = command.ReversalDate, Amount = opening.ForeignAmount, BaseAmount = opening.OriginalBaseAmount, CreatedBy = actor });
        item.SettledAmount = item.OriginalAmount; item.NonCashSettledAmount = item.OriginalAmount; item.Status = OpenItemStatuses.Settled;
        item.Version++; item.UpdatedAt = DateTime.UtcNow; item.UpdatedBy = actor;
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "REVERSE_FOREIGN_OPENING", PermissionResources.GeneralJournal, original.Id.ToString(), "Closed a monetary opening through a dated source correction with retained history.",
            after: new { OpeningId = opening.Id, OpenItemId = item.Id, ReversalJournalId = reversal.Id, command.ReversalDate, Reason = reason }, cancellationToken: token);
        return FxValuationResult.Success(opening.Id, reversal.Id);
    }

    private async Task<JournalEntry> CorrectionAsync(JournalEntry original, Guid period, DateOnly date, string reason, string key, Guid actor, CancellationToken token)
    {
        var sourceLines = await db.JournalEntryLines.AsNoTracking().Where(x => x.JournalEntryId == original.Id).OrderBy(x => x.LineNumber).ToArrayAsync(token);
        if (sourceLines.Length == 0 || sourceLines.Sum(x => x.BaseDebitAmount) != original.TotalDebit || sourceLines.Sum(x => x.BaseCreditAmount) != original.TotalCredit || original.TotalDebit != original.TotalCredit)
            throw new OperationalPostingException("Reconcile the original FX journal before reversal.");
        var reversal = NewJournal("REV-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(), original.BranchId, period, original.CurrencyId!.Value, date,
            JournalEntrySources.Reversal, original.Id, original.Number, key, "Reversal " + original.Number + ": " + reason, actor);
        reversal.ReversalOfJournalEntryId = original.Id; reversal.Status = JournalEntryStatuses.Posted; reversal.PostedAt = DateTime.UtcNow; reversal.PostedBy = actor;
        reversal.TotalDebit = original.TotalCredit; reversal.TotalCredit = original.TotalDebit;
        db.JournalEntries.Add(reversal); db.JournalEntryLines.AddRange(sourceLines.Select(x => new JournalEntryLine { JournalEntryId = reversal.Id,
            LineNumber = x.LineNumber, FinanceAccountId = x.FinanceAccountId, BusinessPartnerId = x.BusinessPartnerId, DepartmentId = x.DepartmentId,
            ProductId = x.ProductId, CurrencyId = x.CurrencyId, DebitAmount = x.CreditAmount, CreditAmount = x.DebitAmount,
            BaseDebitAmount = x.BaseCreditAmount, BaseCreditAmount = x.BaseDebitAmount, ExchangeRateSnapshot = x.ExchangeRateSnapshot,
            SourceLineId = x.Id, Description = reversal.Description, CreatedBy = actor }));
        original.Status = JournalEntryStatuses.Reversed; original.ReversalJournalEntryId = reversal.Id;
        original.ReversedAt = original.UpdatedAt = DateTime.UtcNow; original.ReversedBy = original.UpdatedBy = actor; original.Version++;
        return reversal;
    }
}
