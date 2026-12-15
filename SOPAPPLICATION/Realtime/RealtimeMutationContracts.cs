using System.Security.Claims;
using System.Text.Json;

namespace SOPAPPLICATION.Realtime;

public sealed record RealtimeMutation(
    string Resource,
    Guid EntityId,
    string Field,
    JsonElement Value,
    long BaseVersion,
    string OperationId);

public sealed record RealtimeMutationResult(
    bool Succeeded,
    bool IsConflict,
    string? Error,
    long Version,
    object? Value);

public interface IRealtimeMutationService
{
    Task<RealtimeMutationResult> ApplyAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation,
        CancellationToken cancellationToken = default);
}
