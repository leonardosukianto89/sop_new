using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOPAPPLICATION.Workflow;

namespace SOPDB.Workflow;

public sealed class WorkflowMaintenanceWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<WorkflowMaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider
                    .GetRequiredService<IWorkflowMaintenanceService>();
                var result = await service.ProcessDueAsync(
                    DateTime.UtcNow,
                    stoppingToken);
                if (result is { ReminderCount: > 0 } or
                    { EscalationCount: > 0 } or
                    { TaskOverdueCount: > 0 })
                {
                    logger.LogInformation(
                        "Workflow maintenance: {ReminderCount} reminder, {EscalationCount} escalation, {TaskOverdueCount} overdue task.",
                        result.ReminderCount,
                        result.EscalationCount,
                        result.TaskOverdueCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Workflow maintenance cycle gagal.");
            }
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
