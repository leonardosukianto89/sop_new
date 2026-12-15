using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed class ReportScheduleWorker(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<ReportScheduleWorker> logger) : BackgroundService
{
    internal static readonly SemaphoreSlim Gate = new(1, 1);
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Reports:Scheduler:Enabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Reports:Scheduler:PollSeconds", 3), 1, 60)));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try { await RunOneAsync(DateTime.UtcNow, stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
                catch (Exception e) { logger.LogError(e, "Scheduled report worker failed"); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task RunOneAsync(DateTime now, CancellationToken token = default)
    {
        if (now.Kind != DateTimeKind.Utc) throw new ArgumentException("Scheduler time must be UTC.", nameof(now));
        now = now.AddTicks(-(now.Ticks % 10));
        await Gate.WaitAsync(token);
        try
        {
            await QueueDueAsync(now, token);
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var runId = await db.ReportScheduleRuns.AsNoTracking()
                .Where(x => x.Status == "Queued" || x.Status == "Waiting" || x.Status == "Retrying" && x.NextAttemptAt <= now)
                .OrderBy(x => x.CreatedAt).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(token);
            if (runId.HasValue) await ProcessAsync(scope.ServiceProvider, runId.Value, now, token);
        }
        finally { Gate.Release(); }
    }

    private async Task QueueDueAsync(DateTime now, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
        var schedules = await db.ReportSchedules.Where(x => !x.IsDeleted && x.Status == ReportScheduleStatuses.Active &&
            (x.NextRunAt == null || x.NextRunAt <= now)).OrderBy(x => x.NextRunAt).Take(25).ToListAsync(token);
        foreach (var schedule in schedules)
        {
            // Coalesce missed occurrences into one recovery run; do not flood recipients after downtime.
            var due = schedule.NextRunAt;
            try
            {
                var zone = TimeZoneInfo.FindSystemTimeZoneById(schedule.Timezone);
                var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, zone));
                if (today < schedule.ValidFrom) { schedule.NextRunAt = ReportScheduleCalendar.Next(schedule, now); }
                else if (schedule.ValidTo.HasValue && today > schedule.ValidTo.Value)
                { schedule.Status = ReportScheduleStatuses.Expired; schedule.NextRunAt = null; }
                else if (!due.HasValue) { schedule.NextRunAt = ReportScheduleCalendar.Next(schedule, now); }
                else
                {
                    if (!await db.ReportScheduleRuns.AnyAsync(x => x.ScheduleId == schedule.Id && x.ScheduledFor == due.Value, token))
                        db.ReportScheduleRuns.Add(new() { ScheduleId = schedule.Id, ScheduledFor = due.Value, CreatedAt = now });
                    schedule.NextRunAt = ReportScheduleCalendar.Next(schedule, now);
                    schedule.LastRunAt = now;
                    if (!schedule.NextRunAt.HasValue) schedule.Status = ReportScheduleStatuses.Expired;
                }
            }
            catch (Exception e) when (e is InvalidOperationException or TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Invalid legacy schedules are visible failures, never silently treated as executed.
                var failed = new ReportScheduleRun { ScheduleId = schedule.Id, ScheduledFor = due ?? now,
                    CreatedAt = now, Status = "Failed", Error = "Invalid timezone or schedule calendar. Correct the schedule configuration." };
                if (!await db.ReportScheduleRuns.AnyAsync(x => x.ScheduleId == schedule.Id && x.ScheduledFor == failed.ScheduledFor, token)) db.ReportScheduleRuns.Add(failed);
                schedule.Status = ReportScheduleStatuses.Paused;
            }
            schedule.Version++; schedule.UpdatedAt = now;
        }
        await db.SaveChangesAsync(token);
        if (tx is not null) await tx.CommitAsync(token);
    }

    private async Task ProcessAsync(IServiceProvider services, Guid runId, DateTime now, CancellationToken token)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
        var run = await db.ReportScheduleRuns.SingleAsync(x => x.Id == runId, token);
        var schedule = await db.ReportSchedules.SingleAsync(x => x.Id == run.ScheduleId, token);
        var owner = schedule.CreatedBy.HasValue ? Principal(schedule.CreatedBy.Value) : null;
        var wasWaiting = run.Status == "Waiting";
        try
        {
            if (schedule.IsDeleted || schedule.Status is ReportScheduleStatuses.Cancelled or ReportScheduleStatuses.Paused)
            {
                run.Status = "Cancelled"; run.Error = "Schedule was paused, cancelled or archived before delivery."; run.Version++;
                await db.SaveChangesAsync(token);
                if (tx is not null) await tx.CommitAsync(token);
                return;
            }
            var permissions = services.GetRequiredService<IPermissionChecker>();
            var definition = await db.ReportDefinitions.AsNoTracking().SingleAsync(x => x.Id == schedule.ReportDefinitionId, token);
            if (owner is null || !await AllowedAsync(db, permissions, owner, definition, token) ||
                !await permissions.HasPermissionAsync(owner, PermissionResources.Reporting, PermissionActions.Create))
                throw new InvalidOperationException("Schedule owner's permission has been revoked or the owner is inactive.");
            var recipients = JsonSerializer.Deserialize<Guid[]>(schedule.RecipientUserIdsJson) ?? [];
            var formats = JsonSerializer.Deserialize<string[]>(schedule.OutputFormatsJson) ?? [];
            if (recipients.Length == 0 || formats.Length == 0 || formats.Any(x => x is not ("CSV" or "XLSX" or "PDF")))
                throw new InvalidOperationException("Schedule needs active recipients and valid export formats.");
            foreach (var id in recipients.Distinct())
                if (!await AllowedAsync(db, permissions, Principal(id), definition, token))
                    throw new InvalidOperationException("A recipient is inactive or no longer has report export permission.");

            var outputs = await db.ReportScheduleOutputs.Where(x => x.RunId == runId).ToListAsync(token);
            if (run.Status != "Waiting")
            {
                run.AttemptCount++; run.LastAttemptAt = now; run.NextAttemptAt = null; run.Error = null;
                var context = services.GetRequiredService<ReportScheduleExecutionContext>();
                context.ScheduleId = schedule.Id; context.ExpiryHours = schedule.SecureLinkExpiresInHours;
                var reporting = services.GetRequiredService<IReportingService>();
                foreach (var recipient in recipients.Distinct())
                foreach (var format in formats.Distinct())
                {
                    var output = outputs.SingleOrDefault(x => x.RecipientUserId == recipient && x.Format == format);
                    if (output is null)
                    {
                        var result = await reporting.ExportAsync(new(schedule.ReportDefinitionId, schedule.SavedViewId,
                            DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, TimeZoneInfo.FindSystemTimeZoneById(schedule.Timezone))),
                            "{}", format), Principal(recipient), token);
                        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors ?? []));
                        output = new() { RunId = run.Id, RecipientUserId = recipient, Format = format,
                            ExecutionId = result.ExecutionId!.Value, ExportId = result.ExportId!.Value };
                        db.ReportScheduleOutputs.Add(output); outputs.Add(output);
                    }
                    else
                    {
                        var artifact = await db.ReportArtifacts.SingleAsync(x => x.ReportExportId == output.ExportId, token);
                        if (artifact.Status == "Failed")
                        { artifact.Status = "Queued"; artifact.Error = null; artifact.CompletedAt = null; artifact.Version++; }
                    }
                }
                run.Status = "Waiting";
            }
            var exportIds = outputs.Select(x => x.ExportId).ToArray();
            var artifacts = await db.ReportArtifacts.Where(x => exportIds.Contains(x.ReportExportId)).ToListAsync(token);
            if (artifacts.Any(x => x.Status == "Failed")) throw new InvalidOperationException(artifacts.First(x => x.Status == "Failed").Error ?? "Export failed.");
            if (artifacts.Count == outputs.Count && artifacts.Count > 0 && artifacts.All(x => x.Status == "Completed"))
            {
                foreach (var recipient in recipients.Distinct())
                {
                    // Revalidate the captured permission fingerprint immediately before local delivery.
                    var fingerprint = await ReportPermissionFingerprint.GetAsync(db, Principal(recipient), definition.RequiredResource, token, definition.DatasetCode);
                    var ids = outputs.Where(x => x.RecipientUserId == recipient).Select(x => x.ExecutionId).ToArray();
                    if (await db.ReportExecutions.AnyAsync(x => ids.Contains(x.Id) && x.PermissionScopeHash != fingerprint, token))
                        throw new InvalidOperationException("Recipient scope or field access changed. Create a new schedule run.");
                    if (await db.ReportExports.AnyAsync(x => exportIds.Contains(x.Id) && x.ExpiresAt <= now, token))
                        throw new InvalidOperationException("Scheduled exports expired. Create a new schedule run.");
                    if (!await db.ReportScheduleDeliveries.AnyAsync(x => x.RunId == runId && x.RecipientUserId == recipient, token))
                    {
                        var manifest = outputs.Where(x => x.RecipientUserId == recipient).Select(x => new {
                            x.ExportId, x.Format, DownloadPath = "/Reports/Download?id=" + x.ExportId,
                            artifacts.Single(a => a.ReportExportId == x.ExportId).Sha256,
                            artifacts.Single(a => a.ReportExportId == x.ExportId).SizeBytes });
                        db.ReportScheduleDeliveries.Add(new() { RunId = runId, RecipientUserId = recipient,
                            HasAttachments = schedule.EmailAttachmentEnabled, ManifestJson = JsonSerializer.Serialize(manifest), DeliveredAt = now });
                    }
                }
                run.Status = "Completed"; run.CompletedAt = now; run.Error = null;
                await services.GetRequiredService<AuditService>().WriteAsync(owner, "SCHEDULE_DELIVER", PermissionResources.Reporting,
                    schedule.Id.ToString(), "Scheduled report captured by the local demo delivery adapter.",
                    after: new { RunId = run.Id, run.ScheduledFor, run.AttemptCount, Outputs = outputs.Count }, cancellationToken: token);
            }
            run.Version++;
            await db.SaveChangesAsync(token);
            if (tx is not null) await tx.CommitAsync(token);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            if (tx is not null) await tx.RollbackAsync(token);
            db.ChangeTracker.Clear();
            await db.ConfigureRecordScopeAsync(new ClaimsPrincipal());
            // Generation is atomic; a crash or failure cannot leave half a set of recipient exports.
            var failed = await db.ReportScheduleRuns.SingleAsync(x => x.Id == runId, token);
            if (!wasWaiting) failed.AttemptCount++;
            else if (failed.AttemptCount == 0) failed.AttemptCount = 1;
            failed.LastAttemptAt = now;
            failed.Status = failed.AttemptCount <= schedule.RetryLimit ? "Retrying" : "Failed";
            failed.NextAttemptAt = failed.Status == "Retrying" ? now.AddSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(6, failed.AttemptCount - 1)))) : null;
            failed.Error = e is InvalidOperationException ? e.Message[..Math.Min(2000, e.Message.Length)] : "Scheduled report failed. Review server logs and retry.";
            failed.Version++;
            if (owner is not null)
                await services.GetRequiredService<AuditService>().WriteAsync(owner, "SCHEDULE_ERROR", PermissionResources.Reporting,
                    schedule.Id.ToString(), "Scheduled report attempt failed.", after: new { RunId = failed.Id,
                        failed.AttemptCount, failed.Status, failed.Error, failed.NextAttemptAt }, cancellationToken: token);
            else await db.SaveChangesAsync(token);
            logger.LogWarning(e, "Scheduled report run {RunId} failed", runId);
        }
    }

    private static async Task<bool> AllowedAsync(ApplicationDbContext db, IPermissionChecker permissions,
        ClaimsPrincipal user, ReportDefinition definition, CancellationToken token)
    {
        var id = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await db.Users.AnyAsync(x => x.Id == id && !x.IsDeleted && x.Status == UserStatuses.Active, token) &&
            !definition.IsDeleted && definition.Status == ReportDefinitionStatuses.Published &&
            await permissions.HasPermissionAsync(user, PermissionResources.Reporting, PermissionActions.Export) &&
            await permissions.HasPermissionAsync(user, definition.RequiredResource, PermissionActions.View) &&
            (!FinancialReports.DatasetCodes.Values.Contains(definition.DatasetCode) ||
             await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Export) &&
             await permissions.HasPermissionAsync(user, PermissionResources.FinanceAccount, PermissionActions.View));
    }

    public static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "ReportSchedule"));
}
