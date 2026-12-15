using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Configuration;

namespace SOP.Pages.FormConfigurations;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    public int PageSize { get; private set; }
    public bool CanCreate { get; private set; }
    public IReadOnlyList<FormRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.FormConfiguration,
                PermissionActions.View))
        {
            return Forbid();
        }
        PageSize = await preferences.GetListPageSizeAsync();
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.FormConfiguration,
            PermissionActions.Create);
        Items = await db.FormDefinitions.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Resource)
            .ThenBy(x => x.Context)
            .Select(x => new FormRow(
                x.Id,
                x.Code,
                x.Name,
                x.Resource,
                x.Context,
                x.IsActive,
                db.FormVersions.Count(v =>
                    v.FormDefinitionId == x.Id),
                db.FormVersions
                    .Where(v => v.FormDefinitionId == x.Id)
                    .OrderByDescending(v => v.VersionNumber)
                    .Select(v => v.Status)
                    .FirstOrDefault()!,
                db.FormVersions
                    .Where(v =>
                        v.FormDefinitionId == x.Id &&
                        v.Status == FormVersionStatuses.Published)
                    .Select(v => (int?)v.VersionNumber)
                    .SingleOrDefault()))
            .ToListAsync();
        return Page();
    }

    public sealed record FormRow(
        Guid Id,
        string Code,
        string Name,
        string Resource,
        string Context,
        bool IsActive,
        int VersionCount,
        string LatestStatus,
        int? PublishedVersion);
}
