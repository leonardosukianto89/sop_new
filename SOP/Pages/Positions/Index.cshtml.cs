using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Positions;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    public int PageSize { get; private set; }
    public bool CanCreate { get; private set; }
    public IReadOnlyList<PositionRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Position,
                PermissionActions.View))
        {
            return Forbid();
        }
        PageSize = await preferences.GetListPageSizeAsync();
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Position,
            PermissionActions.Create);
        Items = await (
            from position in db.Positions.AsNoTracking()
            join company in db.Companies.AsNoTracking()
                on position.CompanyId equals company.Id
            join department in db.Departments.AsNoTracking()
                on position.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            where !position.IsDeleted
            orderby position.Code
            select new PositionRow(
                position.Id,
                position.Code,
                position.ReferenceCode,
                position.Name,
                company.DisplayName,
                department == null ? null : department.Name,
                position.Level,
                position.IsManagerial,
                position.IsActive,
                db.UserPositions.Count(x => x.PositionId == position.Id),
                db.PositionParents.Count(x =>
                    x.ChildPositionId == position.Id)))
            .ToListAsync();
        return Page();
    }

    public sealed record PositionRow(
        Guid Id,
        string Code,
        string? ReferenceCode,
        string Name,
        string Company,
        string? Department,
        int? Level,
        bool IsManagerial,
        bool IsActive,
        int UserCount,
        int ParentCount);
}
