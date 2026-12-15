using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

/// <summary>Runs inside the posting transaction for manual and operational journals.</summary>
public sealed class BudgetPostingProcessor(ApplicationDbContext db)
{
    public async Task ApplyAsync(CancellationToken token)
    {
        var postings = db.ChangeTracker.Entries<JournalEntry>().Where(e => e.Entity.Status == JournalEntryStatuses.Posted &&
            (e.State == EntityState.Added || e.State == EntityState.Modified && e.OriginalValues.GetValue<string>(nameof(JournalEntry.Status)) is not (JournalEntryStatuses.Posted or JournalEntryStatuses.Reversed)))
            .Select(e => e.Entity).OrderBy(x => x.PostingDate).ThenBy(x => x.Id).ToArray();
        if (postings.Length == 0) return;
        var processed = new List<(JournalEntry Journal, JournalEntryLine[] Lines)>();
        foreach (var journal in postings)
        {
            var app = await db.BudgetJournalApplications.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.JournalEntryId == (journal.ReversalOfJournalEntryId ?? journal.Id), token);
            var versions = await db.BudgetVersions.IgnoreQueryFilters().Where(x => x.BranchId == journal.BranchId && x.Status == BudgetStatuses.Published).ToArrayAsync(token);
            if (versions.Length == 0 && app is null) { processed.Add((journal, await LinesAsync(journal.Id, token))); continue; }
            if (db.Database.IsRelational() && db.Database.CurrentTransaction is null)
                throw new OperationalPostingException("Budget-controlled journals must be posted through the atomic domain service.");
            var lines = await LinesAsync(journal.Id, token);
            BudgetLine? appliedLine = null; BudgetCommitment? commitment = null;
            if (app is not null)
            {
                commitment = await db.BudgetCommitments.IgnoreQueryFilters().SingleAsync(x => x.Id == app.BudgetCommitmentId, token);
                appliedLine = await BudgetService.LockLineAsync(db, commitment.BudgetLineId, token, true)
                    ?? throw new OperationalPostingException("The commitment's original budget line is unavailable.");
                var version = await db.BudgetVersions.IgnoreQueryFilters().SingleAsync(x => x.Id == appliedLine.BudgetVersionId, token);
                if (journal.BranchId != version.BranchId || journal.CurrencyId != version.CurrencyId || journal.PostingDate < commitment.ReservationDate)
                    throw new OperationalPostingException("The commitment journal branch, base currency and posting date must still match its source.");
                var period = await db.FiscalPeriods.IgnoreQueryFilters().SingleAsync(x => x.Id == appliedLine.FiscalPeriodId, token);
                if (journal.PostingDate < period.StartDate || journal.PostingDate > period.EndDate)
                    throw new OperationalPostingException("Post or reverse this commitment inside its budget period. Use a new spending commitment for a different period.");
                var amount = lines.Where(l => Matches(l, appliedLine)).Sum(l => l.BaseDebitAmount - l.BaseCreditAmount);
                var reversal = journal.ReversalOfJournalEntryId.HasValue;
                if (reversal && version.Status != BudgetStatuses.Published && !appliedLine.DepartmentId.HasValue)
                {
                    var replacements = await db.BudgetLines.IgnoreQueryFilters().Where(l => l.FiscalPeriodId == appliedLine.FiscalPeriodId && l.FinanceAccountId == appliedLine.FinanceAccountId &&
                        db.BudgetVersions.IgnoreQueryFilters().Any(v => v.Id == l.BudgetVersionId && v.BranchId == journal.BranchId && v.Status == BudgetStatuses.Published)).ToArrayAsync(token);
                    if (replacements.Length > 0 && replacements.All(l => l.DepartmentId.HasValue))
                        throw new OperationalPostingException("This reversal restores a whole-branch commitment. Publish a whole-branch replacement line for the same account and period before reversing it.");
                }
                if (amount != (reversal ? -app.Amount : app.Amount))
                    throw new OperationalPostingException("The expense journal no longer matches its commitment amount and department. Restore the source values or cancel the Draft.");
                var kind = reversal ? BudgetEventKinds.Restored : BudgetEventKinds.Consumed;
                if (await db.BudgetCommitmentEvents.IgnoreQueryFilters().AnyAsync(x => x.BudgetApplicationId == app.Id && x.Kind == kind, token))
                    throw new OperationalPostingException("This commitment posting has already been applied.");
                var latest = await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(x => x.BudgetCommitmentId == commitment.Id).MaxAsync(x => x.EffectiveDate, token);
                if (journal.PostingDate < latest) throw new OperationalPostingException("Use a posting date on or after the commitment's latest event.");
                if (reversal && !await db.BudgetCommitmentEvents.IgnoreQueryFilters().AnyAsync(x => x.BudgetApplicationId == app.Id && x.Kind == BudgetEventKinds.Consumed, token))
                    throw new OperationalPostingException("A commitment must be consumed before its journal can restore the reservation.");
                if (!reversal)
                {
                    if (version.Status != BudgetStatuses.Published) throw new OperationalPostingException("This commitment's budget version is no longer published.");
                    var held = await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(x => x.BudgetCommitmentId == commitment.Id).SumAsync(x => (decimal?)x.ReservedDelta, token) ?? 0;
                    var otherDrafts = await db.BudgetJournalApplications.IgnoreQueryFilters().Where(a => a.BudgetCommitmentId == commitment.Id && a.Id != app.Id &&
                        db.JournalEntries.IgnoreQueryFilters().Any(j => j.Id == a.JournalEntryId && (j.Status == JournalEntryStatuses.Draft || j.Status == JournalEntryStatuses.PendingApproval || j.Status == JournalEntryStatuses.Approved)))
                        .SumAsync(x => (decimal?)x.Amount, token) ?? 0;
                    if (held < app.Amount + otherDrafts) throw new OperationalPostingException("The commitment no longer has enough reserved funds for this journal and its other Drafts.");
                }
                var actor = journal.PostedBy ?? journal.CreatedBy;
                db.BudgetCommitmentEvents.Add(new BudgetCommitmentEvent { BudgetCommitmentId = commitment.Id, BudgetApplicationId = app.Id,
                    JournalEntryId = journal.Id, Kind = kind, EffectiveDate = journal.PostingDate, ReservedDelta = reversal ? app.Amount : -app.Amount,
                    RequestId = journal.Id, RequestHash = BudgetService.Hash(new { journal.Id, Application = app.Id, Kind = kind, app.Amount, journal.PostingDate }),
                    Reason = (reversal ? "Reversal restored reservation: " : "Posting consumed reservation: ") + journal.Number, CreatedBy = actor });
                commitment.Version++;
            }
            var versionIds = versions.Select(x => x.Id).ToArray();
            var candidates = await (from b in db.BudgetLines.IgnoreQueryFilters() join p in db.FiscalPeriods.IgnoreQueryFilters() on b.FiscalPeriodId equals p.Id
                where versionIds.Contains(b.BudgetVersionId) && p.StartDate <= journal.PostingDate && p.EndDate >= journal.PostingDate orderby b.Id select b).ToArrayAsync(token);
            foreach (var candidate in candidates)
            {
                if (!lines.Any(l => Matches(l, candidate))) continue;
                var line = (await BudgetService.LockLineAsync(db, candidate.Id, token, true))!;
                var period = await db.FiscalPeriods.IgnoreQueryFilters().SingleAsync(x => x.Id == line.FiscalPeriodId, token);
                var version = versions.Single(x => x.Id == line.BudgetVersionId);
                // Strict chronological insertion preserves intermediate as-of capacity.
                if (await db.BudgetCommitmentEvents.IgnoreQueryFilters().AnyAsync(e => e.EffectiveDate > journal.PostingDate && db.BudgetCommitments.IgnoreQueryFilters().Any(c => c.Id == e.BudgetCommitmentId && c.BudgetLineId == line.Id), token) ||
                    await (from l in db.JournalEntryLines.IgnoreQueryFilters() join j in db.JournalEntries.IgnoreQueryFilters() on l.JournalEntryId equals j.Id
                        where j.BranchId == journal.BranchId && j.PostingDate > journal.PostingDate && j.PostingDate <= period.EndDate &&
                            (j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed) && l.FinanceAccountId == line.FinanceAccountId && (!line.DepartmentId.HasValue || l.DepartmentId == line.DepartmentId)
                        select l.Id).AnyAsync(token)) throw new OperationalPostingException("Use a posting date on or after the latest budget event or actual movement for this account and period.");
                var actual = await BudgetService.ActualAsync(db, journal.BranchId, line, period.StartDate, period.EndDate, token);
                actual += processed.Where(x => x.Journal.BranchId == journal.BranchId && x.Journal.PostingDate >= period.StartDate && x.Journal.PostingDate <= period.EndDate)
                    .Sum(x => x.Lines.Where(l => Matches(l, line)).Sum(l => l.BaseDebitAmount - l.BaseCreditAmount));
                actual += lines.Where(l => Matches(l, line)).Sum(l => l.BaseDebitAmount - l.BaseCreditAmount);
                var reserved = await BudgetService.ReservedAsync(db, line.Id, DateOnly.MaxValue, token, includeOtherVersions: true);
                var reservationLineIds = await BudgetService.ReservationLineIdsAsync(db, line.Id, true, token);
                var commitmentIds = await db.BudgetCommitments.IgnoreQueryFilters().Where(x => reservationLineIds.Contains(x.BudgetLineId)).Select(x => x.Id).ToArrayAsync(token);
                reserved += db.ChangeTracker.Entries<BudgetCommitmentEvent>().Where(x => x.State == EntityState.Added && commitmentIds.Contains(x.Entity.BudgetCommitmentId)).Sum(x => x.Entity.ReservedDelta);
                var available = line.PlannedAmount - actual - reserved;
                if (available < 0 && version.ControlMode == BudgetControlModes.Hard)
                    throw new OperationalPostingException("Insufficient budget for this posting. Reduce the expense, release unused commitments or ask an administrator to publish a revised budget.");
                db.BudgetPostingChecks.Add(new BudgetPostingCheck { BudgetLineId = line.Id, JournalEntryId = journal.Id, PostingDate = journal.PostingDate,
                    Planned = line.PlannedAmount, ActualAfter = actual, ReservedAfter = reserved, AvailableAfter = available, Exceeded = available < 0,
                    ControlMode = version.ControlMode, CreatedBy = journal.PostedBy ?? journal.CreatedBy });
            }
            processed.Add((journal, lines));
        }
    }

    private static bool Matches(JournalEntryLine line, BudgetLine budget) => line.FinanceAccountId == budget.FinanceAccountId && (!budget.DepartmentId.HasValue || line.DepartmentId == budget.DepartmentId);
    private async Task<JournalEntryLine[]> LinesAsync(Guid id, CancellationToken token)
    {
        var persisted = await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.JournalEntryId == id).ToArrayAsync(token);
        var changed = db.ChangeTracker.Entries<JournalEntryLine>().Where(x => x.Entity.JournalEntryId == id && x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        var changedIds = changed.Select(x => x.Entity.Id).ToHashSet();
        return persisted.Where(x => !changedIds.Contains(x.Id)).Concat(changed.Where(x => x.State != EntityState.Deleted).Select(x => x.Entity)).ToArray();
    }
}
