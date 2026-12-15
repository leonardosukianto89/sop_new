using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidateBudgetsAsync(CancellationToken token)
    {
        async Task<BudgetVersion?> Budget(Guid id) => BudgetVersions.Local.SingleOrDefault(x => x.Id == id) ?? await BudgetVersions.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        async Task<BudgetLine?> Line(Guid id) => BudgetLines.Local.SingleOrDefault(x => x.Id == id) ?? await BudgetLines.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        async Task<BudgetCommitment?> Commitment(Guid id) => BudgetCommitments.Local.SingleOrDefault(x => x.Id == id) ?? await BudgetCommitments.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        async Task<JournalEntry?> Journal(Guid id) => JournalEntries.Local.SingleOrDefault(x => x.Id == id) ?? await JournalEntries.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        foreach (var entry in ChangeTracker.Entries<BudgetVersion>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var b = entry.Entity;
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Budget revisions retain their history and cannot be deleted.");
            if (b.Status is not (BudgetStatuses.Draft or BudgetStatuses.Published or BudgetStatuses.Retired) || b.ControlMode is not (BudgetControlModes.Hard or BudgetControlModes.Warn) ||
                b.CreatedBy == Guid.Empty || b.UpdatedBy == Guid.Empty || b.CreateRequestId == Guid.Empty || b.CreateRequestHash.Length != 64 || b.RevisionNo < 1 || b.Version < 1 ||
                b.PublishedKey != (b.Status == BudgetStatuses.Published ? Guid.Empty : b.Id) || string.IsNullOrWhiteSpace(b.Code) || string.IsNullOrWhiteSpace(b.Name)) throw new InvalidOperationException("Budget identity, control mode and publication metadata are invalid.");
            if (entry.State == EntityState.Added && b.Status != BudgetStatuses.Draft) throw new InvalidOperationException("Create a Draft budget before publishing its definition.");
            if (entry.State == EntityState.Modified && entry.OriginalValues.GetValue<string>(nameof(BudgetVersion.Status)) != BudgetStatuses.Draft &&
                entry.Properties.Any(p => p.IsModified && p.Metadata.Name is not (nameof(BudgetVersion.Status) or nameof(BudgetVersion.PublishedKey) or nameof(BudgetVersion.Version) or nameof(BudgetVersion.UpdatedAt) or nameof(BudgetVersion.UpdatedBy))))
                throw new InvalidOperationException("Published budget definitions are immutable. Create a new revision.");
            if (entry.State == EntityState.Modified && entry.Properties.Any(p => p.IsModified && p.Metadata.Name is nameof(BudgetVersion.Id) or nameof(BudgetVersion.FamilyId) or nameof(BudgetVersion.Code) or nameof(BudgetVersion.RevisionNo) or nameof(BudgetVersion.BranchId) or nameof(BudgetVersion.FiscalYearId) or nameof(BudgetVersion.CurrencyId) or nameof(BudgetVersion.CreatedBy) or nameof(BudgetVersion.CreatedAt) or nameof(BudgetVersion.CreateRequestId) or nameof(BudgetVersion.CreateRequestHash)))
                throw new InvalidOperationException("Budget identity and creation evidence are immutable.");
            if (b.Status == BudgetStatuses.Published)
            {
                var saved = await BudgetLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.BudgetVersionId == b.Id).ToArrayAsync(token);
                if (saved.Length == 0 || b.PublishRequestId is null || b.PublishRequestId == Guid.Empty || b.PublishRequestHash?.Length != 64 || b.PublishedBy is null || b.PublishedAt is null || BudgetService.DefinitionHash(b, saved) != b.PublishedSnapshotHash)
                    throw new InvalidOperationException("Publishing requires a complete immutable budget definition and its actor/request evidence.");
            }
        }
        foreach (var entry in ChangeTracker.Entries<BudgetLine>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var line = entry.Entity; var b = await Budget(line.BudgetVersionId);
            if (entry.State != EntityState.Added || b?.Status != BudgetStatuses.Draft || line.DepartmentKey != (line.DepartmentId ?? Guid.Empty) || line.LineNumber < 1 || !BudgetService.Money(line.PlannedAmount, false))
                throw new InvalidOperationException("Budget lines are immutable and can only be added to a Draft definition.");
        }
        foreach (var entry in ChangeTracker.Entries<BudgetCommitment>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var c = entry.Entity;
            if (entry.State == EntityState.Deleted || entry.State == EntityState.Modified && entry.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(BudgetCommitment.Version)))
                throw new InvalidOperationException("Commitment source facts are immutable; append a release or posting event.");
            if (entry.State == EntityState.Added)
            {
                var line = await Line(c.BudgetLineId); var b = line is null ? null : await Budget(line.BudgetVersionId);
                if (b?.Status != BudgetStatuses.Published || !BudgetService.Money(c.Amount) || c.RequestId == Guid.Empty || c.RequestHash.Length != 64 || c.CreatedBy == Guid.Empty || c.ReservationDate == default || string.IsNullOrWhiteSpace(c.Purpose))
                    throw new InvalidOperationException("A commitment requires a published budget, positive amount and immutable reservation evidence.");
                var reserved = ChangeTracker.Entries<BudgetCommitmentEvent>().Where(e => e.State == EntityState.Added && e.Entity.BudgetCommitmentId == c.Id && e.Entity.Kind == BudgetEventKinds.Reserved).Select(e => e.Entity).SingleOrDefault();
                if (reserved is null || reserved.ReservedDelta != c.Amount || reserved.EffectiveDate != c.ReservationDate || reserved.RequestId != c.RequestId || reserved.RequestHash != c.RequestHash)
                    throw new InvalidOperationException("The commitment and its initial dated reservation must be saved atomically.");
            }
        }
        foreach (var entry in ChangeTracker.Entries<BudgetJournalApplication>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var app = entry.Entity; var commitment = await Commitment(app.BudgetCommitmentId); var journal = await Journal(app.JournalEntryId);
            if (entry.State != EntityState.Added || commitment is null || !BudgetService.Money(app.Amount) || app.RequestId == Guid.Empty || app.RequestHash.Length != 64 || app.CreatedBy == Guid.Empty ||
                journal is null || journal.Status != JournalEntryStatuses.Draft || journal.SourceType != JournalEntrySources.Manual || journal.SourceId != app.Id || journal.CreatedBy != app.CreatedBy)
                throw new InvalidOperationException("A commitment application is immutable and must originate from its linked Draft journal.");
        }
        var changedEvents = ChangeTracker.Entries<BudgetCommitmentEvent>().Where(x => x.State != EntityState.Unchanged).ToArray();
        foreach (var entry in changedEvents)
        {
            var e = entry.Entity; var c = await Commitment(e.BudgetCommitmentId);
            if (entry.State != EntityState.Added || c is null || e.RequestId == Guid.Empty || e.RequestHash.Length != 64 || e.CreatedBy == Guid.Empty || e.EffectiveDate < c.ReservationDate || string.IsNullOrWhiteSpace(e.Reason) ||
                e.Kind is not (BudgetEventKinds.Reserved or BudgetEventKinds.Consumed or BudgetEventKinds.Released or BudgetEventKinds.Restored) || !BudgetService.Money(Math.Abs(e.ReservedDelta)) ||
                (e.Kind is BudgetEventKinds.Reserved or BudgetEventKinds.Restored) != (e.ReservedDelta > 0))
                throw new InvalidOperationException("Budget commitment history is append-only and must retain valid dated signed amounts and actors.");
            if (e.Kind is BudgetEventKinds.Consumed or BudgetEventKinds.Restored)
            {
                var app = BudgetJournalApplications.Local.SingleOrDefault(x => x.Id == e.BudgetApplicationId) ?? await BudgetJournalApplications.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == e.BudgetApplicationId, token);
                var journal = e.JournalEntryId.HasValue ? await Journal(e.JournalEntryId.Value) : null;
                if (app is null || app.BudgetCommitmentId != c.Id || Math.Abs(e.ReservedDelta) != app.Amount || journal is null || journal.Status != JournalEntryStatuses.Posted || journal.PostingDate != e.EffectiveDate ||
                    (e.Kind == BudgetEventKinds.Consumed ? journal.Id != app.JournalEntryId : journal.ReversalOfJournalEntryId != app.JournalEntryId))
                    throw new InvalidOperationException("Consuming or restoring a commitment requires its matching posted journal in the same transaction.");
            }
            else if (e.BudgetApplicationId.HasValue || e.JournalEntryId.HasValue) throw new InvalidOperationException("Reservation and release events cannot impersonate financial postings.");
        }
        foreach (var id in changedEvents.Select(x => x.Entity.BudgetCommitmentId).Distinct())
        {
            var c = (await Commitment(id))!;
            var history = await BudgetCommitmentEvents.IgnoreQueryFilters().AsNoTracking().Where(x => x.BudgetCommitmentId == id).ToArrayAsync(token);
            var combined = history.Concat(changedEvents.Where(x => x.State == EntityState.Added && x.Entity.BudgetCommitmentId == id).Select(x => x.Entity)).ToArray();
            var total = 0m;
            foreach (var day in combined.GroupBy(x => x.EffectiveDate).OrderBy(x => x.Key))
            {
                total += day.Sum(x => x.ReservedDelta);
                if (total < 0 || total > c.Amount) throw new InvalidOperationException("Dated commitment history cannot release more than reserved or restore more than its original amount.");
            }
        }
        foreach (var entry in ChangeTracker.Entries<BudgetPostingCheck>().Where(x => x.State != EntityState.Unchanged).ToArray())
        {
            var check = entry.Entity; var journal = await Journal(check.JournalEntryId);
            if (entry.State != EntityState.Added || journal?.Status != JournalEntryStatuses.Posted || journal.PostingDate != check.PostingDate || check.CreatedBy == Guid.Empty ||
                check.AvailableAfter != check.Planned - check.ActualAfter - check.ReservedAfter || check.Exceeded != (check.AvailableAfter < 0) || check.Exceeded && check.ControlMode != BudgetControlModes.Warn)
                throw new InvalidOperationException("Budget posting checks are immutable and must reconcile to their posted journal.");
        }
    }
}
