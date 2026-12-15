using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Integration;

namespace SOPDB.Integration;

public sealed class IntegrationRetentionWorker(
    IServiceScopeFactory scopeFactory,
    IOptionsMonitor<IntegrationRetentionOptions> options,
    ILogger<IntegrationRetentionWorker> logger) : BackgroundService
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
                    var service = scope.ServiceProvider
                        .GetRequiredService<IIntegrationRetentionService>();
                    var result = await service.ProcessAsync(
                        DateTime.UtcNow,
                        stoppingToken);
                    if (result.TotalDeleted > 0)
                    {
                        logger.LogInformation(
                            "Integration retention menghapus {IdempotencyKeys} idempotency key dan {IntegrationLogs} integration log.",
                            result.IdempotencyKeysDeleted,
                            result.IntegrationLogsDeleted);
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
                        "Integration retention cycle gagal.");
                }
            }

            try
            {
                await Task.Delay(
                    TimeSpan.FromMinutes(
                        currentOptions.EffectivePollIntervalMinutes),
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
