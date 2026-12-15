using System.Security.Claims;

namespace SOPAPPLICATION.Integration;

public static class IntegrationClaimTypes
{
    public const string ApiClientId = "sop:api_client_id";
    public const string ApiClientKey = "sop:api_client_key";
    public const string ApiScope = "sop:api_scope";
}

public sealed record CreateApiClientCommand(
    string Name,
    Guid RoleId,
    IReadOnlyCollection<string> Scopes,
    DateTime? ValidFrom,
    DateTime? ValidUntil,
    int RateLimitPerMinute,
    int MaxRequestBodyBytes,
    string? Description = null,
    IReadOnlyCollection<string>? AllowedIpRanges = null);

public sealed record ApiClientSecretResult(
    bool Succeeded,
    Guid? Id = null,
    string? ClientId = null,
    string? PlainTextSecret = null,
    string? SecretHint = null,
    IReadOnlyList<string>? Errors = null)
{
    public static ApiClientSecretResult Success(
        Guid id,
        string clientId,
        string plainTextSecret,
        string secretHint) =>
        new(true, id, clientId, plainTextSecret, secretHint, Array.Empty<string>());

    public static ApiClientSecretResult Failure(params string[] errors) =>
        new(false, null, null, null, null, errors);
}

public sealed record AuthenticateApiClientResult(
    bool Succeeded,
    ClaimsPrincipal? Principal = null,
    Guid? ApiClientId = null,
    string? ClientId = null,
    int RateLimitPerMinute = 0,
    int MaxRequestBodyBytes = 0,
    int? RetryAfterSeconds = null,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public static AuthenticateApiClientResult Success(
        ClaimsPrincipal principal,
        Guid apiClientId,
        string clientId,
        int rateLimitPerMinute,
        int maxRequestBodyBytes) =>
        new(
            true,
            principal,
            apiClientId,
            clientId,
            rateLimitPerMinute,
            maxRequestBodyBytes);

    public static AuthenticateApiClientResult Failure(
        string errorCode,
        string errorMessage,
        int? retryAfterSeconds = null) =>
        new(false, null, null, null, 0, 0, retryAfterSeconds, errorCode, errorMessage);
}

public sealed record IdempotencyReservationCommand(
    string OwnerType,
    string OwnerId,
    string Key,
    string Method,
    string RequestPath,
    string RequestHash,
    DateTime? ExpiresAt = null);

public sealed record IdempotencyReservationResult(
    bool Succeeded,
    Guid? Id = null,
    bool IsReplay = false,
    int? ResponseStatusCode = null,
    string? ResponseBodyJson = null,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public static IdempotencyReservationResult Reserved(Guid id) =>
        new(true, id);

    public static IdempotencyReservationResult Replay(
        Guid id,
        int? responseStatusCode,
        string? responseBodyJson) =>
        new(true, id, true, responseStatusCode, responseBodyJson);

    public static IdempotencyReservationResult Failure(
        string errorCode,
        string errorMessage) =>
        new(false, null, false, null, null, errorCode, errorMessage);
}

public sealed record CompleteIdempotencyCommand(
    Guid Id,
    int ResponseStatusCode,
    string ResponseBodyJson,
    bool Succeeded,
    string? Resource = null,
    string? EntityId = null);

public sealed record CreateWebhookSubscriptionCommand(
    Guid ApiClientId,
    string Name,
    Uri EndpointUrl,
    IReadOnlyCollection<string> EventTypes,
    bool IncludePayload = true,
    string FilterJson = "{}");

public sealed record WebhookSubscriptionSecretResult(
    bool Succeeded,
    Guid? Id = null,
    string? Code = null,
    string? PlainTextSecret = null,
    string? SecretHint = null,
    IReadOnlyList<string>? Errors = null)
{
    public static WebhookSubscriptionSecretResult Success(
        Guid id,
        string code,
        string plainTextSecret,
        string secretHint) =>
        new(true, id, code, plainTextSecret, secretHint, Array.Empty<string>());

    public static WebhookSubscriptionSecretResult Failure(params string[] errors) =>
        new(false, null, null, null, null, errors);
}

public sealed record EnqueueIntegrationEventCommand(
    string EventType,
    string AggregateResource,
    string AggregateId,
    long AggregateVersion,
    string PayloadJson,
    string HeadersJson = "{}",
    string? CorrelationId = null,
    DateTime? AvailableAt = null);

public sealed record IntegrationEventResult(
    bool Succeeded,
    Guid? Id = null,
    string? EventId = null,
    IReadOnlyList<string>? Errors = null)
{
    public static IntegrationEventResult Success(Guid id, string eventId) =>
        new(true, id, eventId, Array.Empty<string>());

    public static IntegrationEventResult Failure(params string[] errors) =>
        new(false, null, null, errors);
}

public sealed record RecordWebhookDeliveryCommand(
    Guid WebhookSubscriptionId,
    Guid OutboxMessageId,
    int? ResponseStatusCode,
    string? ResponseBodyMasked,
    string? ErrorMessage,
    DateTime? NextRetryAt = null);

public sealed record RetryWebhookOutboxCommand(
    Guid OutboxMessageId,
    string? Reason = null);

public sealed record WebhookDeliveryResult(
    bool Succeeded,
    Guid? Id = null,
    IReadOnlyList<string>? Errors = null)
{
    public static WebhookDeliveryResult Success(Guid id) =>
        new(true, id, Array.Empty<string>());

    public static WebhookDeliveryResult Failure(params string[] errors) =>
        new(false, null, errors);
}

public sealed record WriteIntegrationLogCommand(
    string Direction,
    Guid? ApiClientId,
    Guid? UserId,
    string Method,
    string Path,
    string CorrelationId,
    string? IdempotencyKey,
    string? Resource,
    string? Action,
    string? RequestHash,
    string RequestHeadersMaskedJson,
    string? ResponseHeadersMaskedJson,
    int? ResponseStatusCode,
    long DurationMs,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    bool IsPayloadCaptured = false,
    string? RequestPayloadMaskedJson = null,
    string? ResponsePayloadMaskedJson = null);

public interface IIntegrationApiService
{
    Task<ApiClientSecretResult> CreateApiClientAsync(
        CreateApiClientCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ApiClientSecretResult> RotateApiClientSecretAsync(
        Guid apiClientId,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<AuthenticateApiClientResult> AuthenticateAsync(
        string clientId,
        string plainTextSecret,
        CancellationToken cancellationToken = default);

    Task<AuthenticateApiClientResult> CreatePrincipalAsync(
        Guid apiClientId,
        CancellationToken cancellationToken = default);

    Task<IdempotencyReservationResult> ReserveIdempotencyKeyAsync(
        IdempotencyReservationCommand command,
        CancellationToken cancellationToken = default);

    Task CompleteIdempotencyKeyAsync(
        CompleteIdempotencyCommand command,
        CancellationToken cancellationToken = default);

    Task<WebhookSubscriptionSecretResult> CreateWebhookSubscriptionAsync(
        CreateWebhookSubscriptionCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<IntegrationEventResult> EnqueueOutboxMessageAsync(
        EnqueueIntegrationEventCommand command,
        CancellationToken cancellationToken = default);

    Task<WebhookDeliveryResult> RecordWebhookDeliveryAsync(
        RecordWebhookDeliveryCommand command,
        CancellationToken cancellationToken = default);

    Task<WebhookDeliveryResult> RetryWebhookOutboxAsync(
        RetryWebhookOutboxCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<long> WriteIntegrationLogAsync(
        WriteIntegrationLogCommand command,
        CancellationToken cancellationToken = default);
}
