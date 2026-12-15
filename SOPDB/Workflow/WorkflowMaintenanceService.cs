using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Workflow;

public sealed class WorkflowMaintenanceService(
    ApplicationDbContext db) : IWorkflowMaintenanceService
{
    public async Task<WorkflowMaintenanceResult> ProcessDueAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            utcNow = utcNow.ToUniversalTime();
        }
        var reminders = 0;
        var escalations = 0;
        var overdueTasks = 0;

        var assignments = await (
            from assignment in db.ApprovalActions.AsNoTracking()
            join instance in db.WorkflowInstances.AsNoTracking()
                on assignment.WorkflowInstanceId equals instance.Id
            join step in db.WorkflowSteps.AsNoTracking()
                on assignment.WorkflowStepId equals step.Id
            where assignment.Action == WorkflowActions.Assigned &&
                  instance.Status == WorkflowInstanceStatuses.Running &&
                  instance.CurrentStepId == assignment.WorkflowStepId &&
                  instance.CycleNumber == assignment.CycleNumber &&
                  !db.ApprovalActions.Any(action =>
                      action.WorkflowInstanceId == instance.Id &&
                      action.WorkflowStepId == step.Id &&
                      action.CycleNumber == instance.CycleNumber &&
                      action.ActedBy == assignment.AssignedUserId &&
                      action.Action != WorkflowActions.Assigned &&
                      action.Action != WorkflowActions.Viewed)
            select new AssignmentDue(
                assignment,
                instance,
                step))
            .ToListAsync(cancellationToken);

        foreach (var item in assignments)
        {
            if (item.Step.DueMinutes.HasValue)
            {
                var dueAt = item.Assignment.ActedAt.AddMinutes(
                    item.Step.DueMinutes.Value);
                var reminderAt = dueAt.AddMinutes(
                    -item.Step.ReminderOffsetMinutes.GetValueOrDefault());
                if (utcNow >= reminderAt)
                {
                    var bucket = ReminderBucket(
                        reminderAt,
                        utcNow,
                        item.Step.ReminderRepeatMinutes);
                    if (bucket.HasValue)
                    {
                        var key =
                            $"approval-reminder:{item.Instance.Id}:{item.Instance.CycleNumber}:{item.Step.Id}:{item.Assignment.AssignedUserId}:{bucket.Value}";
                        if (await AddNotificationAsync(
                                item.Assignment.AssignedUserId,
                                "REMINDER",
                                "Approval mendekati atau melewati due",
                                $"{item.Instance.Resource} - {item.Instance.EntityId} - step {item.Step.Name} - due {dueAt:O}",
                                NotificationSeverities.Warning,
                                key,
                                item.Instance.Resource,
                                item.Instance.EntityId,
                                $"/Workflow/Inbox?instanceId={item.Instance.Id}",
                                cancellationToken))
                        {
                            reminders++;
                        }
                    }
                }
            }

            if (item.Step.EscalationMinutes.HasValue &&
                utcNow >= item.Assignment.ActedAt.AddMinutes(
                    item.Step.EscalationMinutes.Value))
            {
                var escalationKey =
                    $"escalated:{item.Instance.CycleNumber}:{item.Step.Id:N}:{item.Assignment.AssignedUserId:N}";
                if (await db.ApprovalActions.AnyAsync(
                        x =>
                            x.WorkflowInstanceId == item.Instance.Id &&
                            x.IdempotencyKey == escalationKey,
                        cancellationToken))
                {
                    continue;
                }

                var targets = await ResolveEscalationTargetsAsync(
                    item.Assignment,
                    utcNow,
                    cancellationToken);
                foreach (var target in targets)
                {
                    var assignmentKey =
                        $"assigned:{item.Instance.CycleNumber}:{item.Step.Id:N}:{target.UserId:N}";
                    var alreadyAssigned = await db.ApprovalActions.AnyAsync(
                        x =>
                            x.WorkflowInstanceId == item.Instance.Id &&
                            x.IdempotencyKey == assignmentKey,
                        cancellationToken);
                    if (!alreadyAssigned &&
                        !db.ApprovalActions.Local.Any(x =>
                            x.WorkflowInstanceId == item.Instance.Id &&
                            x.IdempotencyKey == assignmentKey))
                    {
                        db.ApprovalActions.Add(new ApprovalAction
                        {
                            WorkflowInstanceId = item.Instance.Id,
                            WorkflowStepId = item.Step.Id,
                            CycleNumber = item.Instance.CycleNumber,
                            AssignedUserId = target.UserId,
                            AssignedPositionId = target.PositionId,
                            AssignmentSource = target.Source,
                            Action = WorkflowActions.Assigned,
                            IdempotencyKey = assignmentKey,
                            ActedAt = utcNow
                        });
                    }
                    var notificationKey =
                        $"approval-escalation:{item.Instance.Id}:{item.Instance.CycleNumber}:{item.Step.Id}:{target.UserId}";
                    await AddNotificationAsync(
                        target.UserId,
                        "APPROVAL_ESCALATED",
                        "Approval dieskalasikan",
                        $"{item.Instance.Resource} - {item.Instance.EntityId} - step {item.Step.Name}",
                        NotificationSeverities.Urgent,
                        notificationKey,
                        item.Instance.Resource,
                        item.Instance.EntityId,
                        $"/Workflow/Inbox?instanceId={item.Instance.Id}",
                        cancellationToken);
                }
                db.ApprovalActions.Add(new ApprovalAction
                {
                    WorkflowInstanceId = item.Instance.Id,
                    WorkflowStepId = item.Step.Id,
                    CycleNumber = item.Instance.CycleNumber,
                    AssignedUserId = item.Assignment.AssignedUserId,
                    AssignedPositionId = item.Assignment.AssignedPositionId,
                    AssignmentSource = item.Assignment.AssignmentSource,
                    Action = WorkflowActions.Escalated,
                    Comment = targets.Count == 0
                        ? "Escalation diproses tanpa target aktif."
                        : $"Escalation menambahkan {targets.Count} target.",
                    IdempotencyKey = escalationKey,
                    ActedAt = utcNow
                });
                db.AuditLogs.Add(SystemAudit(
                    "WORKFLOW_ESCALATED",
                    item.Instance.Resource,
                    item.Instance.EntityId,
                    $"Workflow instance {item.Instance.Id} step {item.Step.Code} dieskalasikan ke {targets.Count} target."));
                escalations++;
            }
        }

        var overdue = await db.WorkTasks
            .Where(x =>
                x.DueAt.HasValue &&
                x.DueAt <= utcNow &&
                x.Status != TaskStatuses.Done &&
                x.Status != TaskStatuses.Cancelled &&
                x.Status != TaskStatuses.Overdue)
            .ToListAsync(cancellationToken);
        foreach (var task in overdue)
        {
            task.Status = TaskStatuses.Overdue;
            task.Version++;
            var assigneeIds = await db.TaskAssignees.AsNoTracking()
                .Where(x =>
                    x.TaskId == task.Id &&
                    x.DeactivatedAt == null)
                .Select(x => x.UserId)
                .Distinct()
                .ToListAsync(cancellationToken);
            foreach (var assigneeId in assigneeIds)
            {
                await AddNotificationAsync(
                    assigneeId,
                    "REMINDER",
                    $"Task {task.Number} overdue",
                    task.Title,
                    NotificationSeverities.Warning,
                    $"task-overdue:{task.Id}:{assigneeId}",
                    PermissionResources.Task,
                    task.Id,
                    $"/Tasks/Overview?id={task.Id}",
                    cancellationToken,
                    task.Id);
            }
            db.AuditLogs.Add(SystemAudit(
                "TASK_OVERDUE",
                PermissionResources.Task,
                task.Id,
                $"Task {task.Number} otomatis menjadi Overdue."));
            overdueTasks++;
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        return new WorkflowMaintenanceResult(
            reminders,
            escalations,
            overdueTasks);
    }

    private async Task<List<EscalationTarget>> ResolveEscalationTargetsAsync(
        ApprovalAction assignment,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(utcNow);
        if (assignment.AssignedPositionId.HasValue)
        {
            var targets = await (
                from parent in db.PositionParents.AsNoTracking()
                join userPosition in db.UserPositions.AsNoTracking()
                    on parent.ParentPositionId equals userPosition.PositionId
                join user in db.Users.AsNoTracking()
                    on userPosition.UserId equals user.Id
                where parent.ChildPositionId == assignment.AssignedPositionId &&
                      parent.ValidFrom <= today &&
                      parent.ValidTo >= today &&
                      userPosition.ValidFrom <= today &&
                      userPosition.ValidTo >= today &&
                      !user.IsDeleted &&
                      user.Status == UserStatuses.Active
                select new EscalationTarget(
                    user.Id,
                    userPosition.PositionId,
                    "EscalationPosition:" + userPosition.PositionId))
                .Distinct()
                .ToListAsync(cancellationToken);
            if (targets.Count > 0) return targets;
        }
        return await db.Users.AsNoTracking()
            .Where(x =>
                x.IsBuiltinAdmin &&
                !x.IsDeleted &&
                x.Status == UserStatuses.Active)
            .Select(x => new EscalationTarget(
                x.Id,
                null,
                "EscalationAdministrator"))
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> AddNotificationAsync(
        Guid recipientId,
        string eventCode,
        string title,
        string message,
        string severity,
        string deduplicationKey,
        string resource,
        Guid entityId,
        string deepLink,
        CancellationToken cancellationToken,
        Guid? taskId = null)
    {
        if (await db.Notifications.AnyAsync(
                x =>
                    x.RecipientUserId == recipientId &&
                    x.DeduplicationKey == deduplicationKey,
                cancellationToken) ||
            db.Notifications.Local.Any(x =>
                x.RecipientUserId == recipientId &&
                x.DeduplicationKey == deduplicationKey))
        {
            return false;
        }
        var mandatory = eventCode.StartsWith(
            "APPROVAL",
            StringComparison.OrdinalIgnoreCase);
        var preferenceDisabled = !mandatory &&
            await db.NotificationPreferences.AsNoTracking().AnyAsync(
                x =>
                    x.UserId == recipientId &&
                    x.EventCode == eventCode &&
                    !x.InAppEnabled,
                cancellationToken);
        if (preferenceDisabled) return false;
        db.Notifications.Add(new Notification
        {
            RecipientUserId = recipientId,
            EventCode = eventCode,
            Title = title,
            Message = message,
            Severity = severity,
            Resource = resource,
            EntityId = entityId,
            TaskId = taskId,
            DeepLink = deepLink,
            DeduplicationKey = deduplicationKey.Length <= 150
                ? deduplicationKey
                : deduplicationKey[..150],
            CreatedAt = DateTime.UtcNow
        });
        return true;
    }

    private static int? ReminderBucket(
        DateTime reminderAt,
        DateTime utcNow,
        int? repeatMinutes)
    {
        if (utcNow < reminderAt) return null;
        if (!repeatMinutes.HasValue || repeatMinutes <= 0) return 0;
        return (int)Math.Floor(
            (utcNow - reminderAt).TotalMinutes / repeatMinutes.Value);
    }

    private static AuditLog SystemAudit(
        string action,
        string resource,
        Guid entityId,
        string summary) => new()
    {
        ActorName = "System",
        Action = action,
        Resource = resource,
        EntityId = entityId.ToString(),
        Summary = summary
    };

    private sealed record AssignmentDue(
        ApprovalAction Assignment,
        WorkflowInstance Instance,
        WorkflowStep Step);

    private sealed record EscalationTarget(
        Guid UserId,
        Guid? PositionId,
        string Source);
}
