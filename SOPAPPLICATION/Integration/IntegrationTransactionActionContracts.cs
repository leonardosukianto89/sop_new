using System.Security.Claims;

namespace SOPAPPLICATION.Integration;

public sealed record IntegrationTransactionActionCommand(
    string DocumentType,
    Guid Id,
    string Action,
    long BaseVersion,
    string? Reason,
    DateOnly? ReversalDate,
    IReadOnlyDictionary<Guid, decimal>? AcceptedQuantities,
    string? Fields);

public sealed record IntegrationTransactionActionResult(
    bool Succeeded,
    int StatusCode,
    string? Resource,
    Guid? Id,
    string? Number,
    string Action,
    string? ErrorCode,
    string? ErrorMessage,
    IReadOnlyDictionary<string, object?>? Payload,
    long? Version)
{
    public static IntegrationTransactionActionResult Success(
        string resource,
        Guid id,
        string? number,
        string action,
        IReadOnlyDictionary<string, object?> payload,
        long? version) =>
        new(true, 200, resource, id, number, action, null, null, payload, version);

    public static IntegrationTransactionActionResult Failure(
        int statusCode,
        string? resource,
        Guid? id,
        string? number,
        string action,
        string errorCode,
        string errorMessage,
        long? version = null) =>
        new(false, statusCode, resource, id, number, action, errorCode, errorMessage, null, version);
}

public interface IIntegrationTransactionActionService
{
    Task<IntegrationTransactionActionResult> ExecuteAsync(
        IntegrationTransactionActionCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
