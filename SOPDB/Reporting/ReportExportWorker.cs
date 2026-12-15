using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Reporting;

public sealed class ReportExportWorker(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<ReportExportWorker> logger) : BackgroundService
{
    public static string Root(IConfiguration configuration) => Path.GetFullPath(configuration["Reports:StoragePath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "Reports"));
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try { await RunOneAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception exception) { logger.LogError(exception, "Report export worker failed"); }
        }
    }
    public async Task RunOneAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var artifact = await db.ReportArtifacts.FirstOrDefaultAsync(x => x.Status == "Queued", token);
        if (artifact is null) return;
        var export = await db.ReportExports.AsNoTracking().SingleAsync(x => x.Id == artifact.ReportExportId, token);
        var execution = await db.ReportExecutions.AsNoTracking().SingleAsync(x => x.Id == export.ReportExecutionId, token);
        var definition = await db.ReportDefinitions.AsNoTracking().SingleAsync(x => x.Id == execution.ReportDefinitionId, token);
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, export.RequestedBy.ToString())], "ReportWorker"));
        var permission = scope.ServiceProvider.GetRequiredService<IPermissionChecker>();
        var path = Path.Combine(Root(configuration), export.Id.ToString("N") + "." + export.ExportFormat.ToLowerInvariant());
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            if (export.ExpiresAt <= DateTime.UtcNow) throw new InvalidOperationException("Report export expired before it could be generated.");
            if (!await permission.HasPermissionAsync(user, PermissionResources.Reporting, PermissionActions.Export) ||
                !await permission.HasPermissionAsync(user, definition.RequiredResource, PermissionActions.View)) throw new InvalidOperationException("Report permission has been revoked.");
            if (FinancialReports.DatasetCodes.Values.Contains(definition.DatasetCode) &&
                (!await permission.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Export) ||
                 !await permission.HasPermissionAsync(user, PermissionResources.FinanceAccount, PermissionActions.View)))
                throw new InvalidOperationException("Financial report permission has been revoked.");
            if (execution.PermissionScopeHash != await ReportPermissionFingerprint.GetAsync(db, user, definition.RequiredResource, token, definition.DatasetCode))
                throw new InvalidOperationException("Report scope or field permission changed. Generate a new export.");
            var table = JsonSerializer.Deserialize<ReportTable>(execution.ResultJson) ?? throw new InvalidOperationException("Report snapshot is missing.");
            await ReportFileWriter.WriteAsync(temporary, export.ExportFormat, definition.Name, table, token,
                scope.ServiceProvider.GetService<SOPAPPLICATION.Reporting.IReportTextLocalizer>());
            File.Move(temporary, path, overwrite: true);
            artifact.Status = "Completed";
            artifact.CompletedAt = DateTime.UtcNow;
            artifact.SizeBytes = new FileInfo(path).Length;
            await using var file = File.OpenRead(path);
            artifact.Sha256 = Convert.ToHexString(await SHA256.HashDataAsync(file, token));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            artifact.Status = "Failed";
            artifact.Error = exception is Microsoft.Playwright.PlaywrightException
                ? "PDF generation is unavailable. Ask the administrator to configure the PDF service and generate a new export."
                : exception.Message[..Math.Min(exception.Message.Length, 1000)];
            if (File.Exists(path)) File.Delete(path);
            logger.LogError(exception, "Report export {ExportId} failed", export.Id);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        artifact.Version++;
        await db.SaveChangesAsync(token);
    }
}
