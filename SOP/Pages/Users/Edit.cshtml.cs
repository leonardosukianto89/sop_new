using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Security;

namespace SOP.Pages.Users;

[Authorize(Policy = PermissionPolicies.UserView)]
public sealed partial class EditModel(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IPermissionChecker permissionChecker,
    AuditService audit,
    AccountTokenService tokenService) : PageModel
{
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public UserInputModel Input { get; set; } = new();
    public IReadOnlyList<UserRoleOption> Roles { get; private set; } = [];
    public IReadOnlyList<UserCompanyOption> Companies { get; private set; } = [];
    public IReadOnlyList<UserBranchOption> Branches { get; private set; } = [];
    public IReadOnlyList<UserWarehouseOption> Warehouses { get; private set; } = [];
    public IReadOnlyList<ScopeOption> Departments { get; private set; } = [];
    public IReadOnlyList<ScopeAssignmentItem> ScopeAssignments { get; private set; } = [];
    public IReadOnlyList<AuditItem> AuditItems { get; private set; } = [];
    public IdentitySummary Identity { get; private set; } = new(false, false, null, null, 0, null);
    public long Version { get; private set; }
    public UserFormViewModel Form => new()
    {
        Input = Input,
        Roles = Roles,
        Companies = Companies,
        Branches = Branches,
        Warehouses = Warehouses,
        IsCreate = false
    };

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Edit)) return Forbid();
        await LoadOptionsAsync();
        return await LoadUserAsync(id) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Edit)) return Forbid();
        if (id != Input.Id) return BadRequest();
        await LoadOptionsAsync();
        ValidateRoles();
        try
        {
            Input.DefaultCompanyId = await UserTransactionDefaultPolicy.ValidateAsync(db, Input.DefaultCompanyId,
                Input.DefaultBranchId, Input.DefaultWarehouseId, HttpContext.RequestAborted);
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError("Input.DefaultCompanyId", SOP.Localization.UiText.Message(exception.Message));
        }
        if (!ModelState.IsValid) return Page();

        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null || user.IsDeleted) return NotFound();
        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed) ? parsed : Guid.Empty;
        if (user.IsBuiltinAdmin && actorId != user.Id) return Forbid();

        if (BaseVersion <= 0 || user.Version != BaseVersion)
        {
            ModelState.AddModelError(string.Empty, "VERSION_CONFLICT: User sudah berubah. Muat ulang halaman.");
            await LoadUserAsync(id);
            return Page();
        }
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync() : null;
        user.Version++;
        user.UserName = Input.Username.Trim();
        user.Email = Input.Email.Trim();
        user.EmailCanonical = EmailCanonicalizer.Canonicalize(Input.Email);
        user.FullName = Input.FullName.Trim();
        user.PhoneNumber = Input.Phone?.Trim();
        user.Status = user.IsBuiltinAdmin ? UserStatuses.Active : Input.Status;
        user.PreferredLanguage = Input.PreferredLanguage;
        user.PreferredTimezone = Input.PreferredTimezone;
        user.DefaultCompanyId = Input.DefaultCompanyId;
        user.DefaultBranchId = Input.DefaultBranchId;
        user.DefaultWarehouseId = Input.DefaultWarehouseId;
        user.MustChangePassword = Input.MustChangePassword;
        user.InternalNote = Input.InternalNote?.Trim();
        user.PrimaryRoleId = Input.PrimaryRoleId;
        user.UpdatedAt = DateTime.UtcNow;

        var currentRoles = await userManager.GetRolesAsync(user);
        var desiredRoles = Roles.Where(x => Input.SelectedRoleIds.Contains(x.Id)).Select(x => x.Name).ToList();
        var removeResult = await userManager.RemoveFromRolesAsync(user, currentRoles.Except(desiredRoles));
        var addResult = await userManager.AddToRolesAsync(user, desiredRoles.Except(currentRoles));
        var updateResult = await userManager.UpdateAsync(user);
        var errors = removeResult.Errors.Concat(addResult.Errors).Concat(updateResult.Errors).ToList();
        if (errors.Count > 0)
        {
            foreach (var error in errors) ModelState.AddModelError(string.Empty, error.Description);
            return Page();
        }

        await userManager.UpdateSecurityStampAsync(user);
        await audit.WriteAsync(User, "UPDATE", PermissionResources.User, user.Id.ToString(), $"memperbarui profil dan role {user.FullName}.");
        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = "User berhasil diperbarui. Sesi aktif user telah diperbarui.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRevokeSessionsAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Edit))
            return Forbid();
        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null || user.IsDeleted) return NotFound();
        await userManager.UpdateSecurityStampAsync(user);
        await audit.WriteAsync(User, "REVOKE_SESSION", PermissionResources.User,
            user.Id.ToString(), $"mencabut seluruh sesi {user.FullName}.");
        TempData["Success"] = "Seluruh sesi user telah dicabut.";
        return RedirectToPage("/Users/Edit", null, new { id }, "session");
    }

    public async Task<IActionResult> OnPostResetLinkAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.User, PermissionActions.Edit))
            return Forbid();
        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null || user.IsDeleted) return NotFound();
        var token = await tokenService.CreateAsync(
            user.Id, TokenPurposes.ResetPassword, TimeSpan.FromHours(2));
        TempData["ResetLink"] = Url.Page(
            "/Account/ResetPassword",
            null,
            new { email = user.Email, token },
            Request.Scheme);
        await audit.WriteAsync(User, "RESET_LINK", PermissionResources.User,
            user.Id.ToString(), $"membuat reset link untuk {user.FullName}.");
        return RedirectToPage("/Users/Edit", null, new { id }, "identity");
    }

    private async Task<bool> LoadUserAsync(Guid id)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (user is null) return false;
        var roleIds = await db.UserRoles.Where(x => x.UserId == id).Select(x => x.RoleId).ToListAsync();
        Input = new UserInputModel
        {
            Id = user.Id, Username = user.UserName!, Email = user.Email!, FullName = user.FullName,
            Phone = user.PhoneNumber, Status = user.Status, PreferredLanguage = user.PreferredLanguage,
            PreferredTimezone = user.PreferredTimezone, DefaultCompanyId = user.DefaultCompanyId, DefaultBranchId = user.DefaultBranchId,
            DefaultWarehouseId = user.DefaultWarehouseId, MustChangePassword = user.MustChangePassword,
            InternalNote = user.InternalNote,
            IsBuiltinAdmin = user.IsBuiltinAdmin, PrimaryRoleId = user.PrimaryRoleId, SelectedRoleIds = roleIds
        };
        Version = user.Version; BaseVersion = user.Version;
        await LoadAccessListsAsync(user.Id, HttpContext.RequestAborted);
        Identity = new IdentitySummary(
            user.PasswordHash is not null,
            user.EmailConfirmed,
            user.PasswordChangedAt,
            user.LastLoginAt,
            user.AccessFailedCount,
            user.LockoutEnd);

        var policies = await db.UserRoleScopePolicies.AsNoTracking()
            .Where(x => x.UserId == id && roleIds.Contains(x.RoleId))
            .ToListAsync();
        var policyIds = policies.Select(x => x.Id).ToList();
        var values = await db.UserRoleScopeValues.AsNoTracking()
            .Where(x => policyIds.Contains(x.ScopePolicyId))
            .ToListAsync();
        ScopeAssignments = Roles.Where(x => roleIds.Contains(x.Id))
            .Select(role => new ScopeAssignmentItem(
                role.Id,
                role.Code,
                role.Name,
                user.PrimaryRoleId == role.Id,
                ScopeDimensions.All.Select(dimension =>
                {
                    var policy = policies.SingleOrDefault(x =>
                        x.RoleId == role.Id && x.DimensionType == dimension);
                    return new ScopeDimensionItem(
                        dimension,
                        policy?.ScopeMode ?? ScopeModes.None,
                        policy is null
                            ? []
                            : values.Where(x => x.ScopePolicyId == policy.Id)
                                .Select(x => x.ScopeId).ToList());
                }).ToList()))
            .ToList();
        AuditItems = await db.AuditLogs.AsNoTracking()
            .Where(x => x.Resource == PermissionResources.User &&
                        x.EntityId == id.ToString())
            .OrderByDescending(x => x.CreatedAt)
            .Take(50)
            .Select(x => new AuditItem(
                x.ActorName, x.Action, x.Summary, x.CreatedAt))
            .ToListAsync();
        return true;
    }

    private async Task LoadOptionsAsync()
    {
        Roles = await db.Roles.AsNoTracking().Where(x => !x.IsDeleted).OrderByDescending(x => x.Priority)
            .Select(x => new UserRoleOption(x.Id, x.Code, x.Name!, x.IsSystem)).ToListAsync();
        using var entry = db.BeginTransactionEntry();
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new UserBranchOption(x.Id, x.CompanyId, x.Code, x.Name)).ToListAsync();
        var companyIds = Branches.Select(x => x.CompanyId).Distinct().ToArray();
        Companies = await db.Companies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && companyIds.Contains(x.Id))
            .OrderBy(x => x.Code).Select(x => new UserCompanyOption(x.Id, x.Code, x.DisplayName)).ToListAsync();
        Warehouses = await db.Warehouses.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new UserWarehouseOption(x.Id, x.BranchId, x.Code, x.Name)).ToListAsync();
        Departments = await db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new ScopeOption(x.Id, x.Code + " · " + x.Name)).ToListAsync();
    }

    public IReadOnlyList<ScopeOption> ScopeOptions(string dimension) => dimension switch
    {
        ScopeDimensions.Branch => Branches
            .Select(x => new ScopeOption(x.Id, $"{x.Code} · {x.Name}")).ToList(),
        ScopeDimensions.Warehouse => Warehouses
            .Select(x => new ScopeOption(x.Id, $"{x.Code} · {x.Name}")).ToList(),
        ScopeDimensions.Department => Departments,
        _ => []
    };

    private void ValidateRoles()
    {
        Input.SelectedRoleIds = Input.SelectedRoleIds.Distinct().ToList();
        if (Input.SelectedRoleIds.Count == 0) ModelState.AddModelError("Input.SelectedRoleIds", "Pilih minimal satu role.");
        if (!Input.PrimaryRoleId.HasValue || !Input.SelectedRoleIds.Contains(Input.PrimaryRoleId.Value)) ModelState.AddModelError("Input.PrimaryRoleId", "Primary role harus termasuk role yang dipilih.");
        if (Input.SelectedRoleIds.Any(id => Roles.All(x => x.Id != id))) ModelState.AddModelError("Input.SelectedRoleIds", "Role tidak valid.");
    }

    public sealed record IdentitySummary(
        bool HasLocalPassword,
        bool EmailConfirmed,
        DateTime? PasswordChangedAt,
        DateTime? LastLoginAt,
        int FailedLoginCount,
        DateTimeOffset? LockoutEnd);

    public sealed record ScopeAssignmentItem(
        Guid RoleId,
        string RoleCode,
        string RoleName,
        bool IsPrimary,
        IReadOnlyList<ScopeDimensionItem> Dimensions);

    public sealed record ScopeDimensionItem(
        string Dimension,
        string Mode,
        IReadOnlyList<Guid> SelectedIds);

    public sealed record ScopeOption(Guid Id, string Label);

    public sealed record AuditItem(
        string ActorName,
        string Action,
        string Summary,
        DateTime CreatedAt);
}
