using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Integration;

public sealed class ApiClient
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(80)]
    public string ClientId { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string SecretHash { get; set; } = string.Empty;

    [MaxLength(20)]
    public string SecretHint { get; set; } = string.Empty;

    public Guid RoleId { get; set; }
    public string ScopeJson { get; set; } = "[]";
    public string AllowedIpRangesJson { get; set; } = "[]";
    public int RateLimitPerMinute { get; set; } = 60;
    public int MaxRequestBodyBytes { get; set; } = 1_048_576;
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow;
    public DateTime? ValidUntil { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = ApiClientStatuses.Active;

    public DateTime? LastUsedAt { get; set; }
    public DateTime? SecretRotatedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Guid? RevokedBy { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class IdempotencyKey
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string OwnerType { get; set; } = IntegrationOwnerTypes.ApiClient;

    [MaxLength(64)]
    public string OwnerId { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Key { get; set; } = string.Empty;

    [MaxLength(12)]
    public string Method { get; set; } = string.Empty;

    [MaxLength(500)]
    public string RequestPath { get; set; } = string.Empty;

    [MaxLength(128)]
    public string RequestHash { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = IdempotencyKeyStatuses.InProgress;

    public int? ResponseStatusCode { get; set; }
    public string? ResponseBodyJson { get; set; }

    [MaxLength(50)]
    public string? Resource { get; set; }

    [MaxLength(100)]
    public string? EntityId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(24);
    public DateTime? CompletedAt { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class WebhookSubscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ApiClientId { get; set; }

    [MaxLength(100)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string EndpointUrl { get; set; } = string.Empty;

    public string EventTypesJson { get; set; } = "[]";
    public string FilterJson { get; set; } = "{}";

    [MaxLength(500)]
    public string SecretHash { get; set; } = string.Empty;

    public byte[] SigningSecretEncrypted { get; set; } = [];

    [MaxLength(100)]
    public string SigningSecretKeyReference { get; set; } = string.Empty;

    [MaxLength(20)]
    public string SecretHint { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = WebhookSubscriptionStatuses.Active;

    public bool IncludePayload { get; set; } = true;
    public DateTime ValidFrom { get; set; } = DateTime.UtcNow;
    public DateTime? ValidUntil { get; set; }
    public int FailureCount { get; set; }
    public DateTime? LastDeliveryAt { get; set; }

    [MaxLength(1000)]
    public string? LastError { get; set; }

    public Guid CreatedBy { get; set; }
    public Guid UpdatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(100)]
    public string EventId { get; set; } = Guid.NewGuid().ToString("N");

    [MaxLength(120)]
    public string EventType { get; set; } = string.Empty;

    [MaxLength(50)]
    public string AggregateResource { get; set; } = string.Empty;

    [MaxLength(100)]
    public string AggregateId { get; set; } = string.Empty;

    public long AggregateVersion { get; set; } = 1;
    public string PayloadJson { get; set; } = "{}";
    public string HeadersJson { get; set; } = "{}";
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public DateTime AvailableAt { get; set; } = DateTime.UtcNow;

    [MaxLength(20)]
    public string Status { get; set; } = OutboxMessageStatuses.Pending;

    public int AttemptCount { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public int ManualRetryCount { get; set; }
    public DateTime? LastManualRetryAt { get; set; }
    public DateTime? LockedUntil { get; set; }

    [MaxLength(1000)]
    public string? LastError { get; set; }

    [MaxLength(100)]
    public string? CorrelationId { get; set; }

    public Guid? SupersededById { get; set; }
    public DateTime? SupersededAt { get; set; }
    public Guid? SupersededByUserId { get; set; }
    [MaxLength(500)] public string? SupersessionReason { get; set; }
}

public sealed class DemoWebhookReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WebhookSubscriptionId { get; set; }
    public Guid OutboxMessageId { get; set; }
    [MaxLength(100)] public string EventId { get; set; } = string.Empty;
    [MaxLength(64)] public string BodySha256 { get; set; } = string.Empty;
    public string BodyMaskedJson { get; set; } = "{}";
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
}

public sealed class WebhookDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WebhookSubscriptionId { get; set; }
    public Guid OutboxMessageId { get; set; }
    public int AttemptNumber { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = WebhookDeliveryStatuses.Pending;

    public string RequestHeadersJson { get; set; } = "{}";
    public int? ResponseStatusCode { get; set; }
    public string? ResponseBodyMasked { get; set; }

    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    public DateTime? NextRetryAt { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class IntegrationLog
{
    public long Id { get; set; }

    [MaxLength(30)]
    public string Direction { get; set; } = IntegrationLogDirections.Inbound;

    public Guid? ApiClientId { get; set; }
    public Guid? UserId { get; set; }

    [MaxLength(12)]
    public string Method { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Path { get; set; } = string.Empty;

    [MaxLength(100)]
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    [MaxLength(200)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(50)]
    public string? Resource { get; set; }

    [MaxLength(50)]
    public string? Action { get; set; }

    [MaxLength(128)]
    public string? RequestHash { get; set; }

    public string RequestHeadersMaskedJson { get; set; } = "{}";
    public string? ResponseHeadersMaskedJson { get; set; }
    public int? ResponseStatusCode { get; set; }
    public long DurationMs { get; set; }

    [MaxLength(100)]
    public string? ErrorCode { get; set; }

    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    public bool IsPayloadCaptured { get; set; }
    public string? RequestPayloadMaskedJson { get; set; }
    public string? ResponsePayloadMaskedJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class ApiClientStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Revoked = "Revoked";
    public static readonly string[] All = [Active, Inactive, Revoked];
}

public static class IntegrationOwnerTypes
{
    public const string ApiClient = "ApiClient";
    public const string User = "User";
    public static readonly string[] All = [ApiClient, User];
}

public static class IdempotencyKeyStatuses
{
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public static readonly string[] All = [InProgress, Completed, Failed];
}

public static class WebhookSubscriptionStatuses
{
    public const string Active = "Active";
    public const string Paused = "Paused";
    public const string Revoked = "Revoked";
    public static readonly string[] All = [Active, Paused, Revoked];
}

public static class OutboxMessageStatuses
{
    public const string Pending = "Pending";
    public const string Processing = "Processing";
    public const string Published = "Published";
    public const string DeadLetter = "DeadLetter";
    public const string Superseded = "Superseded";
    public static readonly string[] All = [Pending, Processing, Published, DeadLetter, Superseded];
}

public static class WebhookDeliveryStatuses
{
    public const string Pending = "Pending";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public static readonly string[] All = [Pending, Succeeded, Failed];
}

public static class IntegrationLogDirections
{
    public const string Inbound = "Inbound";
    public const string Outbound = "Outbound";
    public static readonly string[] All = [Inbound, Outbound];
}
