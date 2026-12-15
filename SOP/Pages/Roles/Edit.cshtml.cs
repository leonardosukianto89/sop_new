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

[RequestFormLimits(ValueCountLimit = PermissionFormLimits.ValueCount)]
[Authorize(Policy = PermissionPolicies.RoleView)]
public sealed class EditModel(
    ApplicationDbContext db,
    RoleManager<ApplicationRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IPermissionChecker permissionChecker,
    AuditService audit) : PageModel
{
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public RoleInputModel Input { get; set; } = new();
    public int AssignedUserCount { get; private set; }
    public long Version { get; private set; }
    public IReadOnlyList<RoleFieldAccessItem> FieldAccesses { get; private set; } = [];
    public IReadOnlyList<AssignedUserItem> AssignedUsers { get; private set; } = [];
    public IReadOnlyList<AuditItem> AuditItems { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Role, PermissionActions.Edit)) return Forbid();
        return await LoadAsync(id) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Role, PermissionActions.Edit)) return Forbid();
        if (id != Input.Id) return BadRequest();
        AssignedUserCount = await db.UserRoles.CountAsync(x => x.RoleId == id);
        if (!ModelState.IsValid) return Page();

        var role = await roleManager.FindByIdAsync(id.ToString());
        if (role is null || role.IsDeleted) return NotFound();
        if (BaseVersion <= 0 || role.Version != BaseVersion)
        {
            ModelState.AddModelError(string.Empty, "VERSION_CONFLICT: Role sudah berubah. Muat ulang halaman.");
            await LoadAsync(id);
            return Page();
        }
        var referenceCode = Input.ReferenceCode?.Trim();
        if (!string.IsNullOrEmpty(referenceCode) && await db.Roles.AnyAsync(x =>
                !x.IsDeleted && x.Id != id && x.ReferenceCode != null && x.ReferenceCode.ToUpper() == referenceCode.ToUpperInvariant()))
        {
            ModelState.AddModelError("Input.ReferenceCode", "Kode referensi role sudah digunakan.");
            await LoadAsync(id);
            return Page();
        }

        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        role.Version++;
        role.Name = Input.Name.Trim();
        role.ReferenceCode = string.IsNullOrEmpty(referenceCode) ? null : referenceCode;
        role.Description = Input.Description?.Trim();
        role.Priority = Input.Priority;
        role.InternalNote = Input.InternalNote?.Trim();
        role.IsDefault = Input.IsDefault;
        role.UpdatedAt = DateTime.UtcNow;

        if (Input.IsDefault)
        {
            await db.Roles.Where(x => x.Id != id && x.IsDefault).ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsDefault, false));
        }

        var result = await roleManager.UpdateAsync(role);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return Page();
        }

        var existing = await db.RolePermissions.Where(x => x.RoleId == id).ToListAsync();
        foreach (var input in Input.Permissions)
        {
            var permission = existing.SingleOrDefault(x => x.Resource == input.Resource && x.Action == input.Action);
            if (permission is null)
            {
                db.RolePermissions.Add(new RolePermission { RoleId = id, Resource = input.Resource, Action = input.Action, IsAllowed = input.IsAllowed });
            }
            else
            {
                permission.IsAllowed = input.IsAllowed;
            }
        }
        await db.SaveChangesAsync();

        var assignedUserIds = await db.UserRoles.Where(x => x.RoleId == id).Select(x => x.UserId).ToListAsync();
        foreach (var userId in assignedUserIds)
        {
            var assignedUser = await userManager.FindByIdAsync(userId.ToString());
            if (assignedUser is not null) await userManager.UpdateSecurityStampAsync(assignedUser);
        }

        await audit.WriteAsync(User, "UPDATE", PermissionResources.Role, role.Id.ToString(), $"memperbarui role dan permission {role.Name}.");
        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = "Role dan permission berhasil diperbarui. Sesi user terkait telah diperbarui.";
        return RedirectToPage(new { id });
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (role is null) return false;
        var permissions = await db.RolePermissions.AsNoTracking().Where(x => x.RoleId == id).ToListAsync();
        Input = new RoleInputModel
        {
            Id = role.Id, Code = role.Code, Name = role.Name!, ReferenceCode = role.ReferenceCode,
            Description = role.Description, IsSystem = role.IsSystem, IsDefault = role.IsDefault,
            Priority = role.Priority, InternalNote = role.InternalNote,
            Permissions = RoleInputModel.BuildPermissions()
        };
        foreach (var item in Input.Permissions)
        {
            item.IsAllowed = permissions.SingleOrDefault(x => x.Resource == item.Resource && x.Action == item.Action)?.IsAllowed ?? false;
        }
        AssignedUserCount = await db.UserRoles.CountAsync(x => x.RoleId == id);
        Version = role.Version; BaseVersion = role.Version;
        FieldAccesses = await (
            from field in db.FieldDefinitions.AsNoTracking()
            join access in db.RoleFieldAccesses.AsNoTracking()
                    .Where(x => x.RoleId == id)
                on field.Id equals access.FieldDefinitionId into accessRows
            from access in accessRows.DefaultIfEmpty()
            where field.IsActive
            orderby field.Resource, field.DefaultFormOrder
            select new RoleFieldAccessItem(
                field.Id,
                field.Resource,
                field.FieldKey,
                field.Name,
                field.IsSensitive,
                access != null && access.TableVisible,
                access == null ? 0 : access.TableOrder,
                access != null && access.FormVisible,
                access == null ? 0 : access.FormOrder,
                access != null && access.IsReadOnly,
                access != null && access.CanViewUnmasked))
            .ToListAsync();
        var assignedUserIds = await db.UserRoles.AsNoTracking()
            .Where(x => x.RoleId == id)
            .Select(x => x.UserId)
            .ToListAsync();
        AssignedUsers = await db.Users.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.FullName)
            .Select(user => new AssignedUserItem(
                user.Id,
                user.FullName,
                user.UserName!,
                user.Email!,
                user.Status,
                assignedUserIds.Contains(user.Id),
                user.PrimaryRoleId == id,
                user.IsBuiltinAdmin))
            .ToListAsync();
        AuditItems = await db.AuditLogs.AsNoTracking()
            .Where(x => x.Resource == PermissionResources.Role &&
                        x.EntityId == id.ToString())
            .OrderByDescending(x => x.CreatedAt)
            .Take(50)
            .Select(x => new AuditItem(
                x.ActorName, x.Action, x.Summary, x.CreatedAt))
            .ToListAsync();
        return true;
    }

    public sealed record RoleFieldAccessItem(
        Guid FieldDefinitionId,
        string Resource,
        string FieldKey,
        string Name,
        bool IsSensitive,
        bool TableVisible,
        int TableOrder,
        bool FormVisible,
        int FormOrder,
        bool IsReadOnly,
        bool CanViewUnmasked);

    public sealed record AssignedUserItem(
        Guid Id,
        string FullName,
        string Username,
        string Email,
        string Status,
        bool IsAssigned,
        bool IsPrimary,
        bool IsBuiltinAdmin);

    public sealed record AuditItem(
        string ActorName,
        string Action,
        string Summary,
        DateTime CreatedAt);
}
