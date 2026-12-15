using Microsoft.EntityFrameworkCore;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities.Integration;

namespace SOP.Tests;

public sealed class IntegrationMetricsServiceTests
{
    [Fact]
    public async Task GetSnapshot_counts_statuses_window_rates_and_next_retry()
    {
        await using var db = CreateDatabase();
        var now = new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);
        db.ApiClients.AddRange(
            Client("client-active-1", ApiClientStatuses.Active),
            Client("client-active-2", ApiClientStatuses.Active),
            Client("client-revoked", ApiClientStatuses.Revoked),
            Client("client-inactive", ApiClientStatuses.Inactive));
        db.WebhookSubscriptions.AddRange(
            Subscription("WH-ACT-1", WebhookSubscriptionStatuses.Active),
            Subscription("WH-ACT-2", WebhookSubscriptionStatuses.Active),
            Subscription("WH-PAU-1", WebhookSubscriptionStatuses.Paused));
        db.OutboxMessages.AddRange(
            Outbox(OutboxMessageStatuses.Pending),
            Outbox(OutboxMessageStatuses.Pending),
            Outbox(OutboxMessageStatuses.Processing),
            Outbox(OutboxMessageStatuses.DeadLetter),
            Outbox(OutboxMessageStatuses.Published),
            Outbox(OutboxMessageStatuses.Published),
            Outbox(OutboxMessageStatuses.Published));
        db.WebhookDeliveries.AddRange(
            Delivery(WebhookDeliveryStatuses.Succeeded, now.AddHours(-1)),
            Delivery(WebhookDeliveryStatuses.Succeeded, now.AddHours(-2)),
            Delivery(WebhookDeliveryStatuses.Failed, now.AddHours(-3), now.AddMinutes(30)),
            Delivery(WebhookDeliveryStatuses.Pending, now.AddHours(-4), now.AddMinutes(10)),
            Delivery(WebhookDeliveryStatuses.Failed, now.AddDays(-2)));
        db.IntegrationLogs.AddRange(
            Log("ok", now.AddMinutes(-10), 200),
            Log("error-code", now.AddMinutes(-20), 200, "validation_error"),
            Log("http-500", now.AddMinutes(-30), 500),
            Log("old-error", now.AddDays(-2), 500));
        await db.SaveChangesAsync();

        var service = new IntegrationMetricsService(db);

        var snapshot = await service.GetSnapshotAsync(now);

        Assert.Equal(now, snapshot.GeneratedAtUtc);
        Assert.Equal(now.AddHours(-24), snapshot.WindowStartedAtUtc);
        Assert.Equal(2, snapshot.ApiClientsActive);
        Assert.Equal(1, snapshot.ApiClientsRevoked);
        Assert.Equal(2, snapshot.WebhookSubscriptionsActive);
        Assert.Equal(2, snapshot.OutboxPending);
        Assert.Equal(1, snapshot.OutboxProcessing);
        Assert.Equal(1, snapshot.OutboxDeadLetter);
        Assert.Equal(3, snapshot.OutboxPublished);
        Assert.Equal(4, snapshot.WebhookDeliveriesWindow);
        Assert.Equal(2, snapshot.WebhookDeliveriesSucceededWindow);
        Assert.Equal(1, snapshot.WebhookDeliveriesFailedWindow);
        Assert.Equal(3, snapshot.WebhookDeliveriesCompletedWindow);
        Assert.Equal(66.67m, snapshot.WebhookSuccessRatePercent);
        Assert.Equal(3, snapshot.IntegrationLogsWindow);
        Assert.Equal(2, snapshot.IntegrationLogErrorsWindow);
        Assert.Equal(66.67m, snapshot.IntegrationErrorRatePercent);
        Assert.Equal(now.AddMinutes(10), snapshot.NextWebhookRetryAt);
        Assert.Equal(4, snapshot.AttentionCount);
        Assert.Equal("Attention", snapshot.HealthStatus);
    }

    [Fact]
    public async Task GetSnapshot_uses_default_window_when_requested_window_is_invalid()
    {
        await using var db = CreateDatabase();
        var now = new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);
        db.IntegrationLogs.AddRange(
            Log("inside-default-window", now.AddHours(-23), 200),
            Log("outside-default-window", now.AddHours(-25), 500));
        await db.SaveChangesAsync();
        var service = new IntegrationMetricsService(db);

        var snapshot = await service.GetSnapshotAsync(now, TimeSpan.Zero);

        Assert.Equal(now.AddHours(-24), snapshot.WindowStartedAtUtc);
        Assert.Equal(1, snapshot.IntegrationLogsWindow);
        Assert.Equal(0, snapshot.IntegrationLogErrorsWindow);
        Assert.Equal(0m, snapshot.IntegrationErrorRatePercent);
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApiClient Client(string clientId, string status) =>
        new()
        {
            ClientId = clientId,
            Name = clientId,
            SecretHash = "hash",
            SecretHint = "hint",
            RoleId = Guid.NewGuid(),
            Status = status
        };

    private static WebhookSubscription Subscription(string code, string status) =>
        new()
        {
            ApiClientId = Guid.NewGuid(),
            Code = code,
            Name = code,
            EndpointUrl = "https://integrations.example.test/webhook",
            EventTypesJson = """["finance.general_journal.created"]""",
            SecretHash = "hash",
            SigningSecretEncrypted = [1, 2, 3],
            SigningSecretKeyReference = "tests:v1",
            SecretHint = "hint",
            Status = status
        };

    private static OutboxMessage Outbox(string status) =>
        new()
        {
            EventType = "finance.general_journal.created",
            AggregateResource = "GeneralJournal",
            AggregateId = Guid.NewGuid().ToString("N"),
            PayloadJson = "{}",
            Status = status
        };

    private static WebhookDelivery Delivery(
        string status,
        DateTime createdAt,
        DateTime? nextRetryAt = null) =>
        new()
        {
            WebhookSubscriptionId = Guid.NewGuid(),
            OutboxMessageId = Guid.NewGuid(),
            AttemptNumber = 1,
            Status = status,
            CreatedAt = createdAt,
            NextRetryAt = nextRetryAt,
            ResponseStatusCode = status == WebhookDeliveryStatuses.Succeeded ? 200 : 500
        };

    private static IntegrationLog Log(
        string correlationId,
        DateTime createdAt,
        int? responseStatusCode,
        string? errorCode = null) =>
        new()
        {
            Direction = IntegrationLogDirections.Inbound,
            Method = "POST",
            Path = "/api/v1/transactions/general-journals",
            CorrelationId = correlationId,
            RequestHeadersMaskedJson = "{}",
            ResponseStatusCode = responseStatusCode,
            ErrorCode = errorCode,
            DurationMs = 10,
            CreatedAt = createdAt
        };
}
