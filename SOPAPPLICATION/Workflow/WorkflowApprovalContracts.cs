using System.Security.Claims;

namespace SOPAPPLICATION.Workflow;

public sealed record CreateWorkflowDefinitionCommand(
    string Name,
    string Resource,
    string EventCode,
    string? Description,
    string MatchConditionJson,
    DateTime? EffectiveFrom,
    DateTime? EffectiveTo,
    bool AllowDelegation,
    IReadOnlyCollection<CreateWorkflowStepCommand> Steps);

public sealed record CreateWorkflowStepCommand(
    string Name,
    string ConditionJson,
    string ApproverType,
    string? ApproverReference,
    string DecisionMethod,
    int? MinimumCount,
    decimal? MinimumPercentage,
    int? DueMinutes,
    int? ReminderOffsetMinutes,
    int? ReminderRepeatMinutes,
    int? EscalationMinutes,
    bool AllowDelegation);

public sealed record WorkflowCommandResult(
    bool Succeeded,
    Guid? DefinitionId,
    Guid? VersionId,
    int? VersionNumber,
    long? Version,
    string? Error);

public sealed record StartWorkflowCommand(
    string Resource,
    Guid EntityId,
    string EventCode,
    int DocumentRevisionNo,
    string ContextJson,
    string IdempotencyKey);

public sealed record WorkflowInstanceResult(
    bool Succeeded,
    Guid? InstanceId,
    string? Status,
    Guid? CurrentStepId,
    long? Version,
    string? Error);

public sealed record WorkflowActionCommand(
    Guid InstanceId,
    string Action,
    string? Comment,
    string IdempotencyKey,
    long ExpectedVersion,
    Guid? ActingPositionId = null);

public interface IWorkflowConfigurationService
{
    Task<WorkflowCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateWorkflowDefinitionCommand command,
        CancellationToken cancellationToken = default);

    Task<WorkflowCommandResult> UpdateDraftAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CreateWorkflowDefinitionCommand command,
        CancellationToken cancellationToken = default);

    Task<WorkflowCommandResult> MoveToTestAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<WorkflowCommandResult> PublishAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<WorkflowCommandResult> CloneDraftAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default);

    Task<WorkflowCommandResult> RollbackAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default);
}

public interface IWorkflowRuntimeService
{
    Task<WorkflowInstanceResult> StartAsync(
        ClaimsPrincipal principal,
        StartWorkflowCommand command,
        CancellationToken cancellationToken = default);

    Task<WorkflowInstanceResult> ActAsync(
        ClaimsPrincipal principal,
        WorkflowActionCommand command,
        CancellationToken cancellationToken = default);

    Task<WorkflowInstanceResult> ResubmitAsync(
        ClaimsPrincipal principal,
        Guid instanceId,
        string contextJson,
        string idempotencyKey,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

public sealed record WorkflowMaintenanceResult(
    int ReminderCount,
    int EscalationCount,
    int TaskOverdueCount);

public interface IWorkflowMaintenanceService
{
    Task<WorkflowMaintenanceResult> ProcessDueAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}
