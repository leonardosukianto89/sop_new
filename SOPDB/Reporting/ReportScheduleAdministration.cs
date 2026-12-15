using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

namespace SOPDB.Reporting;

public sealed class ReportScheduleAdministration(ApplicationDbContext db, IPermissionChecker permissions, AuditService audit)
{
    public async Task<ReportingResult> PrepareDemoAsync(ClaimsPrincipal principal, IConfiguration configuration, CancellationToken token = default)
    {
        var actor = Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
        if (!(configuration.GetValue("DemoData:Enabled", false) || configuration.GetValue("Reports:Scheduler:DemoPreparationEnabled", false)) ||
            !await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token))
            return ReportingResult.Failure("Only the administrator of a demo deployment can prepare demo schedules.");
        await ReportScheduleWorker.Gate.WaitAsync(token);
        try
        {
            await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
            var codes = Enumerable.Range(1, 10).Select(x => $"RSC{x:00000}").ToArray();
            var rows = await db.ReportSchedules.Where(x => codes.Contains(x.Code) && !x.IsDeleted && x.Version == 1 && x.LastRunAt == null).ToListAsync(token);
            var changed = 0;
            foreach (var schedule in rows)
            {
                var definition = await db.ReportDefinitions.SingleAsync(x => x.Id == schedule.ReportDefinitionId, token);
                var owner = await db.Users.SingleOrDefaultAsync(x => x.Id == schedule.CreatedBy && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
                var view = await db.ReportSavedViews.SingleOrDefaultAsync(x => x.Id == schedule.SavedViewId, token);
                if (owner is null || !definition.IsSystem || !schedule.Name.EndsWith(" Scheduled Export", StringComparison.Ordinal) ||
                    view is null || view.Scope != "Private" || view.OwnerUserId != owner.Id ||
                    await db.ReportScheduleRuns.AnyAsync(x => x.ScheduleId == schedule.Id, token)) continue;
                var before = new { schedule.RecipientUserIdsJson, schedule.Version, schedule.NextRunAt };
                schedule.RecipientUserIdsJson = JsonSerializer.Serialize(new[] { owner.Id });
                schedule.Version++; schedule.UpdatedAt = DateTime.UtcNow; schedule.UpdatedBy = actor; changed++;
                await audit.WriteAsync(principal, "PREPARE_DEMO_SCHEDULE", PermissionResources.Reporting, schedule.Id.ToString(),
                    "Demo schedule recipient aligned with its owner's private saved view; configuration and previous data retained.",
                    before: before, after: new { schedule.RecipientUserIdsJson, schedule.Version, schedule.NextRunAt }, cancellationToken: token);
            }
            var viewCodes = Enumerable.Range(1, 10).Select(x => $"RV{x:00000}").ToArray();
            var views = await db.ReportSavedViews.Where(x => viewCodes.Contains(x.Code) && !x.IsDeleted && x.Version == 1 && x.IsDefault &&
                x.Scope == "Private" && x.SortJson == "[{\"field\":\"code\",\"direction\":\"asc\"}]").ToListAsync(token);
            var changedViews = 0;
            foreach (var view in views)
            {
                if (!await db.Users.AnyAsync(x => x.Id == view.OwnerUserId && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token) ||
                    !await db.ReportDefinitions.AnyAsync(x => x.Id == view.ReportDefinitionId && x.IsSystem && !x.IsDeleted, token)) continue;
                var before = new { view.SortJson, view.Version };
                view.SortJson = "[]"; view.Version++; view.UpdatedAt = DateTime.UtcNow; view.UpdatedBy = actor;
                changedViews++;
                await audit.WriteAsync(principal, "PREPARE_DEMO_REPORT_VIEW", PermissionResources.Reporting, view.Id.ToString(),
                    "Default demo view uses the dataset's real identifier ordering instead of a generic code column.",
                    before: before, after: new { view.SortJson, view.Version }, cancellationToken: token);
            }
            if (tx is not null) await tx.CommitAsync(token);
            return ReportingResult.Success(Guid.Empty, $"{changed} schedules, {changedViews} views");
        }
        finally { ReportScheduleWorker.Gate.Release(); }
    }

    public async Task<ReportingResult> ChangeAsync(Guid id, long version, string action, ClaimsPrincipal principal, CancellationToken token = default)
    {
        await ReportScheduleWorker.Gate.WaitAsync(token);
        try
        {
            await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
            var schedule = await db.ReportSchedules.SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, token);
            if (schedule is null) return ReportingResult.Failure("Schedule not found.");
            var actor = Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : Guid.Empty;
            var admin = await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
            if ((!admin && schedule.CreatedBy != actor) || !await permissions.HasPermissionAsync(principal, PermissionResources.Reporting, PermissionActions.Create))
                return ReportingResult.Failure("Only the schedule owner or administrator can manage this schedule.");
            if (version < 1 || version != schedule.Version) return ReportingResult.Failure("VERSION_CONFLICT: reload the schedule and retry.");
            switch (action)
            {
                case "Pause": schedule.Status = "Paused"; break;
                case "Resume":
                    schedule.NextRunAt = ReportScheduleCalendar.Next(schedule, DateTime.UtcNow);
                    if (!schedule.NextRunAt.HasValue) return ReportingResult.Failure("No occurrence remains within the validity dates.");
                    schedule.Status = "Active"; break;
                case "Retry":
                    var failed = await db.ReportScheduleRuns.Where(x => x.ScheduleId == id && x.Status == "Failed").OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(token);
                    if (failed is null) return ReportingResult.Failure("There is no failed run to retry.");
                    if (schedule.Status is "Paused" or "Cancelled") return ReportingResult.Failure("Resume the schedule before retrying.");
                    failed.Status = "Retrying"; failed.NextAttemptAt = DateTime.UtcNow; failed.Version++;
                    break;
                default: return ReportingResult.Failure("Invalid schedule action.");
            }
            schedule.Version++; schedule.UpdatedAt = DateTime.UtcNow; schedule.UpdatedBy = actor;
            await audit.WriteAsync(principal, "SCHEDULE_" + action.ToUpperInvariant(), PermissionResources.Reporting, id.ToString(),
                "Updated report schedule.", after: new { schedule.Status, schedule.NextRunAt, schedule.Version }, cancellationToken: token);
            if (tx is not null) await tx.CommitAsync(token);
            return ReportingResult.Success(id, schedule.Code);
        }
        catch (InvalidOperationException e) { return ReportingResult.Failure(e.Message); }
        catch (DbUpdateConcurrencyException) { return ReportingResult.Failure("VERSION_CONFLICT: reload the schedule and retry."); }
        finally { ReportScheduleWorker.Gate.Release(); }
    }
}
