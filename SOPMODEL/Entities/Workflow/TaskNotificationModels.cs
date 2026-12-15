using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Workflow;

public sealed class WorkTask
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(250)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string? Description { get; set; }

    [MaxLength(30)]
    public string SourceType { get; set; } = TaskSourceTypes.Manual;

    [MaxLength(50)]
    public string? Resource { get; set; }

    public Guid? EntityId { get; set; }
    public Guid? WorkflowInstanceId { get; set; }

    [MaxLength(20)]
    public string Priority { get; set; } = TaskPriorities.Normal;

    [MaxLength(20)]
    public string Status { get; set; } = TaskStatuses.ToDo;

    public DateTime? StartAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class TaskAssignee
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public Guid UserId { get; set; }
    public Guid? AssignmentGroupId { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public Guid AssignedBy { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
}

public sealed class TaskComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public Guid CreatedBy { get; set; }

    [MaxLength(4000)]
    public string Body { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class TaskChecklist
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaskId { get; set; }
    public int SortOrder { get; set; }

    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    public bool IsRequired { get; set; }
    public Guid? AssignedUserId { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
}

public sealed class AssignmentGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}

public sealed class AssignmentGroupMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AssignmentGroupId { get; set; }
    public Guid UserId { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    public Guid AddedBy { get; set; }
    public DateTime? RemovedAt { get; set; }
}

public sealed class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RecipientUserId { get; set; }

    [MaxLength(50)]
    public string EventCode { get; set; } = string.Empty;

    [MaxLength(250)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Message { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Severity { get; set; } = NotificationSeverities.Info;

    [MaxLength(50)]
    public string? Resource { get; set; }

    public Guid? EntityId { get; set; }
    public Guid? TaskId { get; set; }

    [MaxLength(500)]
    public string? DeepLink { get; set; }

    [MaxLength(150)]
    public string DeduplicationKey { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
    public DateTime? DismissedAt { get; set; }
}

public sealed class NotificationPreference
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    [MaxLength(50)]
    public string EventCode { get; set; } = string.Empty;

    public bool InAppEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; }
    public TimeOnly? QuietHoursStart { get; set; }
    public TimeOnly? QuietHoursEnd { get; set; }
}

public sealed class ReminderRule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string EventCode { get; set; } = string.Empty;

    public int OffsetMinutes { get; set; }
    public int? RepeatIntervalMinutes { get; set; }
    public int? MaximumRepeats { get; set; }
    public int? EscalateAfterMinutes { get; set; }
    public bool IsActive { get; set; } = true;
}

public static class TaskSourceTypes
{
    public const string Manual = "Manual";
    public const string Workflow = "Workflow";
    public const string System = "System";
    public const string Exception = "Exception";
    public const string Reminder = "Reminder";
}

public static class TaskStatuses
{
    public const string ToDo = "ToDo";
    public const string InProgress = "InProgress";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";
    public const string Overdue = "Overdue";
    public static readonly string[] All =
        [ToDo, InProgress, Done, Cancelled, Overdue];
}

public static class TaskPriorities
{
    public const string Low = "Low";
    public const string Normal = "Normal";
    public const string High = "High";
    public const string Urgent = "Urgent";
    public static readonly string[] All = [Low, Normal, High, Urgent];
}

public static class NotificationSeverities
{
    public const string Info = "Info";
    public const string Success = "Success";
    public const string Warning = "Warning";
    public const string Error = "Error";
    public const string Urgent = "Urgent";
}
