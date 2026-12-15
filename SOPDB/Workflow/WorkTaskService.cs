using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Workflow;

public sealed partial class WorkTaskService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService) : IWorkTaskService
{
    public async Task<TaskCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateTaskCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Task,
                PermissionActions.Create))
        {
            return Failure("Permission Create Task diperlukan.");
        }
        if (string.IsNullOrWhiteSpace(command.Title) ||
            command.Title.Trim().Length > 250)
        {
            return Failure("Judul task wajib diisi dan maksimum 250 karakter.");
        }
        if (!TaskSourceTypesValid(command.SourceType) ||
            !TaskPriorities.All.Contains(command.Priority))
        {
            return Failure("Source type atau priority task tidak valid.");
        }
        if (command.SourceType != TaskSourceTypes.Manual &&
            (!command.EntityId.HasValue ||
             string.IsNullOrWhiteSpace(command.Resource)))
        {
            return Failure("Task otomatis wajib memiliki resource dan entity source.");
        }
        try
        {
            var zone = await BusinessDateClock.CompanyTimezoneAsync(db, cancellationToken);
            command = command with
            {
                StartAt = command.StartAt.HasValue ? BusinessDateClock.ToUtc(command.StartAt.Value, zone) : null,
                DueAt = command.DueAt.HasValue ? BusinessDateClock.ToUtc(command.DueAt.Value, zone) : null,
                Checklist = command.Checklist.Select(x => x with { DueAt = x.DueAt.HasValue ? BusinessDateClock.ToUtc(x.DueAt.Value, zone) : null }).ToArray()
            };
        }
        catch (InvalidOperationException exception) { return Failure(exception.Message); }
        if (command.DueAt.HasValue &&
            command.StartAt.HasValue &&
            command.DueAt < command.StartAt)
        {
            return Failure("Due date tidak boleh sebelum start date.");
        }
        if (command.Checklist.Any(x =>
                string.IsNullOrWhiteSpace(x.Title) ||
                x.Title.Trim().Length > 500))
        {
            return Failure(
                "Judul checklist wajib diisi dan maksimum 500 karakter.");
        }

        var requestedGroupIds = command.AssignmentGroupIds.Distinct().ToList();
        var activeGroupIds = await db.AssignmentGroups.AsNoTracking()
            .Where(x =>
                requestedGroupIds.Contains(x.Id) &&
                !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        if (activeGroupIds.Count != requestedGroupIds.Count)
        {
            return Failure("Seluruh assignment group harus aktif dan valid.");
        }
        var groupMembers = await db.AssignmentGroupMembers.AsNoTracking()
            .Where(x =>
                activeGroupIds.Contains(x.AssignmentGroupId) &&
                x.RemovedAt == null)
            .Select(x => new { x.UserId, x.AssignmentGroupId })
            .ToListAsync(cancellationToken);
        var userIds = command.AssigneeUserIds
            .Concat(groupMembers.Select(x => x.UserId))
            .Distinct()
            .ToList();
        if (userIds.Count == 0)
        {
            return Failure("Task wajib mempunyai minimal satu assignee.");
        }
        var activeUserIds = await db.Users.AsNoTracking()
            .Where(x =>
                userIds.Contains(x.Id) &&
                !x.IsDeleted &&
                x.Status == UserStatuses.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        if (activeUserIds.Count != userIds.Count)
        {
            return Failure("Seluruh assignee harus merupakan user aktif.");
        }
        if (command.Checklist.Any(x =>
                x.AssignedUserId.HasValue &&
                !activeUserIds.Contains(x.AssignedUserId.Value)))
        {
            return Failure(
                "Assignee checklist harus termasuk assignee aktif task.");
        }

        var task = new WorkTask
        {
            Number = await numberService.NextAsync("TASK", "TSK", 6),
            Title = command.Title.Trim(),
            Description = Text(command.Description, 4000),
            SourceType = command.SourceType,
            Resource = Text(command.Resource, 50),
            EntityId = command.EntityId,
            WorkflowInstanceId = command.WorkflowInstanceId,
            Priority = command.Priority,
            StartAt = command.StartAt,
            DueAt = command.DueAt,
            CreatedBy = actorId.Value
        };
        db.WorkTasks.Add(task);
        foreach (var userId in activeUserIds)
        {
            db.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = userId,
                AssignmentGroupId = groupMembers
                    .Where(x => x.UserId == userId)
                    .Select(x => (Guid?)x.AssignmentGroupId)
                    .FirstOrDefault(),
                AssignedBy = actorId.Value
            });
            await AddNotificationAsync(
                userId,
                "TASK_ASSIGNED",
                "Task baru",
                $"{task.Number} · {task.Title}",
                NotificationSeverities.Info,
                $"task-assigned:{task.Id}:{userId}",
                task,
                cancellationToken);
        }
        var checklistOrder = 0;
        foreach (var item in command.Checklist)
        {
            db.TaskChecklists.Add(new TaskChecklist
            {
                TaskId = task.Id,
                SortOrder = ++checklistOrder,
                Title = item.Title.Trim(),
                IsRequired = item.IsRequired,
                AssignedUserId = item.AssignedUserId,
                DueAt = item.DueAt
            });
        }
        db.AuditLogs.Add(Audit(
            principal,
            "TASK_CREATE",
            task.Id,
            $"Task {task.Number} dibuat untuk {activeUserIds.Count} assignee."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(task);
    }

    public async Task<TaskCommandResult> StartAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var loaded = await LoadForAssigneeAsync(
            principal, taskId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Failure(loaded.Error);
        }
        var (task, assignee, actorId) = loaded.Value;
        if (task.Status != TaskStatuses.ToDo &&
            task.Status != TaskStatuses.Overdue)
        {
            return Failure("Hanya task To Do/Overdue yang dapat dimulai.");
        }
        task.Status = TaskStatuses.InProgress;
        task.Version++;
        assignee.StartedAt ??= DateTime.UtcNow;
        assignee.ReadAt ??= DateTime.UtcNow;
        var assignees = await db.TaskAssignees.AsNoTracking()
            .Where(x => x.TaskId == task.Id && x.DeactivatedAt == null)
            .Select(x => x.UserId)
            .ToListAsync(cancellationToken);
        foreach (var recipientId in assignees)
        {
            await AddNotificationAsync(
                recipientId,
                "TASK_STATUS_CHANGED",
                "Status task berubah",
                $"{task.Number} sekarang In Progress.",
                NotificationSeverities.Info,
                $"task-status:{task.Id}:{task.Version}:{recipientId}",
                task,
                cancellationToken);
        }
        db.AuditLogs.Add(Audit(
            principal, "TASK_START", task.Id, $"Task {task.Number} dimulai."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(task);
    }

    public async Task<TaskCommandResult> CancelAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Task,
                PermissionActions.Edit))
        {
            return Failure("Permission Edit Task diperlukan.");
        }
        var task = await db.WorkTasks.SingleOrDefaultAsync(
            x => x.Id == taskId,
            cancellationToken);
        if (task is null)
        {
            return Failure("Task tidak ditemukan.");
        }
        if (task.Version != expectedVersion)
        {
            return Failure($"VERSION_CONFLICT:{task.Version}");
        }
        var isAdministrator = await db.Users.AsNoTracking()
            .AnyAsync(
                x => x.Id == actorId && x.IsBuiltinAdmin,
                cancellationToken);
        if (task.CreatedBy != actorId && !isAdministrator)
        {
            return Failure(
                "Hanya pembuat task atau built-in administrator yang dapat membatalkan.");
        }
        if (task.Status is TaskStatuses.Done or TaskStatuses.Cancelled)
        {
            return Failure("Task sudah berada pada status terminal.");
        }

        task.Status = TaskStatuses.Cancelled;
        task.Version++;
        var assignees = await db.TaskAssignees.AsNoTracking()
            .Where(x => x.TaskId == task.Id && x.DeactivatedAt == null)
            .Select(x => x.UserId)
            .ToListAsync(cancellationToken);
        foreach (var recipientId in assignees)
        {
            await AddNotificationAsync(
                recipientId,
                "TASK_STATUS_CHANGED",
                "Task dibatalkan",
                $"{task.Number} dibatalkan.",
                NotificationSeverities.Warning,
                $"task-status:{task.Id}:{task.Version}:{recipientId}",
                task,
                cancellationToken);
        }
        db.AuditLogs.Add(Audit(
            principal,
            "TASK_CANCEL",
            task.Id,
            $"Task {task.Number} dibatalkan oleh {actorId}."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(task);
    }

    public async Task<TaskCommandResult> CompleteAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var loaded = await LoadForAssigneeAsync(
            principal, taskId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Failure(loaded.Error);
        }
        var (task, _, actorId) = loaded.Value;
        if (task.Status is TaskStatuses.Done or TaskStatuses.Cancelled)
        {
            return Failure("Task sudah berada pada status terminal.");
        }
        if (await db.TaskChecklists.AnyAsync(
                x =>
                    x.TaskId == task.Id &&
                    x.IsRequired &&
                    x.CompletedAt == null,
                cancellationToken))
        {
            return Failure(
                "Seluruh checklist Required harus selesai sebelum task diselesaikan.");
        }

        var now = DateTime.UtcNow;
        task.Status = TaskStatuses.Done;
        task.CompletedAt = now;
        task.CompletedBy = actorId;
        task.Version++;
        var assignees = await db.TaskAssignees
            .Where(x => x.TaskId == task.Id && x.DeactivatedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var assignee in assignees)
        {
            await AddNotificationAsync(
                assignee.UserId,
                "TASK_COMPLETED",
                "Task selesai",
                $"{task.Number} diselesaikan.",
                NotificationSeverities.Success,
                $"task-completed:{task.Id}:{task.Version}:{assignee.UserId}",
                task,
                cancellationToken);
        }
        db.AuditLogs.Add(Audit(
            principal,
            "TASK_COMPLETE",
            task.Id,
            $"Task {task.Number} diselesaikan oleh {actorId}."));
        await db.SaveChangesAsync(cancellationToken);
        return Success(task);
    }

    public async Task<TaskCommandResult> SetChecklistAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        Guid checklistId,
        bool completed,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var loaded = await LoadForAssigneeAsync(
            principal, taskId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Failure(loaded.Error);
        }
        var (task, _, actorId) = loaded.Value;
        if (task.Status is TaskStatuses.Done or TaskStatuses.Cancelled)
        {
            return Failure("Checklist task terminal tidak dapat diubah.");
        }
        var item = await db.TaskChecklists.SingleOrDefaultAsync(
            x => x.Id == checklistId && x.TaskId == taskId,
            cancellationToken);
        if (item is null)
        {
            return Failure("Checklist tidak ditemukan.");
        }
        if (item.AssignedUserId.HasValue &&
            item.AssignedUserId != actorId)
        {
            return Failure("Checklist ditugaskan kepada user lain.");
        }
        item.CompletedAt = completed ? DateTime.UtcNow : null;
        item.CompletedBy = completed ? actorId : null;
        task.Version++;
        await db.SaveChangesAsync(cancellationToken);
        return Success(task);
    }

    public async Task<TaskCommandResult> AddCommentAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        string body,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var loaded = await LoadForAssigneeAsync(
            principal, taskId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Failure(loaded.Error);
        }
        var (task, _, actorId) = loaded.Value;
        var normalizedBody = body?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedBody) ||
            normalizedBody.Length > 4000)
        {
            return Failure("Komentar wajib diisi dan maksimum 4000 karakter.");
        }
        db.TaskComments.Add(new TaskComment
        {
            TaskId = taskId,
            CreatedBy = actorId,
            Body = normalizedBody
        });
        task.Version++;

        var usernames = MentionPattern().Matches(normalizedBody)
            .Select(x => x.Groups[1].Value.ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var mentionedUsers = await db.Users.AsNoTracking()
            .Where(x =>
                x.NormalizedUserName != null &&
                usernames.Contains(x.NormalizedUserName) &&
                !x.IsDeleted &&
                x.Status == UserStatuses.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        foreach (var mentionedUserId in mentionedUsers)
        {
            await AddNotificationAsync(
                mentionedUserId,
                "TASK_MENTION",
                "Anda disebut dalam komentar",
                $"{task.Number} · {task.Title}",
                NotificationSeverities.Info,
                $"task-mention:{task.Id}:{task.Version}:{mentionedUserId}",
                task,
                cancellationToken);
        }
        await db.SaveChangesAsync(cancellationToken);
        return Success(task);
    }

    private async Task<LoadResult> LoadForAssigneeAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Task,
                PermissionActions.Edit))
        {
            return LoadResult.Fail("Permission Edit Task diperlukan.");
        }
        var task = await db.WorkTasks.SingleOrDefaultAsync(
            x => x.Id == taskId, cancellationToken);
        if (task is null)
        {
            return LoadResult.Fail("Task tidak ditemukan.");
        }
        if (task.Version != expectedVersion)
        {
            return LoadResult.Fail(
                $"VERSION_CONFLICT:{task.Version}");
        }
        var assignee = await db.TaskAssignees.SingleOrDefaultAsync(
            x =>
                x.TaskId == taskId &&
                x.UserId == actorId &&
                x.DeactivatedAt == null,
            cancellationToken);
        if (assignee is null)
        {
            return LoadResult.Fail("User bukan assignee aktif task.");
        }
        return LoadResult.Ok(task, assignee, actorId.Value);
    }

    private async Task AddNotificationAsync(
        Guid recipientId,
        string eventCode,
        string title,
        string message,
        string severity,
        string deduplicationKey,
        WorkTask task,
        CancellationToken cancellationToken)
    {
        if (db.Notifications.Local.Any(x =>
                x.RecipientUserId == recipientId &&
                x.DeduplicationKey == deduplicationKey) ||
            await db.Notifications.AnyAsync(
                x =>
                    x.RecipientUserId == recipientId &&
                    x.DeduplicationKey == deduplicationKey,
                cancellationToken))
        {
            return;
        }
        var preference = await db.NotificationPreferences.AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.UserId == recipientId &&
                    x.EventCode == eventCode,
                cancellationToken);
        if (preference is { InAppEnabled: false })
        {
            return;
        }
        db.Notifications.Add(new Notification
        {
            RecipientUserId = recipientId,
            EventCode = eventCode,
            Title = title,
            Message = message,
            Severity = severity,
            Resource = task.Resource,
            EntityId = task.EntityId,
            TaskId = task.Id,
            DeepLink = $"/Tasks/Overview?id={task.Id}",
            DeduplicationKey = deduplicationKey
        });
    }

    private static bool TaskSourceTypesValid(string value) =>
        value is TaskSourceTypes.Manual or
            TaskSourceTypes.Workflow or
            TaskSourceTypes.System or
            TaskSourceTypes.Exception or
            TaskSourceTypes.Reminder;

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static string? Text(string? value, int maximumLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }
        return normalized.Length <= maximumLength
            ? normalized
            : normalized[..maximumLength];
    }

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        Guid taskId,
        string summary) => new()
    {
        ActorUserId = UserId(principal),
        ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
        Action = action,
        Resource = PermissionResources.Task,
        EntityId = taskId.ToString(),
        Summary = summary
    };

    private static TaskCommandResult Success(WorkTask task) =>
        new(true, task.Id, task.Version, null);

    private static TaskCommandResult Failure(string error) =>
        new(false, null, null, error);

    private sealed record LoadValue(
        WorkTask Task,
        TaskAssignee Assignee,
        Guid ActorId);

    private sealed record LoadResult(LoadValue Value, string? Error)
    {
        public static LoadResult Ok(
            WorkTask task,
            TaskAssignee assignee,
            Guid actorId) => new(new(task, assignee, actorId), null);

        public static LoadResult Fail(string error) =>
            new(null!, error);
    }

    [GeneratedRegex(@"(?<![\w.])@([A-Za-z0-9._-]{2,100})")]
    private static partial Regex MentionPattern();
}
