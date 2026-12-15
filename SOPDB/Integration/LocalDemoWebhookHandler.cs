using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

// This receiver stays in-process. No DNS lookup/socket is made for reserved demo endpoints.
public sealed class LocalDemoWebhookHandler(IServiceScopeFactory scopes, IOptions<LocalDemoWebhookOptions> options) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (!options.Value.Enabled) return await base.SendAsync(request, token);
        if (request.RequestUri is not { Scheme: "https", Host: "integrations.example.test", Port: 443 })
            return options.Value.AllowExternalDelivery ? await base.SendAsync(request, token)
                : Reply(HttpStatusCode.Forbidden, new { simulated = true, error = "External webhook delivery is disabled for this demo." });
        if (request.Method != HttpMethod.Post || request.Content is null) return Reply(HttpStatusCode.BadRequest, new { error = "A JSON POST is required." });
        var bytes = await request.Content.ReadAsByteArrayAsync(token);
        if (bytes.Length > 512 * 1024) return Reply(HttpStatusCode.RequestEntityTooLarge, new { error = "Webhook envelope is too large." });
        string? Header(string name) => request.Headers.TryGetValues(name, out var values) ? values.SingleOrDefault() : null;
        var timestamp = Header("X-SOP-Timestamp"); var eventId = Header("X-SOP-Event-Id"); var signature = Header("X-SOP-Signature");
        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (decimal)seconds) > 300 ||
            !Guid.TryParse(Header("X-SOP-Subscription-Id"), out var subscriptionId) || eventId is null || signature?.StartsWith("v1=", StringComparison.Ordinal) != true)
            return Reply(HttpStatusCode.Unauthorized, new { error = "Webhook authentication failed." });
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var subscription = await db.WebhookSubscriptions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == subscriptionId, token);
        var message = await db.OutboxMessages.AsNoTracking().SingleOrDefaultAsync(x => x.EventId == eventId, token);
        var now = DateTime.UtcNow;
        if (subscription is null || message is null || subscription.EndpointUrl != request.RequestUri.AbsoluteUri ||
            subscription.Status != WebhookSubscriptionStatuses.Active || subscription.ValidFrom > now || subscription.ValidUntil <= now ||
            message.Status == OutboxMessageStatuses.Superseded)
            return Reply(HttpStatusCode.Unauthorized, new { error = "Webhook subscription or event is unavailable." });
        if (Header("X-SOP-Event-Type") != message.EventType || Header("X-SOP-Aggregate-Resource") != message.AggregateResource || Header("X-SOP-Aggregate-Id") != message.AggregateId)
            return Reply(HttpStatusCode.BadRequest, new { error = "Webhook headers do not match their source event." });
        if (!await db.ApiClients.AsNoTracking().AnyAsync(x => x.Id == subscription.ApiClientId && x.Status == ApiClientStatuses.Active &&
                x.ValidFrom <= now && (x.ValidUntil == null || x.ValidUntil > now), token))
            return Reply(HttpStatusCode.Forbidden, new { error = "Webhook owner is inactive." });
        var body = Encoding.UTF8.GetString(bytes);
        try
        {
            var secret = scope.ServiceProvider.GetRequiredService<IWebhookSecretProtector>().Unprotect(subscription.SigningSecretEncrypted, subscription.SigningSecretKeyReference);
            var key = Encoding.UTF8.GetBytes(secret);
            try
            {
                var expected = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(timestamp + "." + eventId + "." + body));
                var supplied = Convert.FromHexString(signature[3..]);
                if (!CryptographicOperations.FixedTimeEquals(expected, supplied)) return Reply(HttpStatusCode.Unauthorized, new { error = "Webhook signature is invalid." });
            }
            finally { CryptographicOperations.ZeroMemory(key); }
        }
        catch (Exception error) when (error is FormatException or CryptographicException or InvalidOperationException)
        { return Reply(HttpStatusCode.Unauthorized, new { error = "Webhook signing key is unavailable or invalid." }); }
        try
        {
            using var envelope = JsonDocument.Parse(body);
            var root = envelope.RootElement; var aggregate = root.GetProperty("aggregate");
            if (root.GetProperty("eventId").GetString() != message.EventId || root.GetProperty("eventType").GetString() != message.EventType ||
                aggregate.GetProperty("resource").GetString() != message.AggregateResource || aggregate.GetProperty("id").GetString() != message.AggregateId ||
                aggregate.GetProperty("version").GetInt64() != message.AggregateVersion)
                return Reply(HttpStatusCode.BadRequest, new { error = "Webhook envelope does not match its source event." });
            if (root.GetProperty("correlationId").GetString() != message.CorrelationId ||
                DomainIntegrationEvents.CanonicalUtc(root.GetProperty("occurredAt").GetDateTime()) != DomainIntegrationEvents.CanonicalUtc(message.OccurredAt) ||
                !JsonNode.DeepEquals(JsonNode.Parse(root.GetProperty("headers").GetRawText()), JsonNode.Parse(message.HeadersJson)) ||
                !JsonNode.DeepEquals(JsonNode.Parse(root.GetProperty("payload").GetRawText()), JsonNode.Parse(subscription.IncludePayload ? message.PayloadJson : "null")))
                return Reply(HttpStatusCode.BadRequest, new { error = "Webhook payload or metadata does not match the stored event." });
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
        { return Reply(HttpStatusCode.BadRequest, new { error = "Webhook envelope is invalid." }); }
        if (DomainIntegrationEvents.ExpectedResource(message.EventType) is not null &&
            !await DomainIntegrationEventFacts.IsVerifiedAsync(db, message, token))
            return Reply(HttpStatusCode.Conflict, new { error = "This legacy example requires source reconciliation." });
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        var receipt = await db.DemoWebhookReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.WebhookSubscriptionId == subscription.Id && x.OutboxMessageId == message.Id, token);
        if (receipt is not null) return Ack(receipt, hash, true);
        string? scenario = null;
        try { using var headers = JsonDocument.Parse(message.HeadersJson); if (headers.RootElement.TryGetProperty("demoScenario", out var item)) scenario = item.GetString(); }
        catch (JsonException) { return Reply(HttpStatusCode.BadRequest, new { error = "Demo scenario metadata is invalid." }); }
        if (scenario == "dead-letter" && request.RequestUri.AbsolutePath.EndsWith("local-dead-letter", StringComparison.Ordinal) && message.ManualRetryCount == 0)
            return Reply(HttpStatusCode.ServiceUnavailable, new { simulated = true, error = "Demo receiver is held until manual retry." });
        if (scenario == "transient" && request.RequestUri.AbsolutePath.EndsWith("local-transient", StringComparison.Ordinal) &&
            await db.WebhookDeliveries.CountAsync(x => x.WebhookSubscriptionId == subscription.Id && x.OutboxMessageId == message.Id, token) < 2)
            return Reply(HttpStatusCode.ServiceUnavailable, new { simulated = true, error = "Temporary demo receiver failure." });
        receipt = new DemoWebhookReceipt { WebhookSubscriptionId = subscription.Id, OutboxMessageId = message.Id, EventId = message.EventId,
            BodySha256 = hash, BodyMaskedJson = IntegrationPayloadProtection.Mask(body), ReceivedAt = now };
        db.DemoWebhookReceipts.Add(receipt);
        db.AuditLogs.Add(new AuditLog { ActorName = "Local demo receiver", Action = "RECEIVE_DEMO_WEBHOOK", Resource = "INTEGRATION_API", EntityId = receipt.Id.ToString(),
            CorrelationId = message.CorrelationId ?? message.EventId, Summary = "Accepted local webhook " + message.EventId,
            AfterJson = JsonSerializer.Serialize(new { receipt.OutboxMessageId, receipt.WebhookSubscriptionId, receipt.EventId, receipt.BodySha256 }) });
        try { await db.SaveChangesAsync(token); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var existing = await db.DemoWebhookReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.WebhookSubscriptionId == subscription.Id && x.OutboxMessageId == message.Id, token);
            if (existing is null) throw; return Ack(existing, hash, true);
        }
        return Ack(receipt, hash, false);
    }

    private static HttpResponseMessage Ack(DemoWebhookReceipt receipt, string hash, bool duplicate) => receipt.BodySha256 != hash
        ? Reply(HttpStatusCode.Conflict, new { error = "Event identity was reused with another body." })
        : Reply(HttpStatusCode.OK, new { simulated = true, accepted = true, duplicate, receiptId = receipt.Id, eventId = receipt.EventId });
    private static HttpResponseMessage Reply(HttpStatusCode status, object body) => new(status)
    { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
}
