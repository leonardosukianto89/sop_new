using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Positions;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPositionService positionService) : PageModel
{
    public PositionView PositionItem { get; private set; } = null!;
    public IReadOnlyList<UserAssignmentView> Users { get; private set; } = [];
    public IReadOnlyList<RelationView> Parents { get; private set; } = [];
    public IReadOnlyList<RelationView> Children { get; private set; } = [];
    public IReadOnlyList<AuditView> AuditItems { get; private set; } = [];
    public IReadOnlyList<Option> UserOptions { get; private set; } = [];
    public IReadOnlyList<Option> DepartmentOptions { get; private set; } = [];
    public IReadOnlyList<PositionOption> PositionOptions { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly OpenEnded { get; } = new(9999, 12, 31);

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostAddUserAsync(
        Guid id,
        Guid userId,
        Guid? departmentId,
        bool isPrimary,
        DateOnly validFrom,
        DateOnly validTo,
        long expectedVersion)
    {
        var result = await positionService.AddUserAsync(
            User,
            new AddUserPositionCommand(
                id,
                userId,
                departmentId,
                isPrimary,
                validFrom,
                validTo,
                expectedVersion));
        return CommandResult(result, id, "User assignment berhasil ditambahkan.", "users");
    }

    public async Task<IActionResult> OnPostAddParentAsync(
        Guid id,
        Guid parentPositionId,
        DateOnly validFrom,
        DateOnly validTo,
        long expectedVersion)
    {
        var result = await positionService.AddParentAsync(
            User,
            new AddPositionParentCommand(
                id,
                parentPositionId,
                validFrom,
                validTo,
                expectedVersion));
        return CommandResult(result, id, "Parent Position berhasil ditambahkan.", "parents");
    }

    public async Task<IActionResult> OnPostAddChildAsync(
        Guid id,
        Guid childPositionId,
        DateOnly validFrom,
        DateOnly validTo)
    {
        var childVersion = await db.Positions.AsNoTracking()
            .Where(x => x.Id == childPositionId && !x.IsDeleted)
            .Select(x => (long?)x.Version)
            .SingleOrDefaultAsync();
        if (!childVersion.HasValue)
        {
            TempData["Error"] = "Child Position tidak ditemukan.";
            return Redirect(id, "children");
        }
        var result = await positionService.AddParentAsync(
            User,
            new AddPositionParentCommand(
                childPositionId,
                id,
                validFrom,
                validTo,
                childVersion.Value));
        return CommandResult(result, id, "Child Position berhasil ditambahkan.", "children");
    }

    private IActionResult CommandResult(
        PositionCommandResult result,
        Guid id,
        string success,
        string fragment)
    {
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? success : result.Error;
        return Redirect(id, fragment);
    }

    private IActionResult Redirect(Guid id, string fragment) =>
        RedirectToPage(
            "/Positions/Overview",
            pageHandler: null,
            routeValues: new { id },
            fragment: fragment);

    private async Task<bool> LoadAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Position,
                PermissionActions.View))
        {
            return false;
        }
        var loadedPosition = await (
            from position in db.Positions.AsNoTracking()
            join company in db.Companies.AsNoTracking()
                on position.CompanyId equals company.Id
            join department in db.Departments.AsNoTracking()
                on position.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            where position.Id == id && !position.IsDeleted
            select new PositionView(
                position.Id,
                position.Code,
                position.ReferenceCode,
                position.Name,
                position.Description,
                position.CompanyId,
                company.Code,
                company.DisplayName,
                position.DepartmentId,
                department == null ? null : department.Code,
                department == null ? null : department.Name,
                position.Level,
                position.IsManagerial,
                position.IsActive,
                position.InternalNote,
                position.CreatedAt,
                position.UpdatedAt,
                position.Version))
            .SingleOrDefaultAsync();
        if (loadedPosition is null) return false;
        PositionItem = loadedPosition;

        Users = await (
            from assignment in db.UserPositions.AsNoTracking()
            join user in db.Users.AsNoTracking()
                on assignment.UserId equals user.Id
            join department in db.Departments.AsNoTracking()
                on assignment.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            where assignment.PositionId == id
            orderby assignment.ValidTo descending, user.FullName
            select new UserAssignmentView(
                assignment.Id,
                user.Id,
                user.UserName!,
                user.FullName,
                user.UserName!,
                department == null ? null : department.Code + " - " + department.Name,
                assignment.IsPrimary,
                assignment.ValidFrom,
                assignment.ValidTo))
            .ToListAsync();
        Parents = await (
            from relation in db.PositionParents.AsNoTracking()
            join position in db.Positions.AsNoTracking()
                on relation.ParentPositionId equals position.Id
            where relation.ChildPositionId == id
            orderby position.Level, position.Code
            select new RelationView(
                relation.Id,
                position.Id,
                position.Code,
                position.Name,
                position.Level,
                relation.ValidFrom,
                relation.ValidTo))
            .ToListAsync();
        Children = await (
            from relation in db.PositionParents.AsNoTracking()
            join position in db.Positions.AsNoTracking()
                on relation.ChildPositionId equals position.Id
            where relation.ParentPositionId == id
            orderby position.Level, position.Code
            select new RelationView(
                relation.Id,
                position.Id,
                position.Code,
                position.Name,
                position.Level,
                relation.ValidFrom,
                relation.ValidTo))
            .ToListAsync();
        AuditItems = await db.AuditLogs.AsNoTracking()
            .Where(x =>
                x.Resource == PermissionResources.Position &&
                x.EntityId == id.ToString())
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .Select(x => new AuditView(
                x.ActorName, x.Action, x.Summary, x.CreatedAt))
            .ToListAsync();
        UserOptions = await db.Users.AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                x.Status == SOPMODEL.Entities.UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new Option(x.Id, x.UserName + " - " + x.FullName))
            .ToListAsync();
        DepartmentOptions = await db.Departments.AsNoTracking()
            .Where(x => x.CompanyId == PositionItem.CompanyId)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code + " - " + x.Name))
            .ToListAsync();
        PositionOptions = await db.Positions.AsNoTracking()
            .Where(x =>
                x.CompanyId == PositionItem.CompanyId &&
                x.Id != id &&
                !x.IsDeleted)
            .OrderBy(x => x.Level)
            .ThenBy(x => x.Code)
            .Select(x => new PositionOption(
                x.Id, x.Code + " - " + x.Name, x.Version))
            .ToListAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Position,
            PermissionActions.Edit);
        return true;
    }

    public sealed record PositionView(
        Guid Id,
        string Code,
        string? ReferenceCode,
        string Name,
        string? Description,
        Guid CompanyId,
        string CompanyCode,
        string CompanyName,
        Guid? DepartmentId,
        string? DepartmentCode,
        string? DepartmentName,
        int? Level,
        bool IsManagerial,
        bool IsActive,
        string? InternalNote,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        long Version);

    public sealed record UserAssignmentView(
        Guid Id,
        Guid UserId,
        string UserCode,
        string Name,
        string UserName,
        string? Department,
        bool IsPrimary,
        DateOnly ValidFrom,
        DateOnly ValidTo);

    public sealed record RelationView(
        Guid Id,
        Guid PositionId,
        string Code,
        string Name,
        int? Level,
        DateOnly ValidFrom,
        DateOnly ValidTo);

    public sealed record AuditView(
        string Actor,
        string Action,
        string Summary,
        DateTime CreatedAt);

    public sealed record Option(Guid Id, string Label);
    public sealed record PositionOption(Guid Id, string Label, long Version);
}
