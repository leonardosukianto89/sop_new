using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Integration;

public sealed class IntegrationMetricsService(ApplicationDbContext db)
    : IIntegrationMetricsService
{
    private static readonly TimeSpan DefaultWindow = TimeSpan.FromHours(24);
    private static readonly TimeSpan MaximumWindow = TimeSpan.FromDays(30);

    public async Task<IntegrationMetricsSnapshot> GetSnapshotAsync(
        DateTime utcNow,
        TimeSpan? window = null,
        CancellationToken cancellationToken = default)
    {
        var now = utcNow.Kind == DateTimeKind.Utc
            ? utcNow
            : utcNow.ToUniversalTime();
        var windowLength = NormalizeWindow(window);
        var windowStartedAt = now.Subtract(windowLength);

        var apiClientsActive = await db.ApiClients.AsNoTracking()
            .CountAsync(x => x.Status == ApiClientStatuses.Active, cancellationToken);
        var apiClientsRevoked = await db.ApiClients.AsNoTracking()
            .CountAsync(x => x.Status == ApiClientStatuses.Revoked, cancellationToken);
        var webhookSubscriptionsActive = await db.WebhookSubscriptions.AsNoTracking()
            .CountAsync(x => x.Status == WebhookSubscriptionStatuses.Active, cancellationToken);

        var outboxPending = await db.OutboxMessages.AsNoTracking()
            .CountAsync(x => x.Status == OutboxMessageStatuses.Pending, cancellationToken);
        var outboxProcessing = await db.OutboxMessages.AsNoTracking()
            .CountAsync(x => x.Status == OutboxMessageStatuses.Processing, cancellationToken);
        var outboxDeadLetter = await db.OutboxMessages.AsNoTracking()
            .CountAsync(x => x.Status == OutboxMessageStatuses.DeadLetter, cancellationToken);
        var outboxPublished = await db.OutboxMessages.AsNoTracking()
            .CountAsync(x => x.Status == OutboxMessageStatuses.Published, cancellationToken);

        var deliveryWindow = db.WebhookDeliveries.AsNoTracking()
            .Where(x => x.CreatedAt >= windowStartedAt && x.CreatedAt <= now);
        var webhookDeliveriesWindow = await deliveryWindow.CountAsync(cancellationToken);
        var webhookDeliveriesSucceededWindow = await deliveryWindow
            .CountAsync(x => x.Status == WebhookDeliveryStatuses.Succeeded, cancellationToken);
        var webhookDeliveriesFailedWindow = await deliveryWindow
            .CountAsync(x => x.Status == WebhookDeliveryStatuses.Failed, cancellationToken);

        var logWindow = db.IntegrationLogs.AsNoTracking()
            .Where(x => x.CreatedAt >= windowStartedAt && x.CreatedAt <= now);
        var integrationLogsWindow = await logWindow.CountAsync(cancellationToken);
        var integrationLogErrorsWindow = await logWindow
            .CountAsync(
                x => x.ErrorCode != null || x.ResponseStatusCode >= 400,
                cancellationToken);

        var nextWebhookRetryAt = await db.WebhookDeliveries.AsNoTracking()
            .Where(x => x.NextRetryAt != null && x.NextRetryAt >= now)
            .OrderBy(x => x.NextRetryAt)
            .Select(x => x.NextRetryAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new IntegrationMetricsSnapshot(
            now,
            windowStartedAt,
            apiClientsActive,
            apiClientsRevoked,
            webhookSubscriptionsActive,
            outboxPending,
            outboxProcessing,
            outboxDeadLetter,
            outboxPublished,
            webhookDeliveriesWindow,
            webhookDeliveriesSucceededWindow,
            webhookDeliveriesFailedWindow,
            integrationLogsWindow,
            integrationLogErrorsWindow,
            nextWebhookRetryAt);
    }

    private static TimeSpan NormalizeWindow(TimeSpan? window)
    {
        if (!window.HasValue || window.Value <= TimeSpan.Zero)
        {
            return DefaultWindow;
        }

        return window.Value > MaximumWindow
            ? MaximumWindow
            : window.Value;
    }
}
