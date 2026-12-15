using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed partial class JournalScheduleService(ApplicationDbContext db, IPermissionChecker permissions,
    IGeneralJournalService journals, TransactionNumberService numbers, AuditService audit) : IJournalScheduleService
{
    public async Task<JournalScheduleResult> CreateAsync(CreateJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, true, token);
        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, user, PermissionResources.GeneralJournal, token);
        if (entryBranch == Guid.Empty)
            return JournalScheduleResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };
        var actor = Actor(user); var hash = Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return JournalScheduleResult.Failure("A template request identifier is required.");
        var replay = await db.JournalSchedules.SingleOrDefaultAsync(x => x.CreateRequestId == command.RequestId, token);
        if (replay is not null) return replay.CreateRequestHash == hash ? JournalScheduleResult.Success(replay.Id) : JournalScheduleResult.Failure("This template request was already used with different values.");
        JournalSchedule? previous = null;
        if (command.PreviousRevisionId.HasValue)
        {
            previous = await db.JournalSchedules.SingleOrDefaultAsync(x => x.Id == command.PreviousRevisionId, token);
            if (previous is null || previous.BranchId != command.BranchId || previous.Status == JournalScheduleStatuses.Draft)
                return JournalScheduleResult.Failure("Select an accessible published or retired revision in the same branch.");
        }
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Create, command.BranchId, ownerId: actor, token: token))
            return JournalScheduleResult.Failure("The template branch is outside your create scope.");
        var error = await ValidateDefinitionAsync(command.BranchId, command.CurrencyId, command.Name, command.Kind,
            command.Frequency, command.StartDate, command.EndDate, command.ReversalOffsetDays, command.Description, command.Lines, token);
        if (error is not null) return JournalScheduleResult.Failure(error);
        var schedule = new JournalSchedule
        {
            BranchId = command.BranchId, CurrencyId = command.CurrencyId, Name = command.Name.Trim(), Kind = command.Kind,
            Frequency = command.Frequency, StartDate = command.StartDate, EndDate = command.EndDate,
            ReversalOffsetDays = command.Kind == JournalScheduleKinds.Accrual ? command.ReversalOffsetDays : 0,
            Description = command.Description.Trim(), CreateRequestId = command.RequestId, CreateRequestHash = hash,
            CreatedBy = actor, UpdatedBy = actor,
            Code = previous?.Code ?? await numbers.NextAsync("JOURNAL_SCHEDULE", "JST", 5),
            FamilyId = previous?.FamilyId ?? Guid.Empty,
            RevisionNo = previous is null ? 1 : await db.JournalSchedules.IgnoreQueryFilters().Where(x => x.FamilyId == previous.FamilyId).MaxAsync(x => x.RevisionNo, token) + 1
        };
        if (schedule.FamilyId == Guid.Empty) schedule.FamilyId = schedule.Id;
        schedule.PublishedKey = schedule.Id;
        db.JournalSchedules.Add(schedule); AddLines(schedule.Id, command.Lines);
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "CREATE_JOURNAL_SCHEDULE", PermissionResources.GeneralJournal, schedule.Id.ToString(),
            "Created journal schedule " + schedule.Code, after: await SnapshotAsync(schedule, token), cancellationToken: token);
        return JournalScheduleResult.Success(schedule.Id);
    }

    public async Task<JournalScheduleResult> UpdateAsync(UpdateJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token);
        var schedule = await LockAsync(command.JournalScheduleId, token);
        if (schedule is null || schedule.Status != JournalScheduleStatuses.Draft || schedule.Version != command.BaseVersion)
            return JournalScheduleResult.Failure("Only the latest Draft template can be edited.");
        var error = await ValidateDefinitionAsync(schedule.BranchId, command.CurrencyId, command.Name, command.Kind,
            command.Frequency, command.StartDate, command.EndDate, command.ReversalOffsetDays, command.Description, command.Lines, token);
        if (error is not null) return JournalScheduleResult.Failure(error);
        var before = await SnapshotAsync(schedule, token); var actor = Actor(user);
        foreach (var line in await db.JournalScheduleLines.Where(x => x.JournalScheduleId == schedule.Id && !x.IsDeleted).ToArrayAsync(token))
        { line.IsDeleted = true; line.ArchiveKey = line.Id; line.DeletedAt = DateTime.UtcNow; line.DeletedBy = actor; }
        await db.SaveChangesAsync(token);
        schedule.CurrencyId = command.CurrencyId; schedule.Name = command.Name.Trim(); schedule.Kind = command.Kind;
        schedule.Frequency = command.Frequency; schedule.StartDate = command.StartDate; schedule.EndDate = command.EndDate;
        schedule.ReversalOffsetDays = command.Kind == JournalScheduleKinds.Accrual ? command.ReversalOffsetDays : 0;
        schedule.Description = command.Description.Trim(); schedule.UpdatedAt = DateTime.UtcNow; schedule.UpdatedBy = actor; schedule.Version++;
        AddLines(schedule.Id, command.Lines);
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "UPDATE_JOURNAL_SCHEDULE", PermissionResources.GeneralJournal, schedule.Id.ToString(),
            "Updated Draft journal schedule " + schedule.Code, before, await SnapshotAsync(schedule, token), cancellationToken: token);
        return JournalScheduleResult.Success(schedule.Id);
    }

    public async Task<JournalScheduleResult> PublishAsync(PublishJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token);
        var actor = Actor(user); var hash = Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return JournalScheduleResult.Failure("A publish request identifier is required.");
        var replay = await db.JournalSchedules.SingleOrDefaultAsync(x => x.PublishRequestId == command.RequestId, token);
        if (replay is not null) return replay.PublishRequestHash == hash ? JournalScheduleResult.Success(replay.Id) : JournalScheduleResult.Failure("This publish request was already used with different values.");
        var schedule = await LockAsync(command.JournalScheduleId, token);
        if (schedule is null || schedule.Status != JournalScheduleStatuses.Draft || schedule.Version != command.BaseVersion)
            return JournalScheduleResult.Failure("Only the latest Draft template can be published.");
        var lines = await LinesAsync(schedule.Id, token);
        var error = await ValidateDefinitionAsync(schedule.BranchId, schedule.CurrencyId, schedule.Name, schedule.Kind,
            schedule.Frequency, schedule.StartDate, schedule.EndDate, schedule.ReversalOffsetDays, schedule.Description, Inputs(lines), token);
        if (error is not null) return JournalScheduleResult.Failure(error);
        var before = await SnapshotAsync(schedule, token);
        var older = await db.JournalSchedules.IgnoreQueryFilters().Where(x => x.FamilyId == schedule.FamilyId && x.Status == JournalScheduleStatuses.Published).ToArrayAsync(token);
        foreach (var old in older)
        {
            if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Edit, old.BranchId, ownerId: old.CreatedBy, token: token))
                return JournalScheduleResult.Failure("An existing published revision is outside your edit scope.");
            old.Status = JournalScheduleStatuses.Retired; old.PublishedKey = old.Id; old.UpdatedAt = DateTime.UtcNow; old.UpdatedBy = actor; old.Version++;
        }
        // Flush retired keys first so both providers can enforce the one-published-version index.
        if (older.Length != 0) await db.SaveChangesAsync(token);
        schedule.Status = JournalScheduleStatuses.Published; schedule.PublishedKey = Guid.Empty;
        schedule.PublishedSnapshotHash = Hash(Definition(schedule, lines)); schedule.PublishRequestId = command.RequestId; schedule.PublishRequestHash = hash;
        schedule.PublishedAt = schedule.UpdatedAt = DateTime.UtcNow; schedule.PublishedBy = schedule.UpdatedBy = actor; schedule.Version++;
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "PUBLISH_JOURNAL_SCHEDULE", PermissionResources.GeneralJournal, schedule.Id.ToString(),
            "Published journal schedule " + schedule.Code + " revision " + schedule.RevisionNo, before, await SnapshotAsync(schedule, token), cancellationToken: token);
        return JournalScheduleResult.Success(schedule.Id);
    }

    public async Task<JournalScheduleResult> GenerateAsync(GenerateScheduledJournalCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, false, token);
        var actor = Actor(user); var hash = Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return JournalScheduleResult.Failure("A generation request identifier is required.");
        var replay = await db.JournalScheduleOccurrences.SingleOrDefaultAsync(x => x.GenerateRequestId == command.RequestId, token);
        if (replay is not null) return replay.GenerateRequestHash == hash ? JournalScheduleResult.Success(replay.Id, replay.JournalEntryId) : JournalScheduleResult.Failure("This generation request was already used with different values.");
        var schedule = await LockAsync(command.JournalScheduleId, token);
        if (schedule is null || schedule.Status != JournalScheduleStatuses.Published || schedule.Version != command.BaseVersion)
            return JournalScheduleResult.Failure("Generate from the current published template version.");
        if (!JournalScheduleCalendar.IsDue(schedule.StartDate, schedule.EndDate, schedule.Frequency, command.DueDate))
            return JournalScheduleResult.Failure("The selected date is not an occurrence in this template calendar.");
        if (command.DueDate > await BusinessDateClock.TodayAsync(db, schedule.BranchId, token))
            return JournalScheduleResult.Failure("A future occurrence can be previewed but cannot be generated yet.");
        var existing = await db.JournalScheduleOccurrences.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.FamilyId == schedule.FamilyId && x.DueDate == command.DueDate, token);
        if (existing is not null)
            return await db.JournalScheduleOccurrences.AnyAsync(x => x.Id == existing.Id, token)
                ? JournalScheduleResult.Success(existing.Id, existing.JournalEntryId)
                : JournalScheduleResult.Failure("This occurrence was already generated outside your document scope.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Create, schedule.BranchId, ownerId: actor, token: token))
            return JournalScheduleResult.Failure("The occurrence branch is outside your create scope.");
        var lines = await LinesAsync(schedule.Id, token);
        if (Hash(Definition(schedule, lines)) != schedule.PublishedSnapshotHash)
            return JournalScheduleResult.Failure("The published definition no longer matches its immutable snapshot.");
        var result = await journals.CreateAsync(new(schedule.BranchId, command.DueDate, command.DueDate, schedule.CurrencyId,
            schedule.Code + "/" + command.DueDate.ToString("yyyy-MM-dd"), schedule.Description, "schedule:" + schedule.FamilyId.ToString("N") + ":" + command.DueDate.ToString("yyyyMMdd")), user, token);
        if (!result.Succeeded) return JournalScheduleResult.Failure(string.Join(" ", result.Errors ?? []));
        foreach (var line in lines)
        {
            var added = await journals.AddLineAsync(new(result.Id!.Value, line.FinanceAccountId, line.DepartmentId, null, null,
                schedule.CurrencyId, line.DebitAmount, line.CreditAmount, line.ExchangeRateSnapshot, line.Description), user, token);
            if (!added.Succeeded) return JournalScheduleResult.Failure(string.Join(" ", added.Errors ?? []));
        }
        var occurrence = new JournalScheduleOccurrence
        {
            JournalScheduleId = schedule.Id, FamilyId = schedule.FamilyId, DueDate = command.DueDate,
            ReversalDueDate = schedule.Kind == JournalScheduleKinds.Accrual ? command.DueDate.AddDays(schedule.ReversalOffsetDays) : null,
            JournalEntryId = result.Id!.Value, DefinitionSnapshotJson = Serialize(Definition(schedule, lines)),
            GenerateRequestId = command.RequestId, GenerateRequestHash = hash, CreatedBy = actor
        };
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == result.Id, token);
        journal.SourceId = occurrence.Id; journal.SourceNumber = schedule.Code + "/r" + schedule.RevisionNo;
        db.JournalScheduleOccurrences.Add(occurrence); await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "GENERATE_SCHEDULED_JOURNAL", PermissionResources.GeneralJournal, occurrence.Id.ToString(),
            "Generated Draft " + journal.Number + " from " + journal.SourceNumber, after: new { occurrence.Id, occurrence.DueDate, occurrence.ReversalDueDate, occurrence.JournalEntryId, schedule.PublishedSnapshotHash }, cancellationToken: token);
        return JournalScheduleResult.Success(occurrence.Id, journal.Id);
    }

    public async Task<JournalScheduleResult> ReverseAccrualAsync(ReverseScheduledAccrualCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Reverse, false, token);
        var actor = Actor(user); var hash = Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length < 8)
            return JournalScheduleResult.Failure("An accrual reversal requires a request identifier and a reason of at least eight characters.");
        var occurrence = await OccurrenceForUpdateAsync(command.OccurrenceId, token);
        if (occurrence is null) return JournalScheduleResult.Failure("The scheduled occurrence is unavailable.");
        var original = await db.JournalEntries.SingleAsync(x => x.Id == occurrence.JournalEntryId, token);
        if (occurrence.ReversalRequestId == command.RequestId)
            return occurrence.ReversalRequestHash == hash && original.ReversalJournalEntryId.HasValue ? JournalScheduleResult.Success(occurrence.Id, original.ReversalJournalEntryId) : JournalScheduleResult.Failure("This reversal request was already used with different values.");
        if (occurrence.Version != command.BaseVersion || !occurrence.ReversalDueDate.HasValue || original.Status != JournalEntryStatuses.Posted)
            return JournalScheduleResult.Failure("Reverse the latest posted accrual occurrence on its scheduled reversal date.");
        var reversalDate = command.ReversalDate ?? occurrence.ReversalDueDate.Value;
        if (reversalDate < occurrence.ReversalDueDate || reversalDate > await BusinessDateClock.TodayAsync(db, original.BranchId, token))
            return JournalScheduleResult.Failure("The scheduled accrual reversal date has not arrived.");
        var result = await journals.ReverseAsync(new(original.Id, original.Version, reversalDate, command.Reason.Trim()), user, token);
        if (!result.Succeeded) return JournalScheduleResult.Failure(string.Join(" ", result.Errors ?? []));
        occurrence.ReversalRequestId = command.RequestId; occurrence.ReversalRequestHash = hash; occurrence.Version++;
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "REVERSE_SCHEDULED_ACCRUAL", PermissionResources.GeneralJournal, occurrence.Id.ToString(),
            "Reversed scheduled accrual " + original.Number, after: new { occurrence.Id, occurrence.ReversalDueDate, ActualReversalDate = reversalDate, ReversalJournalId = result.Id }, cancellationToken: token);
        return JournalScheduleResult.Success(occurrence.Id, result.Id);
    }

    public async Task<JournalScheduleResult> RetireAsync(RetireJournalScheduleCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token);
        var schedule = await LockAsync(command.JournalScheduleId, token);
        if (schedule is null || schedule.Version != command.BaseVersion || schedule.Status == JournalScheduleStatuses.Retired)
            return JournalScheduleResult.Failure("Reload the active template before retiring it.");
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length < 8)
            return JournalScheduleResult.Failure("Give a retirement reason of at least eight characters.");
        var before = await SnapshotAsync(schedule, token);
        schedule.Status = JournalScheduleStatuses.Retired; schedule.PublishedKey = schedule.Id;
        schedule.UpdatedAt = DateTime.UtcNow; schedule.UpdatedBy = Actor(user); schedule.Version++;
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "RETIRE_JOURNAL_SCHEDULE", PermissionResources.GeneralJournal, schedule.Id.ToString(),
            command.Reason.Trim(), before, await SnapshotAsync(schedule, token), cancellationToken: token);
        return JournalScheduleResult.Success(schedule.Id);
    }
}
