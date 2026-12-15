using System.Security.Claims;

namespace SOPAPPLICATION.Core;

public sealed record CreatePositionCommand(
    Guid CompanyId,
    Guid? DepartmentId,
    string? ReferenceCode,
    string Name,
    string? Description,
    int? Level,
    bool IsManagerial,
    string? InternalNote,
    bool IsActive = true);

public sealed record UpdatePositionCommand(
    Guid PositionId,
    long ExpectedVersion,
    Guid CompanyId,
    Guid? DepartmentId,
    string? ReferenceCode,
    string Name,
    string? Description,
    int? Level,
    bool IsManagerial,
    string? InternalNote,
    bool IsActive = true);

public sealed record AddUserPositionCommand(
    Guid PositionId,
    Guid UserId,
    Guid? DepartmentId,
    bool IsPrimary,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    long ExpectedVersion);

public sealed record AddPositionParentCommand(
    Guid ChildPositionId,
    Guid ParentPositionId,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    long ExpectedVersion);

public sealed record PositionCommandResult(
    bool Succeeded,
    Guid? PositionId,
    long? Version,
    string? Error);

public interface IPositionService
{
    Task<PositionCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreatePositionCommand command,
        CancellationToken cancellationToken = default);

    Task<PositionCommandResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdatePositionCommand command,
        CancellationToken cancellationToken = default);

    Task<PositionCommandResult> AddUserAsync(
        ClaimsPrincipal principal,
        AddUserPositionCommand command,
        CancellationToken cancellationToken = default);

    Task<PositionCommandResult> AddParentAsync(
        ClaimsPrincipal principal,
        AddPositionParentCommand command,
        CancellationToken cancellationToken = default);
}
