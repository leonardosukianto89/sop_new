using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.Tasks;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    public int PageSize { get; private set; }
    public bool CanCreate { get; private set; }
    public IReadOnlyList<TaskRow> Items { get; private set; } = [];

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "—") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "dd/MM/yyyy HH:mm", empty);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Task, PermissionActions.View))
        {
            return Forbid();
        }

        PageSize = await preferences.GetListPageSizeAsync();
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);
        CanCreate = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Task, PermissionActions.Create);
        var userId = Guid.TryParse(
            User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            out var parsed)
            ? parsed
            : Guid.Empty;
        var isAdministrator = await db.Users.AsNoTracking()
            .AnyAsync(x => x.Id == userId && x.IsBuiltinAdmin);

        var visibleIds = isAdministrator
            ? db.WorkTasks.AsNoTracking().Select(x => x.Id)
            : db.WorkTasks.AsNoTracking()
                .Where(x =>
                    x.CreatedBy == userId ||
                    db.TaskAssignees.Any(a =>
                        a.TaskId == x.Id &&
                        a.UserId == userId &&
                        a.DeactivatedAt == null))
                .Select(x => x.Id);

        Items = await db.WorkTasks.AsNoTracking()
            .Where(x => visibleIds.Contains(x.Id))
            .OrderBy(x => x.Status == TaskStatuses.Done)
            .ThenBy(x => x.DueAt)
            .ThenByDescending(x => x.CreatedAt)
            .Select(x => new TaskRow(
                x.Id,
                x.Number,
                x.Title,
                x.Priority,
                x.Status,
                x.DueAt,
                db.TaskAssignees.Count(a =>
                    a.TaskId == x.Id && a.DeactivatedAt == null)))
            .ToListAsync();
        return Page();
    }

    public sealed record TaskRow(
        Guid Id,
        string Number,
        string Title,
        string Priority,
        string Status,
        DateTime? DueAt,
        int AssigneeCount);
}
