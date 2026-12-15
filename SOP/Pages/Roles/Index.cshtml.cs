using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.Roles;

[Authorize(Policy = PermissionPolicies.RoleView)]
public sealed class IndexModel(
    ApplicationDbContext db,
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit,
    UiPreferenceService uiPreferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Type { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "priority";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;
    [BindProperty] public List<Guid> SelectedIds { get; set; } = [];
    public IReadOnlyList<RoleListItem> Roles { get; private set; } = [];
    public int PageSize { get; private set; }
    public int FilteredCount { get; private set; }
    public int TotalPages { get; private set; }
    public int FirstItemNumber => FilteredCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, FilteredCount);

    public async Task OnGetAsync()
    {
        var query = db.Roles.AsNoTracking().Where(x => !x.IsDeleted);
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            query = query.Where(x => x.Code.Contains(term) || x.Name!.Contains(term) || (x.Description != null && x.Description.Contains(term)));
        }
        if (Type == "system") query = query.Where(x => x.IsSystem);
        if (Type == "custom") query = query.Where(x => !x.IsSystem);

        PageSize = await uiPreferences.GetListPageSizeAsync();
        FilteredCount = await query.CountAsync();
        TotalPages = Math.Max(1, (int)Math.Ceiling(FilteredCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc";
        query = ApplySort(query, Sort, Direction == "desc");

        Roles = await query.Skip((CurrentPage - 1) * PageSize).Take(PageSize)
            .Select(x => new RoleListItem(x.Id, x.Code, x.Name!, x.Description, x.IsSystem, x.IsDefault, x.Priority,
                db.UserRoles.Count(ur => ur.RoleId == x.Id), x.UpdatedAt))
            .ToListAsync();
    }

    public string NextDirection(string column)
        => Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column)
        => Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private IQueryable<ApplicationRole> ApplySort(
        IQueryable<ApplicationRole> query,
        string sort,
        bool descending)
        => (sort, descending) switch
        {
            ("name", true) => query.OrderByDescending(x => x.Name),
            ("name", false) => query.OrderBy(x => x.Name),
            ("type", true) => query.OrderByDescending(x => x.IsSystem).ThenBy(x => x.Name),
            ("type", false) => query.OrderBy(x => x.IsSystem).ThenBy(x => x.Name),
            ("users", true) => query.OrderByDescending(x =>
                db.UserRoles.Count(ur => ur.RoleId == x.Id)).ThenBy(x => x.Name),
            ("users", false) => query.OrderBy(x =>
                db.UserRoles.Count(ur => ur.RoleId == x.Id)).ThenBy(x => x.Name),
            ("updated", true) => query.OrderByDescending(x => x.UpdatedAt),
            ("updated", false) => query.OrderBy(x => x.UpdatedAt),
            ("priority", false) => query.OrderBy(x => x.Priority).ThenBy(x => x.Name),
            _ => query.OrderByDescending(x => x.Priority).ThenBy(x => x.Name)
        };

    private static string NormalizeSort(string? sort)
        => sort?.Trim().ToLowerInvariant() switch
        {
            "name" => "name",
            "type" => "type",
            "users" => "users",
            "updated" => "updated",
            _ => "priority"
        };

    public async Task<IActionResult> OnPostCloneAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Role, PermissionActions.Create)) return Forbid();
        var source = await db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (source is null) return NotFound();

        var nameBase = $"{source.Name} Copy";
        var name = nameBase;
        var counter = 2;
        while (await roleManager.RoleExistsAsync(name)) name = $"{nameBase} {counter++}";

        var clone = new ApplicationRole
        {
            Id = Guid.NewGuid(), Code = await codeService.NextRoleCodeAsync(), Name = name,
            Description = source.Description, Priority = source.Priority, InternalNote = $"Clone dari {source.Code}",
            IsSystem = false, IsDefault = false
        };
        var result = await roleManager.CreateAsync(clone);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(x => x.Description));
            return RedirectToPage();
        }

        var permissions = await db.RolePermissions.AsNoTracking().Where(x => x.RoleId == source.Id).ToListAsync();
        db.RolePermissions.AddRange(permissions.Select(x => new RolePermission
        {
            RoleId = clone.Id, Resource = x.Resource, Action = x.Action, IsAllowed = x.IsAllowed
        }));
        var fieldAccesses = await db.RoleFieldAccesses.AsNoTracking()
            .Where(x => x.RoleId == source.Id).ToListAsync();
        db.RoleFieldAccesses.AddRange(fieldAccesses.Select(x => new RoleFieldAccess
        {
            RoleId = clone.Id,
            FieldDefinitionId = x.FieldDefinitionId,
            TableVisible = x.TableVisible,
            TableOrder = x.TableOrder,
            FormVisible = x.FormVisible,
            FormOrder = x.FormOrder,
            IsReadOnly = x.IsReadOnly,
            CanViewUnmasked = x.CanViewUnmasked
        }));
        await db.SaveChangesAsync();
        await audit.WriteAsync(User, "CLONE", PermissionResources.Role, clone.Id.ToString(), $"meng-clone role {source.Name} menjadi {clone.Name}.");
        TempData["Success"] = "Role berhasil di-clone.";
        return RedirectToPage("/Roles/Edit", new { id = clone.Id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Role, PermissionActions.Delete)) return Forbid();
        var role = await roleManager.FindByIdAsync(id.ToString());
        if (role is null || role.IsDeleted) return NotFound();
        if (role.IsSystem)
        {
            TempData["Error"] = "System role tidak dapat dihapus.";
            return RedirectToPage();
        }

        var users = await (from userRole in db.UserRoles join user in db.Users on userRole.UserId equals user.Id where userRole.RoleId == id select user).ToListAsync();
        foreach (var user in users)
        {
            await userManager.RemoveFromRoleAsync(user, role.Name!);
            var remainingRoleIds = await db.UserRoles.Where(x => x.UserId == user.Id).Select(x => x.RoleId).ToListAsync();
            if (remainingRoleIds.Count == 0)
            {
                await userManager.AddToRoleAsync(user, "Guest");
                user.PrimaryRoleId = await db.Roles.Where(x => x.Name == "Guest").Select(x => x.Id).SingleAsync();
            }
            else if (user.PrimaryRoleId == id)
            {
                user.PrimaryRoleId = remainingRoleIds[0];
            }
            await userManager.UpdateSecurityStampAsync(user);
        }

        role.IsDeleted = true;
        role.IsDefault = false;
        role.UpdatedAt = DateTime.UtcNow;
        await roleManager.UpdateAsync(role);
        await audit.WriteAsync(User, "DELETE", PermissionResources.Role, role.Id.ToString(), $"menghapus role {role.Name} secara soft delete.");
        TempData["Success"] = "Role dihapus dan assignment aktif telah dicabut.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostBulkDeleteAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Role,
                PermissionActions.Delete))
        {
            return Forbid();
        }

        var selectedIds = SelectedIds
            .Where(x => x != Guid.Empty)
            .Distinct()
            .Take(201)
            .ToList();
        if (selectedIds.Count == 0)
        {
            TempData["Error"] = "Pilih minimal satu role untuk dihapus.";
            return RedirectToPage();
        }
        if (selectedIds.Count > 200)
        {
            TempData["Error"] = "Maksimal 200 role dapat dihapus sekaligus.";
            return RedirectToPage();
        }

        var roles = await db.Roles
            .Where(x => selectedIds.Contains(x.Id) && !x.IsDeleted && !x.IsSystem)
            .ToListAsync();
        foreach (var role in roles)
        {
            var users = await (
                from userRole in db.UserRoles
                join user in db.Users on userRole.UserId equals user.Id
                where userRole.RoleId == role.Id
                select user)
                .ToListAsync();
            foreach (var user in users)
            {
                await userManager.RemoveFromRoleAsync(user, role.Name!);
                var remainingRoleIds = await db.UserRoles
                    .Where(x => x.UserId == user.Id)
                    .Select(x => x.RoleId)
                    .ToListAsync();
                if (remainingRoleIds.Count == 0)
                {
                    await userManager.AddToRoleAsync(user, "Guest");
                    user.PrimaryRoleId = await db.Roles
                        .Where(x => x.Name == "Guest")
                        .Select(x => x.Id)
                        .SingleAsync();
                }
                else if (user.PrimaryRoleId == role.Id)
                {
                    user.PrimaryRoleId = remainingRoleIds[0];
                }
                await userManager.UpdateSecurityStampAsync(user);
            }

            role.IsDeleted = true;
            role.IsDefault = false;
            role.UpdatedAt = DateTime.UtcNow;
            await roleManager.UpdateAsync(role);
            await audit.WriteAsync(
                User,
                "DELETE",
                PermissionResources.Role,
                role.Id.ToString(),
                $"menghapus role {role.Name} melalui multiple soft delete.");
        }

        TempData["Success"] = $"{roles.Count} role berhasil dihapus dan assignment aktif telah dicabut.";
        var skipped = selectedIds.Count - roles.Count;
        if (skipped > 0)
            TempData["Error"] = $"{skipped} role dilewati karena merupakan system role atau sudah dihapus.";
        return RedirectToPage();
    }

    public sealed record RoleListItem(Guid Id, string Code, string Name, string? Description, bool IsSystem, bool IsDefault, int Priority, int UserCount, DateTime UpdatedAt)
    {
        public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => char.ToUpperInvariant(x[0])));
    }
}
