using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.Workflow;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    public int PageSize { get; private set; }
    public bool CanCreate { get; private set; }
    public IReadOnlyList<WorkflowRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Workflow,
                PermissionActions.View))
        {
            return Forbid();
        }
        PageSize = await preferences.GetListPageSizeAsync();
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Workflow,
            PermissionActions.Create);
        Items = await db.WorkflowDefinitions.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new WorkflowRow(
                x.Id,
                x.Code,
                x.Name,
                x.Resource,
                x.EventCode,
                x.IsActive,
                db.WorkflowVersions.Count(v =>
                    v.WorkflowDefinitionId == x.Id),
                db.WorkflowVersions
                    .Where(v =>
                        v.WorkflowDefinitionId == x.Id &&
                        v.Status == WorkflowVersionStatuses.Published)
                    .Select(v => (int?)v.VersionNumber)
                    .SingleOrDefault(),
                db.WorkflowVersions
                    .Where(v => v.WorkflowDefinitionId == x.Id)
                    .OrderByDescending(v => v.VersionNumber)
                    .Select(v => v.Status)
                    .FirstOrDefault()!))
            .ToListAsync();
        return Page();
    }

    public sealed record WorkflowRow(
        Guid Id,
        string Code,
        string Name,
        string Resource,
        string EventCode,
        bool IsActive,
        int VersionCount,
        int? PublishedVersion,
        string LatestStatus);
}
