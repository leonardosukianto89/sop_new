using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOPAPPLICATION.Inventory;

namespace SOPDB.Inventory;

public sealed class InventoryReservationMaintenanceWorker(IServiceScopeFactory scopes,
    ILogger<InventoryReservationMaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        DateTime? lastWarning = null;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var result = await scope.ServiceProvider.GetRequiredService<IInventoryReservationService>().ExpireDueAsync(DateTime.UtcNow, stoppingToken);
                if (!result.Succeeded && (!lastWarning.HasValue || lastWarning < DateTime.UtcNow.AddHours(-1)))
                {
                    logger.LogWarning("Reservation expiry requires review: {Reason}", string.Join("; ", result.Errors ?? []));
                    lastWarning = DateTime.UtcNow;
                }
                if (result.Succeeded) lastWarning = null;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception exception) { logger.LogError(exception, "Reservation expiry failed; allocation remains reserved until a successful retry."); }
        }
    }
}
