using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOPAPPLICATION.Configuration;

namespace SOPDB.Configuration;

public sealed class CustomFieldIndexWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<CustomFieldIndexWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var maintenance = scope.ServiceProvider
                    .GetRequiredService<ICustomFieldIndexMaintenanceService>();
                var completed = await maintenance.ProcessPendingAsync(
                    stoppingToken);
                if (completed > 0)
                {
                    logger.LogInformation(
                        "{Completed} custom-field index rebuild selesai.",
                        completed);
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
                    "Custom-field index maintenance gagal.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
