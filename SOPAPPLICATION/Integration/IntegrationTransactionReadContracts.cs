using System.Security.Claims;

namespace SOPAPPLICATION.Integration;

public interface IIntegrationTransactionReadService
{
    Task<IntegrationTransactionReadResult> GetAsync(
        string documentType,
        Guid id,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<IntegrationTransactionListResult> ListAsync(
        string documentType,
        int? page,
        int? pageSize,
        string? fields,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}

public sealed record IntegrationTransactionReadResult(
    bool Succeeded,
    int StatusCode,
    string? Resource,
    string? ErrorCode,
    string? ErrorMessage,
    IReadOnlyDictionary<string, object?>? Payload,
    long? Version)
{
    public static IntegrationTransactionReadResult Success(
        string resource,
        IReadOnlyDictionary<string, object?> payload,
        long version) =>
        new(true, 200, resource, null, null, payload, version);

    public static IntegrationTransactionReadResult Failure(
        int statusCode,
        string? resource,
        string errorCode,
        string errorMessage) =>
        new(false, statusCode, resource, errorCode, errorMessage, null, null);
}

public sealed record IntegrationTransactionListResult(
    bool Succeeded,
    int StatusCode,
    string? Resource,
    string? ErrorCode,
    string? ErrorMessage,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    public static IntegrationTransactionListResult Success(
        string resource,
        IReadOnlyList<IReadOnlyDictionary<string, object?>> items,
        int page,
        int pageSize,
        int totalCount) =>
        new(true, 200, resource, null, null, items, page, pageSize, totalCount);

    public static IntegrationTransactionListResult Failure(
        int statusCode,
        string? resource,
        string errorCode,
        string errorMessage) =>
        new(false, statusCode, resource, errorCode, errorMessage, [], 1, 20, 0);
}
