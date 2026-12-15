using System.Security.Claims;

namespace SOPAPPLICATION.Workflow;

public sealed record CreateTaskCommand(
    string Title,
    string? Description,
    string SourceType,
    string Priority,
    DateTime? StartAt,
    DateTime? DueAt,
    IReadOnlyCollection<Guid> AssigneeUserIds,
    IReadOnlyCollection<Guid> AssignmentGroupIds,
    IReadOnlyCollection<CreateChecklistItem> Checklist,
    string? Resource = null,
    Guid? EntityId = null,
    Guid? WorkflowInstanceId = null);

public sealed record CreateChecklistItem(
    string Title,
    bool IsRequired,
    Guid? AssignedUserId,
    DateTime? DueAt);

public sealed record TaskCommandResult(
    bool Succeeded,
    Guid? TaskId,
    long? Version,
    string? Error);

public interface IWorkTaskService
{
    Task<TaskCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateTaskCommand command,
        CancellationToken cancellationToken = default);

    Task<TaskCommandResult> StartAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<TaskCommandResult> CompleteAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<TaskCommandResult> CancelAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<TaskCommandResult> SetChecklistAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        Guid checklistId,
        bool completed,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<TaskCommandResult> AddCommentAsync(
        ClaimsPrincipal principal,
        Guid taskId,
        string body,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

public sealed record TaskRecordReference(
    string Number,
    string Name,
    string Page,
    string? Type = null);

public interface ITaskReferenceResolver
{
    Task<TaskRecordReference?> ResolveAsync(
        string? resource,
        Guid? entityId,
        CancellationToken cancellationToken = default);
}

public sealed record CreateNotificationCommand(
    Guid RecipientUserId,
    string EventCode,
    string Title,
    string Message,
    string Severity,
    string DeduplicationKey,
    string? Resource = null,
    Guid? EntityId = null,
    Guid? TaskId = null,
    string? DeepLink = null,
    bool Mandatory = false);

public interface INotificationService
{
    Task<bool> CreateAsync(
        CreateNotificationCommand command,
        CancellationToken cancellationToken = default);

    Task<int> MarkAllReadAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<bool> MarkReadAsync(
        ClaimsPrincipal principal,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<bool> DismissAsync(
        ClaimsPrincipal principal,
        Guid notificationId,
        CancellationToken cancellationToken = default);
}
