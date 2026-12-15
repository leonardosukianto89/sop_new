using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SOPDB.Integration;

public sealed class WebhookDeliveryWorker(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<WebhookDeliveryOptions> options,
    ILogger<WebhookDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var currentOptions = options.CurrentValue;
            if (currentOptions.Enabled)
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var processor = scope.ServiceProvider
                        .GetRequiredService<WebhookDeliveryProcessor>();
                    var processed = await processor.ProcessOnceAsync(stoppingToken);
                    if (processed > 0)
                    {
                        logger.LogInformation(
                            "Webhook worker mengirim {Count} delivery.",
                            processed);
                    }
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        exception,
                        "Webhook worker gagal memproses outbox.");
                }
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(
                        currentOptions.EffectivePollIntervalSeconds),
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
