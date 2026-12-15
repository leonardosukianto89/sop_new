using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Workflow;

public sealed class WorkflowDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    [MaxLength(50)]
    public string EventCode { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class WorkflowVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkflowDefinitionId { get; set; }
    public int VersionNumber { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = WorkflowVersionStatuses.Draft;

    public string MatchConditionJson { get; set; } = "{}";
    public string MaterialFieldsJson { get; set; } = "[]";
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool AllowDelegation { get; set; }
    public Guid? RollbackSourceVersionId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? TestedAt { get; set; }
    public Guid? TestedBy { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime? RetiredAt { get; set; }
    public Guid? RetiredBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class WorkflowStep
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkflowVersionId { get; set; }
    public int Sequence { get; set; }

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public string ConditionJson { get; set; } = "{}";

    [MaxLength(30)]
    public string ApproverType { get; set; } = WorkflowApproverTypes.User;

    [MaxLength(150)]
    public string? ApproverReference { get; set; }

    [MaxLength(30)]
    public string DecisionMethod { get; set; } =
        WorkflowDecisionMethods.AnyOne;

    public int? MinimumCount { get; set; }
    public decimal? MinimumPercentage { get; set; }
    public int? DueMinutes { get; set; }
    public int? ReminderOffsetMinutes { get; set; }
    public int? ReminderRepeatMinutes { get; set; }
    public int? EscalationMinutes { get; set; }
    public bool AllowDelegation { get; set; }
}

public sealed class WorkflowInstance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkflowVersionId { get; set; }

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    [MaxLength(50)]
    public string EventCode { get; set; } = string.Empty;

    public int DocumentRevisionNo { get; set; } = 1;
    public int CycleNumber { get; set; } = 1;

    [MaxLength(30)]
    public string Status { get; set; } = WorkflowInstanceStatuses.Running;

    public Guid? CurrentStepId { get; set; }
    public string ContextSnapshotJson { get; set; } = "{}";

    [MaxLength(100)]
    public string StartIdempotencyKey { get; set; } = string.Empty;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public Guid StartedBy { get; set; }
    public DateTime? CompletedAt { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ApprovalAction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkflowInstanceId { get; set; }
    public Guid WorkflowStepId { get; set; }
    public int CycleNumber { get; set; }
    public Guid AssignedUserId { get; set; }
    public Guid? AssignedPositionId { get; set; }

    [MaxLength(100)]
    public string AssignmentSource { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Action { get; set; } = WorkflowActions.Assigned;

    [MaxLength(2000)]
    public string? Comment { get; set; }

    public DateTime ActedAt { get; set; } = DateTime.UtcNow;
    public Guid? ActedBy { get; set; }
    public Guid? ActingPositionId { get; set; }
    public Guid? DelegatedBy { get; set; }

    [MaxLength(100)]
    public string IdempotencyKey { get; set; } = string.Empty;
}

public static class WorkflowVersionStatuses
{
    public const string Draft = "Draft";
    public const string Test = "Test";
    public const string Published = "Published";
    public const string Retired = "Retired";
    public static readonly string[] All = [Draft, Test, Published, Retired];
}

public static class WorkflowInstanceStatuses
{
    public const string Running = "Running";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string RevisionRequested = "RevisionRequested";
    public const string Cancelled = "Cancelled";
    public const string Failed = "Failed";
    public static readonly string[] Terminal =
        [Approved, Rejected, RevisionRequested, Cancelled, Failed];
}

public static class WorkflowApproverTypes
{
    public const string User = "User";
    public const string Role = "Role";
    public const string Position = "Position";
    public const string ParentPosition = "ParentPosition";
    public const string DocumentOwnerManager = "DocumentOwnerManager";
    public const string ReferenceField = "ReferenceField";
    public static readonly string[] All =
    [
        User, Role, Position, ParentPosition,
        DocumentOwnerManager, ReferenceField
    ];
}

public static class WorkflowDecisionMethods
{
    public const string AnyOne = "AnyOne";
    public const string AllApprovers = "All";
    public const string MinimumCount = "MinimumCount";
    public const string MinimumPercentage = "MinimumPercentage";
    public static readonly string[] All =
        [AnyOne, AllApprovers, MinimumCount, MinimumPercentage];
}

public static class WorkflowActions
{
    public const string Assigned = "Assigned";
    public const string Viewed = "Viewed";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string RevisionRequested = "RevisionRequested";
    public const string Returned = "Returned";
    public const string Cancelled = "Cancelled";
    public const string Resubmitted = "Resubmitted";
    public const string Delegated = "Delegated";
    public const string Escalated = "Escalated";
}
