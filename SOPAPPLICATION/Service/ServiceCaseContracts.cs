using System.Security.Claims;

namespace SOPAPPLICATION.Service;

public sealed record CreateServiceCaseCommand(
    Guid BusinessPartnerId,
    Guid OwnerUserId,
    string Subject,
    string Description,
    string Priority,
    string Origin,
    string? ContactName,
    string? ContactEmail,
    string? ContactPhone,
    DateTime? TargetResolutionAt,
    string? CustomData);

public sealed record UpdateServiceCaseCommand(
    Guid CaseId,
    Guid BusinessPartnerId,
    string Subject,
    string Description,
    string Priority,
    string Origin,
    string? ContactName,
    string? ContactEmail,
    string? ContactPhone,
    DateTime? TargetResolutionAt,
    long BaseVersion);

public sealed record ChangeServiceCaseStatusCommand(
    Guid CaseId,
    string Status,
    string? ResolutionNote,
    long BaseVersion);

public sealed record TransferServiceCaseOwnerCommand(
    Guid CaseId,
    Guid NewOwnerUserId,
    string? Reason,
    long BaseVersion);

public sealed record ServiceCaseResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static ServiceCaseResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version);

    public static ServiceCaseResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IServiceCaseService
{
    Task<ServiceCaseResult> CreateAsync(
        CreateServiceCaseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ServiceCaseResult> UpdateAsync(
        UpdateServiceCaseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ServiceCaseResult> ChangeStatusAsync(
        ChangeServiceCaseStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ServiceCaseResult> TransferOwnerAsync(
        TransferServiceCaseOwnerCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
