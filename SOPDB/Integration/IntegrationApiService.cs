using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

public sealed class IntegrationApiService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit,
    IWebhookSecretProtector webhookSecretProtector) : IIntegrationApiService
{
    private const int SecretIterations = 150_000;
    private const int SecretSaltBytes = 16;
    private const int SecretHashBytes = 32;

    public async Task<ApiClientSecretResult> CreateApiClientAsync(
        CreateApiClientCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.IntegrationApi,
                PermissionActions.Create))
        {
            return ApiClientSecretResult.Failure(
                "Tidak memiliki akses membuat API Client.");
        }

        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ApiClientSecretResult.Failure("Identitas actor tidak valid.");
        }

        var errors = await ValidateApiClientAsync(command, cancellationToken);
        if (errors.Count > 0)
        {
            return ApiClientSecretResult.Failure(errors.ToArray());
        }

        var now = DateTime.UtcNow;
        var plainSecret = GenerateSecret("sop_sk_");
        var client = new ApiClient
        {
            ClientId = await GenerateClientIdAsync(cancellationToken),
            Name = LimitRequired(command.Name, 200),
            Description = Limit(command.Description, 500),
            SecretHash = HashSecret(plainSecret),
            SecretHint = SecretHint(plainSecret),
            RoleId = command.RoleId,
            ScopeJson = Serialize(command.Scopes),
            AllowedIpRangesJson = Serialize(command.AllowedIpRanges ?? []),
            RateLimitPerMinute = command.RateLimitPerMinute,
            MaxRequestBodyBytes = command.MaxRequestBodyBytes,
            ValidFrom = AsUtc(command.ValidFrom) ?? now,
            ValidUntil = AsUtc(command.ValidUntil),
            CreatedAt = now,
            UpdatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedBy = actorId.Value,
            SecretRotatedAt = now
        };
        db.ApiClients.Add(client);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE_API_CLIENT",
            PermissionResources.IntegrationApi,
            client.Id.ToString(),
            $"membuat API Client {client.ClientId}.",
            after: Snapshot(client),
            isSensitive: true,
            cancellationToken: cancellationToken);

        return ApiClientSecretResult.Success(
            client.Id,
            client.ClientId,
            plainSecret,
            client.SecretHint);
    }

    public async Task<ApiClientSecretResult> RotateApiClientSecretAsync(
        Guid apiClientId,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.IntegrationApi,
                PermissionActions.Edit))
        {
            return ApiClientSecretResult.Failure(
                "Tidak memiliki akses rotasi secret API Client.");
        }

        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return ApiClientSecretResult.Failure("Identitas actor tidak valid.");
        }

        var client = await db.ApiClients.SingleOrDefaultAsync(
            x => x.Id == apiClientId,
            cancellationToken);
        if (client is null)
        {
            return ApiClientSecretResult.Failure("API Client tidak ditemukan.");
        }
        if (client.Status == ApiClientStatuses.Revoked)
        {
            return ApiClientSecretResult.Failure(
                "API Client yang sudah revoked tidak dapat dirotasi.");
        }

        var before = Snapshot(client);
        var plainSecret = GenerateSecret("sop_sk_");
        client.SecretHash = HashSecret(plainSecret);
        client.SecretHint = SecretHint(plainSecret);
        client.SecretRotatedAt = DateTime.UtcNow;
        client.UpdatedAt = DateTime.UtcNow;
        client.UpdatedBy = actorId.Value;
        client.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "ROTATE_API_CLIENT_SECRET",
            PermissionResources.IntegrationApi,
            client.Id.ToString(),
            $"rotasi secret API Client {client.ClientId}.",
            before: before,
            after: Snapshot(client),
            isSensitive: true,
            cancellationToken: cancellationToken);

        return ApiClientSecretResult.Success(
            client.Id,
            client.ClientId,
            plainSecret,
            client.SecretHint);
    }

    public async Task<AuthenticateApiClientResult> AuthenticateAsync(
        string clientId,
        string plainTextSecret,
        CancellationToken cancellationToken = default)
    {
        var client = await db.ApiClients.SingleOrDefaultAsync(
            x => x.ClientId == clientId,
            cancellationToken);
        if (client is null)
        {
            return AuthenticateApiClientResult.Failure(
                "invalid_client",
                "Client ID atau secret tidak valid.");
        }
        if (!IsUsable(client, DateTime.UtcNow, out var unusableReason))
        {
            return AuthenticateApiClientResult.Failure(
                "client_not_active",
                unusableReason);
        }
        if (!VerifySecret(plainTextSecret, client.SecretHash))
        {
            return AuthenticateApiClientResult.Failure(
                "invalid_client",
                "Client ID atau secret tidak valid.");
        }

        client.LastUsedAt = DateTime.UtcNow;
        client.Version++;
        await db.SaveChangesAsync(cancellationToken);

        var principal = BuildPrincipal(
            client,
            await ResolveIntegrationActorIdAsync(cancellationToken));
        return AuthenticateApiClientResult.Success(
            principal,
            client.Id,
            client.ClientId,
            client.RateLimitPerMinute,
            client.MaxRequestBodyBytes);
    }

    public async Task<AuthenticateApiClientResult> CreatePrincipalAsync(
        Guid apiClientId,
        CancellationToken cancellationToken = default)
    {
        var client = await db.ApiClients.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == apiClientId,
            cancellationToken);
        if (client is null)
        {
            return AuthenticateApiClientResult.Failure(
                "invalid_token",
                "Token API tidak valid.");
        }
        if (!IsUsable(client, DateTime.UtcNow, out var unusableReason))
        {
            return AuthenticateApiClientResult.Failure(
                "client_not_active",
                unusableReason);
        }

        return AuthenticateApiClientResult.Success(
            BuildPrincipal(
                client,
                await ResolveIntegrationActorIdAsync(cancellationToken)),
            client.Id,
            client.ClientId,
            client.RateLimitPerMinute,
            client.MaxRequestBodyBytes);
    }

    public async Task<IdempotencyReservationResult> ReserveIdempotencyKeyAsync(
        IdempotencyReservationCommand command,
        CancellationToken cancellationToken = default)
    {
        var ownerType = LimitRequired(command.OwnerType, 30);
        var ownerId = LimitRequired(command.OwnerId, 64);
        var key = LimitRequired(command.Key, 200);
        var method = LimitRequired(command.Method.Trim().ToUpperInvariant(), 12);
        var path = LimitRequired(command.RequestPath, 500);
        var requestHash = LimitRequired(command.RequestHash, 128);
        if (!IntegrationOwnerTypes.All.Contains(ownerType) ||
            string.IsNullOrWhiteSpace(ownerId) ||
            string.IsNullOrWhiteSpace(key) ||
            string.IsNullOrWhiteSpace(method) ||
            string.IsNullOrWhiteSpace(path) ||
            string.IsNullOrWhiteSpace(requestHash))
        {
            return IdempotencyReservationResult.Failure(
                "invalid_idempotency_key",
                "Owner, key, method, path, dan request hash wajib valid.");
        }

        var now = DateTime.UtcNow;
        var existing = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(
            x => x.OwnerType == ownerType &&
                 x.OwnerId == ownerId &&
                 x.Key == key,
            cancellationToken);
        if (existing is not null)
        {
            if (!string.Equals(
                    existing.RequestHash,
                    requestHash,
                    StringComparison.OrdinalIgnoreCase) || existing.Method != method || existing.RequestPath != path)
            {
                return IdempotencyReservationResult.Failure(
                    "idempotency_conflict",
                    "Idempotency-Key sudah dipakai untuk payload berbeda.");
            }
            if (existing.Status is IdempotencyKeyStatuses.Completed or IdempotencyKeyStatuses.Failed)
            {
                return IdempotencyReservationResult.Replay(
                    existing.Id,
                    existing.ResponseStatusCode,
                    existing.ResponseBodyJson);
            }

            return IdempotencyReservationResult.Failure(
                "idempotency_in_progress",
                "Request dengan Idempotency-Key ini masih diproses.");
        }

        var reservation = new IdempotencyKey
        {
            OwnerType = ownerType,
            OwnerId = ownerId,
            Key = key,
            Method = method,
            RequestPath = path,
            RequestHash = requestHash,
            Status = IdempotencyKeyStatuses.InProgress,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = AsUtc(command.ExpiresAt) ?? now.AddHours(24)
        };
        db.IdempotencyKeys.Add(reservation);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException exception) when (DatabaseFailure.IsUniqueViolation(exception) && db.Database.CurrentTransaction is null)
        {
            db.Entry(reservation).State = EntityState.Detached;
            var winner = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == ownerType && x.OwnerId == ownerId && x.Key == key, cancellationToken);
            if (winner is null) throw;
            if (!string.Equals(winner.RequestHash, requestHash, StringComparison.OrdinalIgnoreCase) || winner.Method != method || winner.RequestPath != path)
                return IdempotencyReservationResult.Failure("idempotency_conflict", "Idempotency-Key sudah dipakai untuk request berbeda.");
            return winner.Status is IdempotencyKeyStatuses.Completed or IdempotencyKeyStatuses.Failed
                ? IdempotencyReservationResult.Replay(winner.Id, winner.ResponseStatusCode, winner.ResponseBodyJson)
                : IdempotencyReservationResult.Failure("idempotency_in_progress", "Request dengan Idempotency-Key ini masih diproses.");
        }
        return IdempotencyReservationResult.Reserved(reservation.Id);
    }

    public async Task CompleteIdempotencyKeyAsync(
        CompleteIdempotencyCommand command,
        CancellationToken cancellationToken = default)
    {
        var key = await db.IdempotencyKeys.SingleOrDefaultAsync(
            x => x.Id == command.Id,
            cancellationToken);
        if (key is null)
        {
            return;
        }

        key.ResponseStatusCode = command.ResponseStatusCode;
        key.ResponseBodyJson = Limit(command.ResponseBodyJson, 32_768);
        key.Status = command.Succeeded
            ? IdempotencyKeyStatuses.Completed
            : IdempotencyKeyStatuses.Failed;
        key.Resource = Limit(command.Resource, 50);
        key.EntityId = Limit(command.EntityId, 100);
        key.CompletedAt = DateTime.UtcNow;
        key.LastSeenAt = DateTime.UtcNow;
        key.Version++;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<WebhookSubscriptionSecretResult> CreateWebhookSubscriptionAsync(
        CreateWebhookSubscriptionCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.IntegrationApi,
                PermissionActions.Create))
        {
            return WebhookSubscriptionSecretResult.Failure(
                "Tidak memiliki akses membuat Webhook Subscription.");
        }

        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return WebhookSubscriptionSecretResult.Failure(
                "Identitas actor tidak valid.");
        }
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return WebhookSubscriptionSecretResult.Failure("Nama webhook wajib diisi.");
        }
        if (command.EndpointUrl.Scheme != Uri.UriSchemeHttps)
        {
            return WebhookSubscriptionSecretResult.Failure(
                "Endpoint webhook wajib HTTPS.");
        }
        if (command.EventTypes.Count == 0)
        {
            return WebhookSubscriptionSecretResult.Failure(
                "Webhook wajib memiliki minimal satu event type.");
        }
        if (!await db.ApiClients.AnyAsync(
                x => x.Id == command.ApiClientId &&
                     x.Status == ApiClientStatuses.Active,
                cancellationToken))
        {
            return WebhookSubscriptionSecretResult.Failure(
                "API Client aktif tidak ditemukan.");
        }

        var now = DateTime.UtcNow;
        var plainSecret = GenerateSecret("sop_whsec_");
        var protectedSecret = webhookSecretProtector.Protect(plainSecret);
        var subscription = new WebhookSubscription
        {
            ApiClientId = command.ApiClientId,
            Code = await GenerateWebhookCodeAsync(cancellationToken),
            Name = LimitRequired(command.Name, 200),
            EndpointUrl = LimitRequired(command.EndpointUrl.ToString(), 1000),
            EventTypesJson = Serialize(command.EventTypes),
            FilterJson = string.IsNullOrWhiteSpace(command.FilterJson)
                ? "{}"
                : command.FilterJson,
            SecretHash = protectedSecret.Hash,
            SigningSecretEncrypted = protectedSecret.Ciphertext,
            SigningSecretKeyReference = protectedSecret.EncryptionKeyReference,
            SecretHint = protectedSecret.Hint,
            IncludePayload = command.IncludePayload,
            CreatedAt = now,
            UpdatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedBy = actorId.Value
        };
        db.WebhookSubscriptions.Add(subscription);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE_WEBHOOK_SUBSCRIPTION",
            PermissionResources.IntegrationApi,
            subscription.Id.ToString(),
            $"membuat Webhook Subscription {subscription.Code}.",
            after: Snapshot(subscription),
            isSensitive: true,
            cancellationToken: cancellationToken);

        return WebhookSubscriptionSecretResult.Success(
            subscription.Id,
            subscription.Code,
            plainSecret,
            subscription.SecretHint);
    }

    public async Task<IntegrationEventResult> EnqueueOutboxMessageAsync(
        EnqueueIntegrationEventCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.EventType) ||
            string.IsNullOrWhiteSpace(command.AggregateResource) ||
            string.IsNullOrWhiteSpace(command.AggregateId))
        {
            return IntegrationEventResult.Failure(
                "Event type, aggregate resource, dan aggregate id wajib diisi.");
        }

        if (DomainIntegrationEvents.ExpectedResource(command.EventType.Trim()) is { } expectedResource &&
            !command.AggregateResource.Trim().Equals(expectedResource, StringComparison.OrdinalIgnoreCase))
            return IntegrationEventResult.Failure("Event type tidak sesuai dengan resource dokumen sumber.");

        if (DomainIntegrationEvents.ExpectedResource(command.EventType.Trim()) is not null)
            return IntegrationEventResult.Failure("Domain events are produced by the audited document transaction. Use its normal business action.");

        if (command.EventType.Trim().Length > 120 || command.AggregateResource.Trim().Length > 50 || command.AggregateId.Trim().Length > 100 ||
            command.PayloadJson?.Length > 32768 || command.HeadersJson?.Length > 32768)
            return IntegrationEventResult.Failure("Integration event fields exceed the supported size. The event was not truncated or queued.");
        try
        {
            using var payload = JsonDocument.Parse(string.IsNullOrWhiteSpace(command.PayloadJson) ? "{}" : command.PayloadJson);
            using var headers = JsonDocument.Parse(string.IsNullOrWhiteSpace(command.HeadersJson) ? "{}" : command.HeadersJson);
            if (headers.RootElement.ValueKind != JsonValueKind.Object)
                return IntegrationEventResult.Failure("Integration event headers must be a JSON object.");
        }
        catch (JsonException) { return IntegrationEventResult.Failure("Integration event payload and headers must contain valid JSON."); }

        var message = new OutboxMessage
        {
            EventId = Guid.NewGuid().ToString("N"),
            EventType = DomainIntegrationEvents.Definitions.FirstOrDefault(x => x.EventType.Equals(command.EventType.Trim(), StringComparison.OrdinalIgnoreCase))?.EventType ?? LimitRequired(command.EventType, 120),
            AggregateResource = DomainIntegrationEvents.ExpectedResource(command.EventType.Trim()) ?? LimitRequired(command.AggregateResource, 50),
            AggregateId = LimitRequired(command.AggregateId, 100),
            AggregateVersion = command.AggregateVersion < 1
                ? 1
                : command.AggregateVersion,
            PayloadJson = string.IsNullOrWhiteSpace(command.PayloadJson)
                ? "{}"
                : LimitRequired(command.PayloadJson, 32_768),
            HeadersJson = string.IsNullOrWhiteSpace(command.HeadersJson)
                ? "{}"
                : LimitRequired(command.HeadersJson, 32_768),
            CorrelationId = Limit(command.CorrelationId, 100),
            AvailableAt = AsUtc(command.AvailableAt) ?? DateTime.UtcNow
        };
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
        return IntegrationEventResult.Success(message.Id, message.EventId);
    }

    public async Task<WebhookDeliveryResult> RecordWebhookDeliveryAsync(
        RecordWebhookDeliveryCommand command,
        CancellationToken cancellationToken = default)
    {
        var subscription = await db.WebhookSubscriptions.SingleOrDefaultAsync(
            x => x.Id == command.WebhookSubscriptionId,
            cancellationToken);
        var message = await db.OutboxMessages.SingleOrDefaultAsync(
            x => x.Id == command.OutboxMessageId,
            cancellationToken);
        if (subscription is null || message is null)
        {
            return WebhookDeliveryResult.Failure(
                "Webhook Subscription atau Outbox Message tidak ditemukan.");
        }

        var attempt = await db.WebhookDeliveries.CountAsync(
            x => x.WebhookSubscriptionId == subscription.Id &&
                 x.OutboxMessageId == message.Id,
            cancellationToken) + 1;
        var currentCycleAttempt = await CurrentCycleDeliveries(
            message,
            subscription.Id).CountAsync(cancellationToken) + 1;
        var succeeded = command.ResponseStatusCode is >= 200 and < 300 &&
            string.IsNullOrWhiteSpace(command.ErrorMessage);
        var now = DateTime.UtcNow;
        var delivery = new WebhookDelivery
        {
            WebhookSubscriptionId = subscription.Id,
            OutboxMessageId = message.Id,
            AttemptNumber = attempt,
            Status = succeeded
                ? WebhookDeliveryStatuses.Succeeded
                : WebhookDeliveryStatuses.Failed,
            ResponseStatusCode = command.ResponseStatusCode,
            ResponseBodyMasked = Limit(command.ResponseBodyMasked, 32_768),
            ErrorMessage = Limit(command.ErrorMessage, 1000),
            NextRetryAt = AsUtc(command.NextRetryAt),
            SentAt = now,
            CompletedAt = now
        };
        db.WebhookDeliveries.Add(delivery);

        message.AttemptCount = Math.Max(message.AttemptCount, currentCycleAttempt);
        message.LastAttemptAt = now;
        message.LastError = delivery.ErrorMessage;
        message.Status = succeeded
            ? OutboxMessageStatuses.Published
            : command.NextRetryAt.HasValue
                ? OutboxMessageStatuses.Pending
                : OutboxMessageStatuses.DeadLetter;
        subscription.LastDeliveryAt = now;
        subscription.FailureCount = succeeded ? 0 : subscription.FailureCount + 1;
        subscription.LastError = succeeded ? null : delivery.ErrorMessage;
        subscription.UpdatedAt = now;
        subscription.Version++;

        await db.SaveChangesAsync(cancellationToken);
        return WebhookDeliveryResult.Success(delivery.Id);
    }

    public async Task<WebhookDeliveryResult> RetryWebhookOutboxAsync(
        RetryWebhookOutboxCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.IntegrationApi,
                PermissionActions.Edit))
        {
            return WebhookDeliveryResult.Failure(
                "Tidak memiliki akses manual retry webhook.");
        }

        using var lease = await WebhookOperationGate.EnterAsync(db, cancellationToken);
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null;
        try
        {
        var message = await db.OutboxMessages.SingleOrDefaultAsync(
            x => x.Id == command.OutboxMessageId,
            cancellationToken);
        if (message is null)
        {
            return WebhookDeliveryResult.Failure(
                "Outbox Message tidak ditemukan.");
        }
        await db.Entry(message).ReloadAsync(cancellationToken);
        if (message.Status == OutboxMessageStatuses.Pending && message.ManualRetryCount > 0)
        {
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return WebhookDeliveryResult.Success(message.Id);
        }
        if (message.Status != OutboxMessageStatuses.DeadLetter)
        {
            return WebhookDeliveryResult.Failure(
                "Hanya outbox DeadLetter yang dapat diretry manual.");
        }

        var before = Snapshot(message);
        var now = DateTime.UtcNow;
        message.Status = OutboxMessageStatuses.Pending;
        message.AvailableAt = now;
        message.LockedUntil = null;
        message.LastError = null;
        message.AttemptCount = 0;
        message.LastManualRetryAt = now;
        message.ManualRetryCount++;
        await audit.WriteAsync(
            principal,
            "RETRY_WEBHOOK_OUTBOX",
            PermissionResources.IntegrationApi,
            message.Id.ToString(),
            $"manual retry webhook outbox {message.EventId}.",
            before,
            Snapshot(message),
            correlationId: message.CorrelationId,
            cancellationToken: cancellationToken);

        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return WebhookDeliveryResult.Success(message.Id);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task<long> WriteIntegrationLogAsync(
        WriteIntegrationLogCommand command,
        CancellationToken cancellationToken = default)
    {
        var log = new IntegrationLog
        {
            Direction = IntegrationLogDirections.All.Contains(command.Direction)
                ? command.Direction
                : IntegrationLogDirections.Inbound,
            ApiClientId = command.ApiClientId,
            UserId = command.UserId,
            Method = LimitRequired(command.Method.ToUpperInvariant(), 12),
            Path = LimitRequired(command.Path, 500),
            CorrelationId = LimitRequired(command.CorrelationId, 100),
            IdempotencyKey = Limit(command.IdempotencyKey, 200),
            Resource = Limit(command.Resource, 50),
            Action = Limit(command.Action, 50),
            RequestHash = Limit(command.RequestHash, 128),
            RequestHeadersMaskedJson = MaskJson(command.RequestHeadersMaskedJson),
            ResponseHeadersMaskedJson = MaskJson(command.ResponseHeadersMaskedJson),
            ResponseStatusCode = command.ResponseStatusCode,
            DurationMs = Math.Max(0, command.DurationMs),
            ErrorCode = Limit(command.ErrorCode, 100),
            ErrorMessage = Limit(command.ErrorMessage, 1000),
            IsPayloadCaptured = command.IsPayloadCaptured,
            RequestPayloadMaskedJson = command.IsPayloadCaptured
                ? MaskJson(command.RequestPayloadMaskedJson)
                : null,
            ResponsePayloadMaskedJson = command.IsPayloadCaptured
                ? MaskJson(command.ResponsePayloadMaskedJson)
                : null
        };
        db.IntegrationLogs.Add(log);
        await db.SaveChangesAsync(cancellationToken);
        return log.Id;
    }

    public static string HashSecret(string secret)
    {
        var salt = RandomNumberGenerator.GetBytes(SecretSaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            secret,
            salt,
            SecretIterations,
            HashAlgorithmName.SHA256,
            SecretHashBytes);
        return string.Join(
            '$',
            "PBKDF2-SHA256",
            SecretIterations.ToString(),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));
    }

    private static bool VerifySecret(string secret, string storedHash)
    {
        var parts = storedHash.Split('$');
        if (parts.Length != 4 ||
            parts[0] != "PBKDF2-SHA256" ||
            !int.TryParse(parts[1], out var iterations))
        {
            return false;
        }

        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(
            secret,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    private async Task<IReadOnlyList<string>> ValidateApiClientAsync(
        CreateApiClientCommand command,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            errors.Add("Nama API Client wajib diisi.");
        }
        if (command.RateLimitPerMinute is < 1 or > 10_000)
        {
            errors.Add("Rate limit API Client harus 1 sampai 10000 request/menit.");
        }
        if (command.MaxRequestBodyBytes is < 1024 or > 20_971_520)
        {
            errors.Add("Maksimum request body harus 1 KB sampai 20 MB.");
        }
        if (command.ValidFrom.HasValue &&
            command.ValidUntil.HasValue &&
            AsUtc(command.ValidUntil) <= AsUtc(command.ValidFrom))
        {
            errors.Add("Valid until harus lebih besar dari valid from.");
        }
        if (!await db.Roles.AnyAsync(
                x => x.Id == command.RoleId && !x.IsDeleted,
                cancellationToken))
        {
            errors.Add("Role API Client tidak ditemukan.");
        }
        if (command.Scopes.Count == 0)
        {
            errors.Add("API Client wajib memiliki minimal satu scope.");
        }
        return errors;
    }

    private async Task<string> GenerateClientIdAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = $"sop_cli_{Base64Url(RandomNumberGenerator.GetBytes(12))}";
            if (!await db.ApiClients.AnyAsync(
                    x => x.ClientId == candidate,
                    cancellationToken))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Gagal membuat Client ID unik.");
    }

    private async Task<string> GenerateWebhookCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = $"WH{RandomNumberGenerator.GetInt32(1, 999_999):000000}";
            if (!await db.WebhookSubscriptions.AnyAsync(
                    x => x.Code == candidate,
                    cancellationToken))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Gagal membuat kode webhook unik.");
    }

    private async Task<Guid?> ResolveIntegrationActorIdAsync(
        CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == UserStatuses.Active)
            .OrderByDescending(x => x.IsBuiltinAdmin)
            .ThenBy(x => x.CreatedAt)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync(cancellationToken);

    private static ClaimsPrincipal BuildPrincipal(
        ApiClient client,
        Guid? actorUserId)
    {
        var claims = new List<Claim>
        {
            new(IntegrationClaimTypes.ApiClientId, client.Id.ToString()),
            new(IntegrationClaimTypes.ApiClientKey, client.ClientId),
            new(ClaimTypes.Name, client.Name)
        };
        if (actorUserId.HasValue)
        {
            claims.Add(new Claim(
                ClaimTypes.NameIdentifier,
                actorUserId.Value.ToString()));
        }
        foreach (var scope in DeserializeScopes(client.ScopeJson))
        {
            claims.Add(new Claim(IntegrationClaimTypes.ApiScope, scope));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "SOP_API"));
    }

    private static IReadOnlyList<string> DeserializeScopes(string scopeJson)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(scopeJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool IsUsable(
        ApiClient client,
        DateTime now,
        out string reason)
    {
        if (client.Status != ApiClientStatuses.Active)
        {
            reason = "API Client tidak aktif.";
            return false;
        }
        if (client.ValidFrom > now)
        {
            reason = "API Client belum masuk masa berlaku.";
            return false;
        }
        if (client.ValidUntil.HasValue && client.ValidUntil <= now)
        {
            reason = "API Client sudah kedaluwarsa.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static string GenerateSecret(string prefix) =>
        prefix + Base64Url(RandomNumberGenerator.GetBytes(32));

    private static string SecretHint(string secret) =>
        secret.Length <= 4 ? secret : $"...{secret[^4..]}";

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var idValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(idValue, out var userId)
            ? userId
            : null;
    }

    private static DateTime? AsUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }
        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private static string Serialize(IReadOnlyCollection<string> values) =>
        JsonSerializer.Serialize(
            values
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray());

    private static string? Limit(string? value, int maximumLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }
        return trimmed.Length <= maximumLength
            ? trimmed
            : trimmed[..maximumLength];
    }

    private static string LimitRequired(string value, int maximumLength) =>
        Limit((string?)value, maximumLength) ?? string.Empty;

    private static string MaskJson(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "{}";
        }

        var limited = Limit(value, 32_768) ?? "{}";
        return limited
            .Replace("password", "p***word", StringComparison.OrdinalIgnoreCase)
            .Replace("secret", "s***et", StringComparison.OrdinalIgnoreCase)
            .Replace("token", "t***en", StringComparison.OrdinalIgnoreCase)
            .Replace("apiKey", "a***ey", StringComparison.OrdinalIgnoreCase)
            .Replace("authorization", "a***ion", StringComparison.OrdinalIgnoreCase);
    }

    private static object Snapshot(ApiClient client) => new
    {
        client.Id,
        client.ClientId,
        client.Name,
        client.RoleId,
        client.ScopeJson,
        client.AllowedIpRangesJson,
        client.RateLimitPerMinute,
        client.MaxRequestBodyBytes,
        client.ValidFrom,
        client.ValidUntil,
        client.Status,
        client.SecretHint,
        client.Version
    };

    private static object Snapshot(OutboxMessage message) => new
    {
        message.Id,
        message.EventId,
        message.EventType,
        message.AggregateResource,
        message.AggregateId,
        message.Status,
        message.AttemptCount,
        message.ManualRetryCount,
        message.LastManualRetryAt,
        message.AvailableAt,
        message.LastError
    };

    private static object Snapshot(WebhookSubscription subscription) => new
    {
        subscription.Id,
        subscription.ApiClientId,
        subscription.Code,
        subscription.Name,
        subscription.EndpointUrl,
        subscription.EventTypesJson,
        subscription.Status,
        subscription.IncludePayload,
        subscription.SigningSecretKeyReference,
        subscription.SecretHint,
        subscription.Version
    };

    private IQueryable<WebhookDelivery> CurrentCycleDeliveries(
        OutboxMessage message,
        Guid? subscriptionId = null)
    {
        var query = db.WebhookDeliveries.Where(x =>
            x.OutboxMessageId == message.Id);
        if (subscriptionId.HasValue)
        {
            query = query.Where(x =>
                x.WebhookSubscriptionId == subscriptionId.Value);
        }
        if (message.LastManualRetryAt.HasValue)
        {
            var cycleStartedAt = message.LastManualRetryAt.Value;
            query = query.Where(x => x.CreatedAt >= cycleStartedAt);
        }
        return query;
    }
}
