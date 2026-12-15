using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed partial class FxValuationService
{
    public async Task<FxValuationResult> PreviewAsync(PreviewFxValuationCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, false, token);
        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, user, PermissionResources.GeneralJournal, token);
        if (entryBranch == Guid.Empty)
            return FxValuationResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };
        var actor = Actor(user); var hash = MonetaryOpenItemReader.Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return FxValuationResult.Failure("An FX preview request identifier is required.");
        var replay = await db.FxValuationRuns.SingleOrDefaultAsync(x => x.PreviewRequestId == command.RequestId, token);
        if (replay is not null) return replay.PreviewRequestHash == hash ? FxValuationResult.Success(replay.Id, replay.JournalEntryId) : FxValuationResult.Failure("This FX preview request was already used with different values.");
        var branch = await BranchAsync(command.BranchId, user, PermissionActions.Create, token);
        await CompleteScopeAsync(branch.Id, token);
        var config = await ConfigurationAsync(branch.CompanyId, token);
        await PeriodAsync(branch.Id, command.ValuationDate, token);
        var rate = await RateAsync(command.ExchangeRateId, command.CurrencyId, config.BaseCurrencyId, command.ValuationDate, token);
        var itemIds = await db.OpenItems.Where(x => x.BranchId == branch.Id && x.CurrencyId == command.CurrencyId &&
            x.DocumentDate <= command.ValuationDate && x.Status != OpenItemStatuses.Cancelled &&
            (x.ItemType == OpenItemTypes.Receivable || x.ItemType == OpenItemTypes.Payable || x.ItemType == OpenItemTypes.CreditNote || x.ItemType == OpenItemTypes.DebitNote))
            .OrderBy(x => x.Id).Select(x => x.Id).Take(501).ToArrayAsync(token);
        if (itemIds.Length > 500) return FxValuationResult.Failure("An FX preview supports up to 500 monetary items in one branch/currency. Reconcile or narrow the exposure first.");
        var run = new FxValuationRun { BranchId = branch.Id, CurrencyId = command.CurrencyId, BaseCurrencyId = config.BaseCurrencyId,
            ValuationDate = command.ValuationDate, ExchangeRateId = rate.Id, ExchangeRateVersion = rate.Version, RateRevisionNo = rate.VersionNo,
            ClosingRate = rate.Rate, GainAccountId = config.GainAccountId, LossAccountId = config.LossAccountId,
            PreviewRequestId = command.RequestId, PreviewRequestHash = hash, CreatedBy = actor };
        var lines = new List<FxValuationLine>();
        foreach(var id in itemIds)
        {
            var item = await MonetaryOpenItemReader.LockAsync(db, id, token) ?? throw new UnauthorizedAccessException();
            var source = await new MonetaryOpenItemReader(db).ReadAsync(item, run.ValuationDate, token);
            if (source.LatestHistoryDate > run.ValuationDate) return FxValuationResult.Failure("A monetary item has later settlement or valuation history. Choose a valuation date on or after that history.");
            if (source.Balance.ForeignOutstanding == 0) continue;
            if (!await db.BusinessPartners.AnyAsync(x => x.Id == item.BusinessPartnerId, token) ||
                !await db.FinanceAccounts.AnyAsync(x => x.Id == source.ControlAccountId, token)) throw new UnauthorizedAccessException();
            var translated = MonetaryItemCarryingValue.Revalue(source.Balance, rate.Rate);
            lines.Add(new() { FxValuationRunId = run.Id, LineNumber = lines.Count + 1, OpenItemId = item.Id, OpenItemVersion = item.Version,
                BusinessPartnerId = item.BusinessPartnerId, SourceJournalEntryId = source.SourceJournalId, ControlAccountId = source.ControlAccountId,
                Side = source.Side, ControlSign = source.ControlSign, ForeignOutstanding = source.Balance.ForeignOutstanding,
                BaseCarryingBefore = source.Balance.BaseCarrying, TranslatedBase = translated.TranslatedBase, BaseDelta = translated.BaseDelta,
                SettlementHistoryHash = source.SettlementHistoryHash, CarryingHistoryHash = source.CarryingHistoryHash });
        }
        run.Number = await numbers.NextAsync("FX_VALUATION", "FXV", 5); run.SnapshotHash = SnapshotHash(run, lines);
        db.FxValuationRuns.Add(run); db.FxValuationLines.AddRange(lines); await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "PREVIEW_FX", PermissionResources.GeneralJournal, run.Id.ToString(),
            "Stored a dated FX preview with immutable source/rate snapshots; no financial posting.",
            after: new { run.Number, run.ValuationDate, run.ExchangeRateId, run.RateRevisionNo, run.ClosingRate, run.SnapshotHash, Items = lines.Count }, cancellationToken: token);
        return FxValuationResult.Success(run.Id);
    }

    public async Task<FxValuationResult> GenerateJournalAsync(GenerateFxValuationJournalCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, false, token);
        var actor = Actor(user); var hash = MonetaryOpenItemReader.Hash(new { Actor = actor, Command = command });
        var run = await db.FxValuationRuns.SingleOrDefaultAsync(x => x.Id == command.RunId, token);
        if (run is null) return FxValuationResult.Failure("The FX preview is unavailable.");
        if (run.GenerateRequestId == command.RequestId && run.JournalEntryId.HasValue)
            return run.GenerateRequestHash == hash ? FxValuationResult.Success(run.Id, run.JournalEntryId) : FxValuationResult.Failure("This FX generation request was already used with different values.");
        if (command.RequestId == Guid.Empty || run.Version != command.BaseVersion || run.JournalEntryId.HasValue)
            return FxValuationResult.Failure("Reload the latest ungenerated FX preview. Continue an existing journal from its source link.");
        await BranchAsync(run.BranchId, user, PermissionActions.Create, token); await CompleteScopeAsync(run.BranchId, token);
        var period = await PeriodAsync(run.BranchId, run.ValuationDate, token);
        var lines = await db.FxValuationLines.Where(x => x.FxValuationRunId == run.Id).OrderBy(x => x.LineNumber).ToArrayAsync(token);
        if (lines.Length != await db.FxValuationLines.IgnoreQueryFilters().CountAsync(x => x.FxValuationRunId == run.Id, token)) throw new UnauthorizedAccessException();
        if (!lines.Any(x => x.BaseDelta != 0)) return FxValuationResult.Failure("This preview has no exchange adjustment to post. Its source/rate snapshot remains available for review.");
        await RecheckSnapshotAsync(db, run, lines, token);
        var number = await numbers.NextAsync(GeneralJournalService.JournalEntryDocumentType, "GL", 5);
        var journal = NewJournal(number, run.BranchId, period.Id, run.BaseCurrencyId, run.ValuationDate,
            JournalEntrySources.Operational, run.Id, run.Number, MonetaryOpenItemReader.ValuationKey(run.Id), "FX valuation " + run.Number, actor);
        var journalLines = new List<JournalEntryLine>();
        foreach(var line in lines.Where(x => x.BaseDelta != 0))
        {
            var delta = line.BaseDelta * line.ControlSign;
            journalLines.Add(BaseLine(journal, journalLines.Count + 1, line.ControlAccountId, delta > 0 ? delta : 0, delta < 0 ? -delta : 0, line.BusinessPartnerId, line.Id, actor));
            journalLines.Add(BaseLine(journal, journalLines.Count + 1, delta > 0 ? run.GainAccountId : run.LossAccountId,
                delta < 0 ? -delta : 0, delta > 0 ? delta : 0, line.BusinessPartnerId, line.Id, actor));
        }
        journal.TotalDebit = journalLines.Sum(x => x.BaseDebitAmount); journal.TotalCredit = journalLines.Sum(x => x.BaseCreditAmount);
        run.JournalEntryId = journal.Id; run.GenerateRequestId = command.RequestId; run.GenerateRequestHash = hash; run.Version++;
        db.JournalEntries.Add(journal); db.JournalEntryLines.AddRange(journalLines); await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "GENERATE_FX_DRAFT", PermissionResources.GeneralJournal, journal.Id.ToString(),
            "Created an FX journal Draft. Normal approval/posting will recheck and lock monetary sources before changing carrying values.",
            after: new { run.Id, run.Number, JournalId = journal.Id, run.SnapshotHash }, cancellationToken: token);
        return FxValuationResult.Success(run.Id, journal.Id);
    }
}
