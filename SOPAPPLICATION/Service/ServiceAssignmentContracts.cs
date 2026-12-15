using System.Security.Claims;

namespace SOPAPPLICATION.Service;

public sealed record CreateServiceAssignmentCommand(
    Guid WorkOrderId,
    Guid TechnicianUserId,
    string Role,
    string Instructions,
    DateTime ScheduledStart,
    DateTime ScheduledEnd);

public sealed record UpdateServiceAssignmentCommand(
    Guid AssignmentId,
    Guid TechnicianUserId,
    string Role,
    string Instructions,
    DateTime ScheduledStart,
    DateTime ScheduledEnd,
    long BaseVersion);

public sealed record ChangeServiceAssignmentStatusCommand(
    Guid AssignmentId,
    string Status,
    string? OutcomeNote,
    long BaseVersion);

public sealed record ServiceAssignmentResult(
    bool Succeeded,
    Guid? Id = null,
    int? SequenceNumber = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static ServiceAssignmentResult Success(
        Guid id,
        int sequenceNumber,
        long version) =>
        new(true, id, sequenceNumber, version);

    public static ServiceAssignmentResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IServiceAssignmentService
{
    Task<ServiceAssignmentResult> CreateAsync(
        CreateServiceAssignmentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ServiceAssignmentResult> UpdateAsync(
        UpdateServiceAssignmentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ServiceAssignmentResult> ChangeStatusAsync(
        ChangeServiceAssignmentStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
