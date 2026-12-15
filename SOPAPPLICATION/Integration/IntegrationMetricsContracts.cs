namespace SOPAPPLICATION.Integration;

public interface IIntegrationMetricsService
{
    Task<IntegrationMetricsSnapshot> GetSnapshotAsync(
        DateTime utcNow,
        TimeSpan? window = null,
        CancellationToken cancellationToken = default);
}

public sealed record IntegrationMetricsSnapshot(
    DateTime GeneratedAtUtc,
    DateTime WindowStartedAtUtc,
    int ApiClientsActive,
    int ApiClientsRevoked,
    int WebhookSubscriptionsActive,
    int OutboxPending,
    int OutboxProcessing,
    int OutboxDeadLetter,
    int OutboxPublished,
    int WebhookDeliveriesWindow,
    int WebhookDeliveriesSucceededWindow,
    int WebhookDeliveriesFailedWindow,
    int IntegrationLogsWindow,
    int IntegrationLogErrorsWindow,
    DateTime? NextWebhookRetryAt)
{
    public int WebhookDeliveriesCompletedWindow =>
        WebhookDeliveriesSucceededWindow + WebhookDeliveriesFailedWindow;

    public int AttentionCount =>
        OutboxDeadLetter + WebhookDeliveriesFailedWindow + IntegrationLogErrorsWindow;

    public decimal WebhookSuccessRatePercent =>
        Percentage(WebhookDeliveriesSucceededWindow, WebhookDeliveriesCompletedWindow, 100m);

    public decimal IntegrationErrorRatePercent =>
        Percentage(IntegrationLogErrorsWindow, IntegrationLogsWindow, 0m);

    public string HealthStatus =>
        AttentionCount == 0
            ? "Healthy"
            : OutboxDeadLetter > 0
                ? "Attention"
                : "Warning";

    private static decimal Percentage(
        int part,
        int total,
        decimal defaultWhenEmpty) =>
        total <= 0
            ? defaultWhenEmpty
            : Math.Round(part * 100m / total, 2, MidpointRounding.AwayFromZero);
}
