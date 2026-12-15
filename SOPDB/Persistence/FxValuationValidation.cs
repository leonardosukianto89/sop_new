using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidateFxValuationsAsync(CancellationToken token)
    {
        var derived=ChangeTracker.Entries<PaymentAllocation>().Where(x=>x.State==EntityState.Added||x.State==EntityState.Modified&&x.Property(a=>a.RealizedFxGainLoss).IsModified).ToArray();
        foreach(var entry in derived)
        {
            var payment=Payments.Local.SingleOrDefault(x=>x.Id==entry.Entity.PaymentId)??await Payments.IgnoreQueryFilters().AsNoTracking().SingleAsync(x=>x.Id==entry.Entity.PaymentId,token);
            if(payment.Status==PaymentStatuses.Draft&&entry.Entity.RealizedFxGainLoss!=0)throw new OperationalPostingException("Realized FX is calculated from verified carrying value when the payment is posted.");
            if(payment.Status!=PaymentStatuses.Posted)continue;
            var fact=ChangeTracker.Entries<SOPMODEL.Entities.Distribution.OpenItemSettlementEvent>().Where(x=>x.State==EntityState.Added&&x.Entity.SourceType=="Payment"&&x.Entity.SourceId==payment.Id&&x.Entity.OpenItemId==entry.Entity.OpenItemId)
                .Select(x=>x.Entity).SingleOrDefault();
            if(fact?.BaseAmount is null||fact.Amount<=0)throw new OperationalPostingException("Realized FX requires the matching new signed carrying-value settlement evidence.");
            var allocations=await PaymentAllocations.Where(x=>x.PaymentId==payment.Id&&x.OpenItemId==entry.Entity.OpenItemId).OrderBy(x=>x.LineNumber).ToArrayAsync(token);
            decimal remaining=fact.BaseAmount.Value;
            for(var index=0;index<allocations.Length;index++)
            {
                var allocation=allocations[index];var nominal=allocation.Amount+allocation.DiscountAmount+allocation.WriteOffAmount;
                var share=index==allocations.Length-1?remaining:MonetaryItemCarryingValue.Money(fact.BaseAmount.Value*nominal/fact.Amount);remaining-=share;
                var gain=MonetaryItemCarryingValue.RealizedGain(share,MonetaryItemCarryingValue.Money(nominal*payment.ExchangeRateSnapshot),payment.IsCashInbound);
                if(allocation.RealizedFxGainLoss!=gain)throw new OperationalPostingException("Derived realized FX must match the immutable carrying-value share and payment-rate snapshot.");
            }
        }
        foreach(var entry in ChangeTracker.Entries<SOPMODEL.Entities.Distribution.OpenItemSettlementEvent>().Where(x => x.State == EntityState.Added && x.Entity.SourceType == "ForeignOpeningReversal").ToArray())
        {
            var fact = entry.Entity;
            var opening = ForeignCurrencyOpenings.Local.SingleOrDefault(x => x.Id == fact.SourceId) ?? await ForeignCurrencyOpenings.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == fact.SourceId, token);
            if (opening is null || opening.OpenItemId != fact.OpenItemId || !opening.ReversalJournalEntryId.HasValue || opening.ReversalDate != fact.EffectiveDate ||
                fact.Amount != opening.ForeignAmount || fact.BaseAmount != opening.OriginalBaseAmount ||
                await OpenItemSettlementEvents.IgnoreQueryFilters().AnyAsync(x => x.SourceType == fact.SourceType && x.SourceId == fact.SourceId, token))
                throw new OperationalPostingException("A monetary opening can close only once through its typed dated source correction.");
        }
        foreach(var entry in ChangeTracker.Entries<FxFinanceConfiguration>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var row = entry.Entity;
            if (entry.State == EntityState.Deleted || row.CompanyId == Guid.Empty || row.BaseCurrencyId == Guid.Empty || row.GainAccountId == Guid.Empty ||
                row.LossAccountId == Guid.Empty || row.OpeningEquityAccountId == Guid.Empty || row.LastRequestId == Guid.Empty || row.LastRequestHash.Length != 64 ||
                row.UpdatedBy == Guid.Empty || entry.State == EntityState.Modified &&
                (entry.Property(x => x.CompanyId).IsModified || entry.Property(x => x.BaseCurrencyId).IsModified || row.Version != entry.OriginalValues.GetValue<long>(nameof(FxFinanceConfiguration.Version)) + 1))
                throw new OperationalPostingException("FX account configuration requires immutable company/base currency, a versioned request and an audit actor.");
        }
        foreach(var entry in ChangeTracker.Entries<ForeignCurrencyOpening>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var row = entry.Entity;
            if (entry.State == EntityState.Deleted || entry.State == EntityState.Modified && entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not
                (nameof(ForeignCurrencyOpening.Version) or nameof(ForeignCurrencyOpening.ReversalJournalEntryId) or nameof(ForeignCurrencyOpening.ReversalDate) or
                 nameof(ForeignCurrencyOpening.ReversalRequestId) or nameof(ForeignCurrencyOpening.ReversalRequestHash) or nameof(ForeignCurrencyOpening.ReversalReason))))
                throw new OperationalPostingException("Foreign opening source and rate evidence are immutable. Cancel an unposted source or use its dated reversal.");
            var validOpeningRate = row.CurrencyId == row.BaseCurrencyId
                ? !row.ExchangeRateId.HasValue && row.ExchangeRateVersion == 0 && row.RateSnapshot == 1m
                : row.ExchangeRateId.HasValue && row.ExchangeRateVersion > 0 && row.RateSnapshot > 0;
            if (row.Side is not ("AR" or "AP") || row.ForeignAmount <= 0 || !validOpeningRate ||
                row.OriginalBaseAmount != MonetaryItemCarryingValue.Money(row.ForeignAmount * row.RateSnapshot) || row.DueDate < row.DocumentDate ||
                row.RequestId == Guid.Empty || row.RequestHash.Length != 64 || row.CreatedBy == Guid.Empty || string.IsNullOrWhiteSpace(row.Number) || string.IsNullOrWhiteSpace(row.Description))
                throw new OperationalPostingException("The foreign opening has invalid monetary, date, source or request evidence.");
            if (entry.State == EntityState.Modified && (row.Version != entry.OriginalValues.GetValue<long>(nameof(ForeignCurrencyOpening.Version)) + 1 ||
                entry.OriginalValues.GetValue<Guid?>(nameof(ForeignCurrencyOpening.ReversalJournalEntryId)).HasValue))
                throw new OperationalPostingException("A foreign opening correction requires the current version and cannot rewrite a prior correction.");
            await ValidateOpeningJournalAsync(row, token);
            if (entry.State == EntityState.Added && (await FxJournalAsync(row.JournalEntryId, token)).Status != JournalEntryStatuses.Draft)
                throw new OperationalPostingException("Create a monetary opening as a Draft source before normal approval and posting.");
        }
        foreach(var entry in ChangeTracker.Entries<FxValuationRun>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var row = entry.Entity;
            if (entry.State == EntityState.Deleted || entry.State == EntityState.Modified && entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not
                (nameof(FxValuationRun.Version) or nameof(FxValuationRun.JournalEntryId) or nameof(FxValuationRun.GenerateRequestId) or nameof(FxValuationRun.GenerateRequestHash) or
                 nameof(FxValuationRun.ReversalJournalEntryId) or nameof(FxValuationRun.ReversalDate) or nameof(FxValuationRun.ReversalRequestId) or
                 nameof(FxValuationRun.ReversalRequestHash) or nameof(FxValuationRun.ReversalReason))))
                throw new OperationalPostingException("FX previews and their monetary/rate snapshots are immutable. Create a new dated preview.");
            if (row.BranchId == Guid.Empty || row.CurrencyId == row.BaseCurrencyId || row.ClosingRate <= 0 || row.ExchangeRateVersion < 1 || row.RateRevisionNo < 1 ||
                row.PreviewRequestId == Guid.Empty || row.PreviewRequestHash.Length != 64 || row.CreatedBy == Guid.Empty || string.IsNullOrWhiteSpace(row.Number) ||
                row.JournalEntryId.HasValue && (!row.GenerateRequestId.HasValue || row.GenerateRequestId == Guid.Empty || row.GenerateRequestHash?.Length != 64))
                throw new OperationalPostingException("The FX preview requires complete dated currency, rate, source and request evidence.");
            if (entry.State == EntityState.Modified && (row.Version != entry.OriginalValues.GetValue<long>(nameof(FxValuationRun.Version)) + 1 ||
                entry.OriginalValues.GetValue<Guid?>(nameof(FxValuationRun.JournalEntryId)) is { } oldJournal && oldJournal != row.JournalEntryId ||
                entry.OriginalValues.GetValue<Guid?>(nameof(FxValuationRun.ReversalJournalEntryId)).HasValue))
                throw new OperationalPostingException("The FX journal and reversal links may only be assigned once using the current version.");
            var lines = await FxLinesAsync(row.Id, token);
            if (entry.State == EntityState.Added && row.JournalEntryId.HasValue)
                throw new OperationalPostingException("Store an immutable FX preview before generating its journal Draft.");
            if (FxValuationService.SnapshotHash(row, lines) != row.SnapshotHash) throw new OperationalPostingException("The immutable FX preview hash does not reconcile.");
            if (row.JournalEntryId.HasValue) await ValidateValuationJournalAsync(row, lines, token);
        }
        foreach(var entry in ChangeTracker.Entries<FxValuationLine>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var row = entry.Entity;
            var parent = ChangeTracker.Entries<FxValuationRun>().SingleOrDefault(x => x.Entity.Id == row.FxValuationRunId);
            if (entry.State != EntityState.Added || parent?.State != EntityState.Added || row.LineNumber < 1 || row.ForeignOutstanding <= 0 ||
                row.BaseCarryingBefore <= 0 || row.TranslatedBase <= 0 || row.TranslatedBase - row.BaseCarryingBefore != row.BaseDelta ||
                row.OpenItemVersion < 1 || row.ControlSign is not (-1 or 1) || row.Side is not ("AR" or "AP") ||
                row.SettlementHistoryHash.Length != 64 || row.CarryingHistoryHash.Length != 64)
                throw new OperationalPostingException("FX line snapshots are append-only and require verified positive monetary exposure.");
        }
        var affected = ChangeTracker.Entries<JournalEntry>().Where(x => x.State is EntityState.Added or EntityState.Modified).Select(x => x.Entity.Id)
            .Concat(ChangeTracker.Entries<JournalEntryLine>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).Select(x => x.Entity.JournalEntryId)).Distinct().ToArray();
        foreach(var id in affected)
        {
            var opening = ForeignCurrencyOpenings.Local.SingleOrDefault(x => x.JournalEntryId == id) ?? await ForeignCurrencyOpenings.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.JournalEntryId == id, token);
            if (opening is not null) await ValidateOpeningJournalAsync(opening, token);
            var run = FxValuationRuns.Local.SingleOrDefault(x => x.JournalEntryId == id) ?? await FxValuationRuns.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.JournalEntryId == id, token);
            if (run is not null) await ValidateValuationJournalAsync(run, await FxLinesAsync(run.Id, token), token);
        }
        foreach(var entry in ChangeTracker.Entries<JournalEntry>().Where(x => x.State == EntityState.Added).ToArray())
        {
            var row = entry.Entity; var key = row.IdempotencyKey ?? "";
            if (key.StartsWith("foreign-opening:", StringComparison.Ordinal) && !(ForeignCurrencyOpenings.Local.Any(x => x.JournalEntryId == row.Id) || await ForeignCurrencyOpenings.IgnoreQueryFilters().AnyAsync(x => x.JournalEntryId == row.Id, token)) ||
                key.StartsWith("fx-valuation:", StringComparison.Ordinal) && !(FxValuationRuns.Local.Any(x => x.JournalEntryId == row.Id) || await FxValuationRuns.IgnoreQueryFilters().AnyAsync(x => x.JournalEntryId == row.Id, token)) ||
                key.StartsWith("payment-fx:", StringComparison.Ordinal) && (row.SourceType != JournalEntrySources.Operational || !row.SourceId.HasValue || key != "payment-fx:" + row.SourceId.Value.ToString("N") ||
                    !(Payments.Local.Any(x => x.Id == row.SourceId && x.Status == PaymentStatuses.Posted) || await Payments.IgnoreQueryFilters().AnyAsync(x => x.Id == row.SourceId && x.Status == PaymentStatuses.Posted, token))))
                throw new OperationalPostingException("Reserved FX source keys require their typed source record; a manual journal cannot claim them.");
        }
    }

    private async Task<JournalEntryLine[]> FxJournalLinesAsync(Guid id, CancellationToken token)
    {
        var rows = (await JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.JournalEntryId == id).ToArrayAsync(token)).ToDictionary(x => x.Id);
        foreach(var entry in ChangeTracker.Entries<JournalEntryLine>().Where(x => x.Entity.JournalEntryId == id))
        { if (entry.State == EntityState.Deleted) rows.Remove(entry.Entity.Id); else rows[entry.Entity.Id] = entry.Entity; }
        return rows.Values.OrderBy(x => x.LineNumber).ToArray();
    }
    private async Task<FxValuationLine[]> FxLinesAsync(Guid id, CancellationToken token)
    {
        var rows = (await FxValuationLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.FxValuationRunId == id).ToArrayAsync(token)).ToDictionary(x => x.Id);
        foreach(var entry in ChangeTracker.Entries<FxValuationLine>().Where(x => x.Entity.FxValuationRunId == id))
        { if (entry.State == EntityState.Deleted) rows.Remove(entry.Entity.Id); else rows[entry.Entity.Id] = entry.Entity; }
        return rows.Values.OrderBy(x => x.LineNumber).ToArray();
    }
    private async Task<JournalEntry> FxJournalAsync(Guid id, CancellationToken token) => JournalEntries.Local.SingleOrDefault(x => x.Id == id) ??
        await JournalEntries.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token) ?? throw new OperationalPostingException("The typed FX source journal is missing.");

    private async Task ValidateOpeningJournalAsync(ForeignCurrencyOpening opening, CancellationToken token)
    {
        var journal = await FxJournalAsync(opening.JournalEntryId, token);
        ValidateFxHeader(journal, opening.BranchId, opening.BaseCurrencyId, opening.DocumentDate, JournalEntrySources.Opening, opening.Id,
            opening.Number, MonetaryOpenItemReader.OpeningKey(opening.Id), opening.Description, opening.CreatedBy);
        var debit = opening.Side == "AR"; var amount = opening.OriginalBaseAmount;
        var expected = new[] { FxValuationService.BaseLine(journal, 1, opening.ControlAccountId, debit ? amount : 0, debit ? 0 : amount, opening.BusinessPartnerId, opening.Id, opening.CreatedBy),
            FxValuationService.BaseLine(journal, 2, opening.EquityAccountId, debit ? 0 : amount, debit ? amount : 0, opening.BusinessPartnerId, opening.Id, opening.CreatedBy) };
        ValidateFxLines(journal, await FxJournalLinesAsync(journal.Id, token), expected);
        await ValidateFxCorrectionAsync(journal, opening.ReversalJournalEntryId, opening.ReversalDate, opening.ReversalRequestId, opening.ReversalRequestHash, opening.ReversalReason, token);
    }
    private async Task ValidateValuationJournalAsync(FxValuationRun run, FxValuationLine[] lines, CancellationToken token)
    {
        var journal = await FxJournalAsync(run.JournalEntryId!.Value, token);
        ValidateFxHeader(journal, run.BranchId, run.BaseCurrencyId, run.ValuationDate, JournalEntrySources.Operational, run.Id, run.Number,
            MonetaryOpenItemReader.ValuationKey(run.Id), "FX valuation " + run.Number, run.CreatedBy);
        var expected = new List<JournalEntryLine>();
        foreach(var line in lines.Where(x => x.BaseDelta != 0))
        {
            var delta = line.BaseDelta * line.ControlSign;
            expected.Add(FxValuationService.BaseLine(journal, expected.Count + 1, line.ControlAccountId, delta > 0 ? delta : 0, delta < 0 ? -delta : 0, line.BusinessPartnerId, line.Id, run.CreatedBy));
            expected.Add(FxValuationService.BaseLine(journal, expected.Count + 1, delta > 0 ? run.GainAccountId : run.LossAccountId, delta < 0 ? -delta : 0, delta > 0 ? delta : 0, line.BusinessPartnerId, line.Id, run.CreatedBy));
        }
        ValidateFxLines(journal, await FxJournalLinesAsync(journal.Id, token), expected.ToArray());
        await ValidateFxCorrectionAsync(journal, run.ReversalJournalEntryId, run.ReversalDate, run.ReversalRequestId, run.ReversalRequestHash, run.ReversalReason, token);
    }
    private static void ValidateFxHeader(JournalEntry journal, Guid branch, Guid currency, DateOnly date, string type, Guid source, string number, string key, string description, Guid actor)
    {
        if (journal.BranchId != branch || journal.CurrencyId != currency || journal.PostingDate != date || journal.DocumentDate != date || journal.SourceType != type ||
            journal.SourceId != source || journal.SourceNumber != number || journal.IdempotencyKey != key || journal.Description != description || journal.CreatedBy != actor)
            throw new OperationalPostingException("Generated FX journal source, date, currency and description are immutable. Correct the typed source instead.");
    }
    private static void ValidateFxLines(JournalEntry journal, JournalEntryLine[] actual, JournalEntryLine[] expected)
    {
        if (expected.Length == 0 || actual.Length != expected.Length || actual.Select((line,i) => new { line, expected = expected[i] }).Any(x =>
            x.line.LineNumber != x.expected.LineNumber || x.line.FinanceAccountId != x.expected.FinanceAccountId || x.line.BusinessPartnerId != x.expected.BusinessPartnerId ||
            x.line.CurrencyId != x.expected.CurrencyId || x.line.DepartmentId.HasValue || x.line.ProductId.HasValue || x.line.ExchangeRateSnapshot != 1 ||
            x.line.BaseDebitAmount != x.expected.BaseDebitAmount || x.line.BaseCreditAmount != x.expected.BaseCreditAmount ||
            x.line.DebitAmount != x.expected.DebitAmount || x.line.CreditAmount != x.expected.CreditAmount || x.line.SourceLineId != x.expected.SourceLineId) ||
            journal.TotalDebit != expected.Sum(x => x.BaseDebitAmount) || journal.TotalCredit != expected.Sum(x => x.BaseCreditAmount))
            throw new OperationalPostingException("The generated FX journal must exactly match its immutable source lines and balanced base amounts.");
    }
    private async Task ValidateFxCorrectionAsync(JournalEntry original, Guid? reversalId, DateOnly? date, Guid? requestId, string? hash, string? reason, CancellationToken token)
    {
        if (!reversalId.HasValue)
        {
            if (date.HasValue || requestId.HasValue || hash is not null || reason is not null || original.Status == JournalEntryStatuses.Reversed)
                throw new OperationalPostingException("FX correction evidence must be assigned atomically through its typed source.");
            return;
        }
        if (original.Status != JournalEntryStatuses.Reversed || original.ReversalJournalEntryId != reversalId || !date.HasValue || date < original.PostingDate ||
            !requestId.HasValue || requestId == Guid.Empty || hash?.Length != 64 || reason?.Length is not (>= 8 and <= 500))
            throw new OperationalPostingException("FX correction requires its dated original/reversal journal links, reason and request evidence.");
        var reversal = await FxJournalAsync(reversalId.Value, token);
        if (reversal.SourceType != JournalEntrySources.Reversal || reversal.SourceId != original.Id || reversal.ReversalOfJournalEntryId != original.Id ||
            reversal.Status != JournalEntryStatuses.Posted || reversal.PostingDate != date || reversal.BranchId != original.BranchId || reversal.CurrencyId != original.CurrencyId)
            throw new OperationalPostingException("The FX source correction does not reconcile to its reversal journal.");
        var source = await FxJournalLinesAsync(original.Id, token); var rows = await FxJournalLinesAsync(reversal.Id, token);
        if (rows.Length != source.Length || reversal.TotalDebit != original.TotalCredit || reversal.TotalCredit != original.TotalDebit ||
            rows.Select((x,i) => new { row = x, source = source[i] }).Any(x => x.row.SourceLineId != x.source.Id || x.row.FinanceAccountId != x.source.FinanceAccountId ||
                x.row.CurrencyId != x.source.CurrencyId || x.row.BusinessPartnerId != x.source.BusinessPartnerId || x.row.BaseDebitAmount != x.source.BaseCreditAmount ||
                x.row.BaseCreditAmount != x.source.BaseDebitAmount || x.row.DebitAmount != x.source.CreditAmount || x.row.CreditAmount != x.source.DebitAmount || x.row.ExchangeRateSnapshot != x.source.ExchangeRateSnapshot))
            throw new OperationalPostingException("The FX reversal must retain the original base amounts and source-line identities.");
    }
}
