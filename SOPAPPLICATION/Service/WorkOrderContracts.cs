using System.Security.Claims;

namespace SOPAPPLICATION.Service;

public sealed record CreateWorkOrderCommand(
    Guid ServiceCaseId,
    Guid BranchId,
    Guid OwnerUserId,
    string Subject,
    string Description,
    string WorkType,
    string Priority,
    string ServiceAddress,
    DateTime? ScheduledStart,
    DateTime? ScheduledEnd);

public sealed record UpdateWorkOrderCommand(
    Guid WorkOrderId,
    Guid BranchId,
    Guid OwnerUserId,
    string Subject,
    string Description,
    string WorkType,
    string Priority,
    string ServiceAddress,
    DateTime? ScheduledStart,
    DateTime? ScheduledEnd,
    long BaseVersion);

public sealed record ChangeWorkOrderStatusCommand(
    Guid WorkOrderId,
    string Status,
    string? Note,
    long BaseVersion);

public sealed record WorkOrderResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static WorkOrderResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version);

    public static WorkOrderResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IWorkOrderService
{
    Task<WorkOrderResult> CreateAsync(
        CreateWorkOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<WorkOrderResult> UpdateAsync(
        UpdateWorkOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<WorkOrderResult> ChangeStatusAsync(
        ChangeWorkOrderStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
