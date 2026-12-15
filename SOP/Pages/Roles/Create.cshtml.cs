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
public sealed class CreateModel(
    ApplicationDbContext db,
    RoleManager<ApplicationRole> roleManager,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : PageModel
{
    [BindProperty] public RoleInputModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Role, PermissionActions.Create)) return Forbid();
        Input.Code = await codeService.PeekRoleCodeAsync();
        Input.Permissions.First(x => x.Resource == PermissionResources.Dashboard && x.Action == PermissionActions.View).IsAllowed = true;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Role, PermissionActions.Create)) return Forbid();
        Input.Code = await codeService.NextRoleCodeAsync();
        if (!ModelState.IsValid) return Page();

        var referenceCode = Input.ReferenceCode?.Trim();
        if (!string.IsNullOrEmpty(referenceCode) && await db.Roles.AnyAsync(x =>
                !x.IsDeleted && x.ReferenceCode != null && x.ReferenceCode.ToUpper() == referenceCode.ToUpperInvariant()))
        {
            ModelState.AddModelError("Input.ReferenceCode", "Kode referensi role sudah digunakan.");
            return Page();
        }

        Input.Code = await codeService.NextRoleCodeAsync();
        var role = new ApplicationRole
        {
            Id = Guid.NewGuid(), Code = Input.Code, Name = Input.Name.Trim(), ReferenceCode = string.IsNullOrEmpty(referenceCode) ? null : referenceCode,
            Description = Input.Description?.Trim(), IsSystem = false, IsDefault = Input.IsDefault, Priority = Input.Priority,
            InternalNote = Input.InternalNote?.Trim()
        };
        if (Input.IsDefault)
        {
            await db.Roles.Where(x => x.IsDefault).ExecuteUpdateAsync(setters => setters.SetProperty(x => x.IsDefault, false));
        }

        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return Page();
        }

        db.RolePermissions.AddRange(Input.Permissions.Select(x => new RolePermission
        {
            RoleId = role.Id, Resource = x.Resource, Action = x.Action, IsAllowed = x.IsAllowed
        }));
        var viewResources = Input.Permissions
            .Where(x => x.Action == PermissionActions.View && x.IsAllowed)
            .Select(x => x.Resource)
            .ToArray();
        var fields = await db.FieldDefinitions.AsNoTracking()
            .Where(x => x.IsActive && viewResources.Contains(x.Resource))
            .ToListAsync();
        db.RoleFieldAccesses.AddRange(fields.Select(field => new RoleFieldAccess
        {
            RoleId = role.Id,
            FieldDefinitionId = field.Id,
            TableVisible = field.SupportsTable,
            TableOrder = field.DefaultTableOrder,
            FormVisible = field.SupportsForm,
            FormOrder = field.DefaultFormOrder
        }));
        await db.SaveChangesAsync();
        await audit.WriteAsync(User, "CREATE", PermissionResources.Role, role.Id.ToString(), $"membuat role {role.Name}.");
        TempData["Success"] = "Role berhasil dibuat.";
        return RedirectToPage("/Roles/Edit", new { id = role.Id });
    }
}
