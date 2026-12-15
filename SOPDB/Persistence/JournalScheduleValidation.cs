using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidateJournalSchedulesAsync(CancellationToken token)
    {
        async Task<JournalSchedule?> Parent(Guid id) => JournalSchedules.Local.SingleOrDefault(x => x.Id == id) ??
            await JournalSchedules.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        async Task<JournalScheduleLine[]> Lines(Guid id)
        {
            var stored = await JournalScheduleLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.JournalScheduleId == id).ToDictionaryAsync(x => x.Id, token);
            foreach (var tracked in ChangeTracker.Entries<JournalScheduleLine>().Where(x => x.Entity.JournalScheduleId == id && x.State != EntityState.Deleted)) stored[tracked.Entity.Id] = tracked.Entity;
            return stored.Values.Where(x => !x.IsDeleted).OrderBy(x => x.LineNumber).ToArray();
        }
        foreach (var entry in ChangeTracker.Entries<JournalSchedule>().Where(x => x.State != EntityState.Unchanged))
        {
            var row = entry.Entity;
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Journal schedule history must be retired, never deleted.");
            if (row.Id == Guid.Empty || row.FamilyId == Guid.Empty || row.RevisionNo < 1 || string.IsNullOrWhiteSpace(row.Code) || string.IsNullOrWhiteSpace(row.Name) ||
                row.Name.Length > 150 || string.IsNullOrWhiteSpace(row.Description) || row.Description.Length > 500 || row.BranchId == Guid.Empty || row.CurrencyId == Guid.Empty ||
                row.CreatedBy == Guid.Empty || row.UpdatedBy == Guid.Empty || row.CreateRequestId == Guid.Empty || row.CreateRequestHash.Length != 64 ||
                !JournalScheduleKinds.All.Contains(row.Kind) || !JournalScheduleFrequencies.All.Contains(row.Frequency) || !JournalScheduleStatuses.All.Contains(row.Status) ||
                row.StartDate == default || row.StartDate > row.EndDate || row.EndDate.DayNumber - row.StartDate.DayNumber > 36600 ||
                row.Kind == JournalScheduleKinds.Accrual && (row.ReversalOffsetDays is < 1 or > 366 || row.EndDate.DayNumber + row.ReversalOffsetDays > DateOnly.MaxValue.DayNumber) ||
                row.Kind == JournalScheduleKinds.Recurring && row.ReversalOffsetDays != 0 || row.Version < 1 ||
                row.PublishedKey != (row.Status == JournalScheduleStatuses.Published ? Guid.Empty : row.Id))
                throw new InvalidOperationException("Journal schedule definition or publication key is invalid.");
            if (row.Status == JournalScheduleStatuses.Published && (row.PublishedBy is null || row.PublishedAt is null || row.PublishRequestId is null || row.PublishRequestHash?.Length != 64 ||
                row.PublishedSnapshotHash != JournalScheduleSnapshot.Hash(row, await Lines(row.Id))))
                throw new InvalidOperationException("A published journal schedule requires its complete immutable definition snapshot and publisher.");
            if (entry.State != EntityState.Modified) continue;
            foreach (var key in new[] { nameof(JournalSchedule.Id), nameof(JournalSchedule.FamilyId), nameof(JournalSchedule.Code), nameof(JournalSchedule.RevisionNo),
                nameof(JournalSchedule.BranchId), nameof(JournalSchedule.CreatedBy), nameof(JournalSchedule.CreatedAt), nameof(JournalSchedule.CreateRequestId), nameof(JournalSchedule.CreateRequestHash) })
                if (entry.Property(key).IsModified) throw new InvalidOperationException("The journal schedule identity and creation evidence are immutable.");
            var before = entry.OriginalValues.GetValue<string>(nameof(JournalSchedule.Status));
            if (before == JournalScheduleStatuses.Retired || before == JournalScheduleStatuses.Published &&
                (row.Status != JournalScheduleStatuses.Retired || entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not
                    (nameof(JournalSchedule.Status) or nameof(JournalSchedule.PublishedKey) or nameof(JournalSchedule.UpdatedAt) or nameof(JournalSchedule.UpdatedBy) or nameof(JournalSchedule.Version)))))
                throw new InvalidOperationException("Published journal schedules are immutable. Create a new revision to change their definition.");
        }
        foreach (var entry in ChangeTracker.Entries<JournalScheduleLine>().Where(x => x.State != EntityState.Unchanged))
        {
            var row = entry.Entity;
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Draft template lines must be archived, never physically deleted.");
            var parent = await Parent(row.JournalScheduleId);
            if (parent is null || parent.Status != JournalScheduleStatuses.Draft) throw new InvalidOperationException("Only Draft journal schedule lines can be changed.");
            if (row.Id == Guid.Empty || row.LineNumber < 1 || row.FinanceAccountId == Guid.Empty || row.DebitAmount < 0 || row.CreditAmount < 0 ||
                (row.DebitAmount == 0) == (row.CreditAmount == 0) || row.ExchangeRateSnapshot <= 0 || row.Description?.Length > 500 ||
                row.ArchiveKey != (row.IsDeleted ? row.Id : Guid.Empty) || row.IsDeleted && (row.DeletedAt is null || row.DeletedBy is null))
                throw new InvalidOperationException("A template line needs a positive one-sided amount, rate and complete archival evidence.");
            if (entry.State == EntityState.Modified && (entry.OriginalValues.GetValue<bool>(nameof(JournalScheduleLine.IsDeleted)) ||
                entry.Property(x => x.JournalScheduleId).IsModified || entry.Property(x => x.LineNumber).IsModified ||
                row.IsDeleted && entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not
                    (nameof(JournalScheduleLine.IsDeleted) or nameof(JournalScheduleLine.ArchiveKey) or nameof(JournalScheduleLine.DeletedAt) or nameof(JournalScheduleLine.DeletedBy)))))
                throw new InvalidOperationException("Archived template lines and their original values must remain intact.");
        }
        foreach (var entry in ChangeTracker.Entries<JournalScheduleOccurrence>().Where(x => x.State != EntityState.Unchanged))
        {
            var row = entry.Entity;
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Scheduled journal occurrence evidence is retained permanently.");
            var parent = await Parent(row.JournalScheduleId);
            var journal = JournalEntries.Local.SingleOrDefault(x => x.Id == row.JournalEntryId) ?? await JournalEntries.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == row.JournalEntryId, token);
            if (parent is null || journal is null || row.FamilyId != parent.FamilyId || row.Id == Guid.Empty || row.CreatedBy == Guid.Empty ||
                row.GenerateRequestId == Guid.Empty || row.GenerateRequestHash.Length != 64 || row.Version < 1 || row.JournalEntryId == Guid.Empty ||
                !JournalScheduleCalendar.IsDue(parent.StartDate, parent.EndDate, parent.Frequency, row.DueDate) ||
                row.ReversalDueDate != (parent.Kind == JournalScheduleKinds.Accrual ? row.DueDate.AddDays(parent.ReversalOffsetDays) : (DateOnly?)null))
                throw new InvalidOperationException("Scheduled journal occurrence and calendar evidence are invalid.");
            if (entry.State == EntityState.Added && (parent.Status != JournalScheduleStatuses.Published || row.DefinitionSnapshotJson != JournalScheduleSnapshot.Serialize(parent, await Lines(parent.Id)) ||
                journal.Status != JournalEntryStatuses.Draft || journal.CreatedBy != row.CreatedBy || journal.BranchId != parent.BranchId ||
                journal.CurrencyId != parent.CurrencyId || journal.DocumentDate != row.DueDate || journal.PostingDate != row.DueDate ||
                journal.SourceId != row.Id || journal.SourceType != JournalEntrySources.Manual))
                throw new InvalidOperationException("Generation must retain the published definition and create one matching Draft journal.");
            if (entry.State == EntityState.Modified && (entry.OriginalValues.GetValue<Guid?>(nameof(JournalScheduleOccurrence.ReversalRequestId)).HasValue ||
                !row.ReversalRequestId.HasValue || row.ReversalRequestHash?.Length != 64 || journal.Status != JournalEntryStatuses.Reversed || !journal.ReversalJournalEntryId.HasValue ||
                entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not
                    (nameof(JournalScheduleOccurrence.ReversalRequestId) or nameof(JournalScheduleOccurrence.ReversalRequestHash) or nameof(JournalScheduleOccurrence.Version)))))
                throw new InvalidOperationException("Generated journal facts are immutable; only the first linked accrual reversal receipt can be appended.");
        }
    }
}
