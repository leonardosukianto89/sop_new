using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

public sealed class WebhookDeliveryProcessor(
    ApplicationDbContext db,
    IWebhookSecretProtector webhookSecretProtector,
    IHttpClientFactory httpClientFactory,
    IOptions<WebhookDeliveryOptions> options,
    ILogger<WebhookDeliveryProcessor> logger)
{
    public const string HttpClientName = "SOP.Integration.WebhookDelivery";

    private static readonly JsonSerializerOptions JsonOptions = new(
        JsonSerializerDefaults.Web);

    private WebhookDeliveryOptions Options => options.Value;

    public async Task<int> ProcessOnceAsync(
        CancellationToken cancellationToken = default)
    {
        using var lease = await WebhookOperationGate.EnterAsync(db, cancellationToken);
        var now = DateTime.UtcNow;
        var batch = await db.OutboxMessages
            .Where(x => (x.Status == OutboxMessageStatuses.Pending ||
                         x.Status == OutboxMessageStatuses.Processing && x.LockedUntil != null && x.LockedUntil <= now) &&
                        x.AvailableAt <= now &&
                        (x.LockedUntil == null || x.LockedUntil <= now))
            .OrderBy(x => x.AggregateResource)
            .ThenBy(x => x.AggregateId)
            .ThenBy(x => x.OccurredAt)
            .Take(Options.EffectiveBatchSize)
            .ToListAsync(cancellationToken);

        var deliveries = 0;
        foreach (var message in batch)
        {
            // Another scoped command may have changed this event since this
            // context first loaded it. The gate protects the reload and claim.
            await db.Entry(message).ReloadAsync(cancellationToken);
            if (message.Status != OutboxMessageStatuses.Pending &&
                !(message.Status == OutboxMessageStatuses.Processing && message.LockedUntil <= now)) continue;
            if (message.AvailableAt > now || message.LockedUntil > now) continue;
            deliveries += await ProcessMessageAsync(
                message,
                cancellationToken);
        }

        return deliveries;
    }

    private async Task<int> ProcessMessageAsync(
        OutboxMessage message,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        message.Status = OutboxMessageStatuses.Processing;
        message.LockedUntil = now.AddMinutes(5);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            if (DomainIntegrationEvents.ExpectedResource(message.EventType) is not null &&
                !await DomainIntegrationEventFacts.IsVerifiedAsync(db, message, cancellationToken))
            {
                message.Status = OutboxMessageStatuses.DeadLetter;
                message.LockedUntil = null;
                message.LastError = "The event does not match a committed source audit/version. Reconcile the source before delivery.";
                await db.SaveChangesAsync(cancellationToken);
                return 0;
            }
            var subscriptions = await db.WebhookSubscriptions
                .Where(x => x.Status == WebhookSubscriptionStatuses.Active &&
                            x.ValidFrom <= now &&
                            (x.ValidUntil == null || x.ValidUntil > now))
                .OrderBy(x => x.Code)
                .ToListAsync(cancellationToken);
            var matchingSubscriptions = subscriptions
                .Where(x => MatchesEvent(x, message.EventType))
                .ToList();

            if (matchingSubscriptions.Count == 0)
            {
                MarkPublished(message, now);
                await db.SaveChangesAsync(cancellationToken);
                return 0;
            }

            var attempted = 0;
            foreach (var subscription in matchingSubscriptions)
            {
                if (await HasSucceededAsync(
                        subscription.Id,
                        message.Id,
                        cancellationToken))
                {
                    continue;
                }

                var priorAttemptsInCycle = await CurrentCycleDeliveries(
                    message,
                    subscription.Id).CountAsync(cancellationToken);
                if (priorAttemptsInCycle >= Options.EffectiveMaxAttempts)
                {
                    continue;
                }

                var attemptNumber = await db.WebhookDeliveries.CountAsync(
                    x => x.WebhookSubscriptionId == subscription.Id &&
                         x.OutboxMessageId == message.Id,
                    cancellationToken) + 1;
                var delivery = await DeliverAsync(
                    subscription,
                    message,
                    attemptNumber,
                    priorAttemptsInCycle + 1,
                    cancellationToken);
                db.WebhookDeliveries.Add(delivery);
                UpdateSubscriptionAfterDelivery(
                    subscription,
                    delivery,
                    DateTime.UtcNow);
                await db.SaveChangesAsync(cancellationToken);
                attempted++;
            }

            await UpdateOutboxStatusAsync(
                message,
                matchingSubscriptions,
                DateTime.UtcNow,
                cancellationToken);
            return attempted;
        }
        catch (Exception exception)
            when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                exception,
                "Gagal memproses outbox webhook {EventId}.",
                message.EventId);
            message.Status = OutboxMessageStatuses.Pending;
            message.LockedUntil = null;
            message.LastAttemptAt = DateTime.UtcNow;
            message.LastError = Limit(exception.Message, 1000);
            message.AvailableAt = DateTime.UtcNow.AddSeconds(
                Options.EffectiveInitialRetrySeconds);
            await db.SaveChangesAsync(CancellationToken.None);
            return 0;
        }
    }

    private async Task<WebhookDelivery> DeliverAsync(
        WebhookSubscription subscription,
        OutboxMessage message,
        int attemptNumber,
        int cycleAttemptNumber,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var bodyJson = BuildBodyJson(subscription, message);
        var requestHeaders = new SortedDictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        var timestamp = DateTimeOffset.UtcNow
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);
        requestHeaders["Content-Type"] = "application/json";
        requestHeaders["User-Agent"] = Options.UserAgent;
        requestHeaders["X-Correlation-ID"] =
            message.CorrelationId ?? message.EventId;
        requestHeaders["X-SOP-Aggregate-Id"] = message.AggregateId;
        requestHeaders["X-SOP-Aggregate-Resource"] =
            message.AggregateResource;
        requestHeaders["X-SOP-Event-Id"] = message.EventId;
        requestHeaders["X-SOP-Event-Type"] = message.EventType;
        requestHeaders["X-SOP-Subscription-Id"] = subscription.Id.ToString();
        requestHeaders["X-SOP-Timestamp"] = timestamp;

        string signature;
        try
        {
            var secret = webhookSecretProtector.Unprotect(
                subscription.SigningSecretEncrypted,
                subscription.SigningSecretKeyReference);
            signature = Sign(
                secret,
                $"{timestamp}.{message.EventId}.{bodyJson}");
        }
        catch (Exception exception)
        {
            var failedDelivery = CreateFailedDelivery(
                subscription,
                message,
                attemptNumber,
                cycleAttemptNumber,
                requestHeaders,
                "Webhook signing secret belum siap. Rotasi secret webhook untuk membuat secret signing terenkripsi.",
                now);
            await WriteLogAsync(
                subscription,
                message,
                bodyJson,
                requestHeaders,
                null,
                null,
                0,
                "webhook_secret_unavailable",
                exception.Message,
                cancellationToken);
            return failedDelivery;
        }

        requestHeaders["X-SOP-Signature"] = "v1=[masked]";

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var timeoutCts = CancellationTokenSource
                .CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(
                Options.EffectiveDeliveryTimeoutSeconds));

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                subscription.EndpointUrl);
            request.Content = new StringContent(
                bodyJson,
                Encoding.UTF8,
                "application/json");
            AddHeaders(
                request.Headers,
                message,
                subscription.Id,
                timestamp,
                signature,
                Options.UserAgent);

            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);
            var responseBody = await response.Content.ReadAsStringAsync(
                timeoutCts.Token);
            stopwatch.Stop();

            var succeeded = response.IsSuccessStatusCode;
            var delivery = new WebhookDelivery
            {
                WebhookSubscriptionId = subscription.Id,
                OutboxMessageId = message.Id,
                AttemptNumber = attemptNumber,
                Status = succeeded
                    ? WebhookDeliveryStatuses.Succeeded
                    : WebhookDeliveryStatuses.Failed,
                RequestHeadersJson = SerializeHeaders(requestHeaders),
                ResponseStatusCode = (int)response.StatusCode,
                ResponseBodyMasked = MaskPayload(responseBody),
                ErrorMessage = succeeded
                    ? null
                    : Limit(
                        $"Webhook returned HTTP {(int)response.StatusCode} {response.ReasonPhrase}.",
                        1000),
                NextRetryAt = succeeded
                    ? null
                    : NextRetryAt(cycleAttemptNumber, now),
                SentAt = now,
                CompletedAt = DateTime.UtcNow,
                CreatedAt = now
            };

            await WriteLogAsync(
                subscription,
                message,
                bodyJson,
                requestHeaders,
                response,
                responseBody,
                stopwatch.ElapsedMilliseconds,
                succeeded ? null : "webhook_delivery_failed",
                delivery.ErrorMessage,
                cancellationToken);
            return delivery;
        }
        catch (Exception exception)
            when (!cancellationToken.IsCancellationRequested)
        {
            stopwatch.Stop();
            var delivery = CreateFailedDelivery(
                subscription,
                message,
                attemptNumber,
                cycleAttemptNumber,
                requestHeaders,
                exception.Message,
                now);
            await WriteLogAsync(
                subscription,
                message,
                bodyJson,
                requestHeaders,
                null,
                null,
                stopwatch.ElapsedMilliseconds,
                "webhook_delivery_exception",
                exception.Message,
                cancellationToken);
            return delivery;
        }
    }

    private async Task UpdateOutboxStatusAsync(
        OutboxMessage message,
        IReadOnlyList<WebhookSubscription> matchingSubscriptions,
        DateTime now,
        CancellationToken cancellationToken)
    {
        DateTime? nextRetry = null;
        string? lastError = null;
        var allSucceeded = true;
        var maxAttempt = 0;

        foreach (var subscription in matchingSubscriptions)
        {
            var deliveries = await CurrentCycleDeliveries(message, subscription.Id)
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.AttemptNumber)
                .ToListAsync(cancellationToken);
            maxAttempt = Math.Max(maxAttempt, deliveries.Count);

            if (await HasSucceededAsync(
                    subscription.Id,
                    message.Id,
                    cancellationToken))
            {
                continue;
            }

            allSucceeded = false;
            var latest = deliveries.FirstOrDefault();
            lastError = latest?.ErrorMessage ?? lastError;
            if (latest?.NextRetryAt is not null)
            {
                nextRetry = nextRetry is null || latest.NextRetryAt < nextRetry
                    ? latest.NextRetryAt
                    : nextRetry;
            }
        }

        message.AttemptCount = maxAttempt;
        message.LastAttemptAt = now;
        message.LockedUntil = null;
        if (allSucceeded)
        {
            MarkPublished(message, now);
        }
        else if (nextRetry.HasValue)
        {
            message.Status = OutboxMessageStatuses.Pending;
            message.AvailableAt = nextRetry.Value;
            message.LastError = Limit(lastError, 1000);
        }
        else
        {
            message.Status = OutboxMessageStatuses.DeadLetter;
            message.LastError = Limit(
                lastError ??
                "Webhook delivery mencapai batas maksimum percobaan.",
                1000);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void MarkPublished(OutboxMessage message, DateTime now)
    {
        message.Status = OutboxMessageStatuses.Published;
        message.LockedUntil = null;
        message.LastAttemptAt = now;
        message.LastError = null;
    }

    private void UpdateSubscriptionAfterDelivery(
        WebhookSubscription subscription,
        WebhookDelivery delivery,
        DateTime now)
    {
        var succeeded = delivery.Status == WebhookDeliveryStatuses.Succeeded;
        subscription.LastDeliveryAt = now;
        subscription.FailureCount = succeeded
            ? 0
            : subscription.FailureCount + 1;
        subscription.LastError = succeeded
            ? null
            : Limit(delivery.ErrorMessage, 1000);
        subscription.UpdatedAt = now;
        subscription.Version++;
    }

    private WebhookDelivery CreateFailedDelivery(
        WebhookSubscription subscription,
        OutboxMessage message,
        int attemptNumber,
        int cycleAttemptNumber,
        SortedDictionary<string, string> requestHeaders,
        string errorMessage,
        DateTime now) =>
        new()
        {
            WebhookSubscriptionId = subscription.Id,
            OutboxMessageId = message.Id,
            AttemptNumber = attemptNumber,
            Status = WebhookDeliveryStatuses.Failed,
            RequestHeadersJson = SerializeHeaders(requestHeaders),
            ErrorMessage = Limit(errorMessage, 1000),
            NextRetryAt = NextRetryAt(cycleAttemptNumber, now),
            SentAt = now,
            CompletedAt = DateTime.UtcNow,
            CreatedAt = now
        };

    private DateTime? NextRetryAt(int attemptNumber, DateTime now)
    {
        if (attemptNumber >= Options.EffectiveMaxAttempts)
        {
            return null;
        }

        var multiplier = Math.Pow(2, Math.Max(0, attemptNumber - 1));
        var delaySeconds = Math.Min(
            Options.EffectiveMaxRetrySeconds,
            (int)Math.Ceiling(
                Options.EffectiveInitialRetrySeconds * multiplier));
        return now.AddSeconds(delaySeconds);
    }

    private static void AddHeaders(
        HttpRequestHeaders headers,
        OutboxMessage message,
        Guid subscriptionId,
        string timestamp,
        string signature,
        string userAgent)
    {
        headers.TryAddWithoutValidation("User-Agent", userAgent);
        headers.TryAddWithoutValidation(
            "X-Correlation-ID",
            message.CorrelationId ?? message.EventId);
        headers.TryAddWithoutValidation("X-SOP-Event-Id", message.EventId);
        headers.TryAddWithoutValidation("X-SOP-Event-Type", message.EventType);
        headers.TryAddWithoutValidation("X-SOP-Subscription-Id", subscriptionId.ToString());
        headers.TryAddWithoutValidation(
            "X-SOP-Aggregate-Resource",
            message.AggregateResource);
        headers.TryAddWithoutValidation(
            "X-SOP-Aggregate-Id",
            message.AggregateId);
        headers.TryAddWithoutValidation("X-SOP-Timestamp", timestamp);
        headers.TryAddWithoutValidation("X-SOP-Signature", $"v1={signature}");
    }

    private static string Sign(string secret, string value)
    {
        var secretBytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            return Convert.ToHexString(
                    HMACSHA256.HashData(
                        secretBytes,
                        Encoding.UTF8.GetBytes(value)))
                .ToLowerInvariant();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secretBytes);
        }
    }

    private string BuildBodyJson(
        WebhookSubscription subscription,
        OutboxMessage message)
    {
        var envelope = new SortedDictionary<string, object?>
        {
            ["aggregate"] = new SortedDictionary<string, object?>
            {
                ["id"] = message.AggregateId,
                ["resource"] = message.AggregateResource,
                ["version"] = message.AggregateVersion
            },
            ["correlationId"] = message.CorrelationId,
            ["eventId"] = message.EventId,
            ["eventType"] = message.EventType,
            ["headers"] = ParseJson(message.HeadersJson, "{}"),
            ["occurredAt"] = DomainIntegrationEvents.CanonicalUtc(message.OccurredAt),
            ["payload"] = subscription.IncludePayload
                ? ParseJson(message.PayloadJson, "{}")
                : null
        };
        return JsonSerializer.Serialize(envelope, JsonOptions);
    }

    private async Task WriteLogAsync(
        WebhookSubscription subscription,
        OutboxMessage message,
        string requestBodyJson,
        SortedDictionary<string, string> requestHeaders,
        HttpResponseMessage? response,
        string? responseBody,
        long durationMs,
        string? errorCode,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        db.IntegrationLogs.Add(new IntegrationLog
        {
            Direction = IntegrationLogDirections.Outbound,
            ApiClientId = subscription.ApiClientId,
            Method = "POST",
            Path = Limit(subscription.EndpointUrl, 500) ?? string.Empty,
            CorrelationId = Limit(
                    message.CorrelationId ?? message.EventId,
                    100) ??
                message.EventId,
            Resource = Limit(message.AggregateResource, 50),
            Action = "WEBHOOK_DELIVERY",
            RequestHash = HashPayload(requestBodyJson),
            RequestHeadersMaskedJson = SerializeHeaders(requestHeaders),
            ResponseHeadersMaskedJson = response is null
                ? null
                : SerializeHeaders(MaskedHeaders(response)),
            ResponseStatusCode = response is null
                ? null
                : (int)response.StatusCode,
            DurationMs = durationMs,
            ErrorCode = errorCode,
            ErrorMessage = Limit(errorMessage, 1000),
            IsPayloadCaptured = false,
            ResponsePayloadMaskedJson = responseBody is null
                ? null
                : MaskPayload(responseBody),
            CreatedAt = DateTime.UtcNow
        });
        await Task.CompletedTask.WaitAsync(cancellationToken);
    }

    private static bool MatchesEvent(
        WebhookSubscription subscription,
        string eventType)
    {
        try
        {
            var eventTypes = JsonSerializer.Deserialize<string[]>(
                    subscription.EventTypesJson) ??
                [];
            return eventTypes.Any(x =>
                string.Equals(x, "*", StringComparison.Ordinal) ||
                string.Equals(x, eventType, StringComparison.OrdinalIgnoreCase));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private async Task<bool> HasSucceededAsync(
        Guid subscriptionId,
        Guid outboxMessageId,
        CancellationToken cancellationToken) =>
        await db.WebhookDeliveries.AnyAsync(
            x => x.WebhookSubscriptionId == subscriptionId &&
                 x.OutboxMessageId == outboxMessageId &&
                 x.Status == WebhookDeliveryStatuses.Succeeded,
            cancellationToken);

    private IQueryable<WebhookDelivery> CurrentCycleDeliveries(
        OutboxMessage message,
        Guid subscriptionId)
    {
        var query = db.WebhookDeliveries.Where(x =>
            x.WebhookSubscriptionId == subscriptionId &&
            x.OutboxMessageId == message.Id);
        if (message.LastManualRetryAt.HasValue)
        {
            var cycleStartedAt = message.LastManualRetryAt.Value;
            query = query.Where(x => x.CreatedAt >= cycleStartedAt);
        }
        return query;
    }

    private static object ParseJson(string? json, string fallback)
    {
        try
        {
            using var document = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(json) ? fallback : json);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var document = JsonDocument.Parse(fallback);
            return document.RootElement.Clone();
        }
    }

    private static string HashPayload(string value) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static SortedDictionary<string, string> MaskedHeaders(
        HttpResponseMessage response)
    {
        var headers = new SortedDictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        foreach (var header in response.Headers)
        {
            headers[header.Key] = MaskHeaderValue(
                header.Key,
                string.Join(",", header.Value));
        }
        foreach (var header in response.Content.Headers)
        {
            headers[header.Key] = MaskHeaderValue(
                header.Key,
                string.Join(",", header.Value));
        }
        return headers;
    }

    private static string SerializeHeaders(
        SortedDictionary<string, string> headers) =>
        JsonSerializer.Serialize(headers, JsonOptions);

    private static string MaskPayload(string? value)
        => IntegrationPayloadProtection.Mask(value);

    private static string MaskHeaderValue(string key, string value)
    {
        if (key.Contains("authorization", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("signature", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
            key.Contains("api-key", StringComparison.OrdinalIgnoreCase))
        {
            return "[masked]";
        }
        return Limit(value, 500) ?? string.Empty;
    }

    private static string? Limit(string? value, int maximumLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return value.Length <= maximumLength
            ? value
            : value[..maximumLength];
    }
}
