using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Communication;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Security;

namespace SOP.Pages.Users;

[Authorize(Policy = PermissionPolicies.UserView)]
public sealed class CreateModel(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IPermissionChecker permissionChecker,
    AccountTokenService tokenService,
    IEmailDelivery emailDelivery,
    IHostEnvironment environment,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty] public UserInputModel Input { get; set; } = new();
    [BindProperty] public bool AllowPrimaryRoleOwnRecords { get; set; }
    public IReadOnlyList<UserRoleOption> Roles { get; private set; } = [];
    public IReadOnlyList<UserCompanyOption> Companies { get; private set; } = [];
    public IReadOnlyList<UserBranchOption> Branches { get; private set; } = [];
    public IReadOnlyList<UserWarehouseOption> Warehouses { get; private set; } = [];
    public string? ParentCode { get; private set; }
    public string? ParentLabel { get; private set; }
    public UserFormViewModel Form => new()
    {
        Input = Input,
        Roles = Roles,
        Companies = Companies,
        Branches = Branches,
        Warehouses = Warehouses,
        IsCreate = true
    };

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Create)) return Forbid();
        await LoadOptionsAsync();
        if (!await LoadParentContextAsync(setDefaults: true)) return NotFound();
        var guest = Roles.SingleOrDefault(x => x.Name == "Guest");
        if (guest is not null) { Input.SelectedRoleIds = [guest.Id]; Input.PrimaryRoleId = guest.Id; }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Create)) return Forbid();
        await LoadOptionsAsync();
        if (!await LoadParentContextAsync(setDefaults: false)) return NotFound();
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
        if (Input.SetupMethod == "Password" && string.IsNullOrWhiteSpace(Input.InitialPassword))
            ModelState.AddModelError("Input.InitialPassword", "Password awal wajib diisi.");
        if (!ModelState.IsValid) return Page();

        var selectedRoles = Roles.Where(x => Input.SelectedRoleIds.Contains(x.Id)).ToList();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = Input.Username.Trim(), Email = Input.Email.Trim(),
            EmailCanonical = EmailCanonicalizer.Canonicalize(Input.Email), EmailConfirmed = true,
            FullName = Input.FullName.Trim(), PhoneNumber = Input.Phone?.Trim(),
            PreferredLanguage = Input.PreferredLanguage, PreferredTimezone = Input.PreferredTimezone,
            DefaultCompanyId = Input.DefaultCompanyId, DefaultBranchId = Input.DefaultBranchId, DefaultWarehouseId = Input.DefaultWarehouseId,
            MustChangePassword = Input.MustChangePassword,
            Status = Input.SetupMethod == "Password" ? UserStatuses.Active : UserStatuses.Invited,
            InternalNote = Input.InternalNote?.Trim(), PrimaryRoleId = Input.PrimaryRoleId
        };
        var result = Input.SetupMethod == "Password"
            ? await userManager.CreateAsync(user, Input.InitialPassword!)
            : await userManager.CreateAsync(user);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return Page();
        }

        result = await userManager.AddToRolesAsync(user, selectedRoles.Select(x => x.Name));
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return Page();
        }
        db.UserRoleScopePolicies.AddRange(selectedRoles.SelectMany(role =>
            ScopeDimensions.All.Select(dimension => new UserRoleScopePolicy
            {
                UserId = user.Id,
                RoleId = role.Id,
                DimensionType = dimension,
                ScopeMode = AllowPrimaryRoleOwnRecords && role.Id == Input.PrimaryRoleId &&
                            dimension == ScopeDimensions.Ownership
                    ? ScopeModes.Own
                    : ScopeModes.None
            })));
        await db.SaveChangesAsync();

        var invitationEmailSent = false;
        var invitationCapturedLocally = false;
        if (Input.SetupMethod == "Invite")
        {
            var token = await tokenService.CreateAsync(user.Id, TokenPurposes.SetPassword, TimeSpan.FromDays(2));
            var invitationLink = Url.Page(
                "/Account/Register",
                null,
                new { email = user.Email, token },
                Request.Scheme)!;
            if (environment.IsDevelopment())
            {
                TempData["InvitationLink"] = invitationLink;
            }
            var delivery = await emailDelivery.SendAsync(new EmailMessage(
                user.Email!,
                SOP.Localization.UiText.Get("SOP ERP account activation"),
                SOP.Localization.UiText.Get("Activate your account using the following link (valid for 2 days): {0}", invitationLink),
                $"<p><a href=\"{System.Net.WebUtility.HtmlEncode(invitationLink)}\">"
                + System.Net.WebUtility.HtmlEncode(SOP.Localization.UiText.Get("Activate your account")) + "</a>. "
                + System.Net.WebUtility.HtmlEncode(SOP.Localization.UiText.Get("The link is valid for 2 days.")) + "</p>"));
            invitationEmailSent = delivery.Succeeded;
            invitationCapturedLocally = delivery.Succeeded && delivery.Channel == "local-demo";
            await audit.WriteAsync(
                User,
                delivery.Succeeded ? invitationCapturedLocally ? "INVITATION_EMAIL_CAPTURED" : "INVITATION_EMAIL_SENT" : "INVITATION_EMAIL_FAILED",
                PermissionResources.User,
                user.Id.ToString(),
                delivery.Succeeded
                    ? invitationCapturedLocally ? "Invitation captured in administrator local demo inbox." : "Email aktivasi user dikirim."
                    : $"Email aktivasi gagal; code={delivery.ErrorCode}.");
        }
        await audit.WriteAsync(User, "CREATE", PermissionResources.User, user.Id.ToString(), $"membuat user {user.FullName} dengan status {user.Status}.");
        TempData["Success"] = Input.SetupMethod == "Invite"
            ? invitationEmailSent
                ? invitationCapturedLocally ? "User dibuat; undangan tersimpan di Demo email inbox administrator. Tidak ada email eksternal dikirim." : "User dibuat dan email aktivasi berhasil dikirim."
                : environment.IsDevelopment()
                    ? "User dibuat; tautan aktivasi Development tersedia."
                    : "User dibuat, tetapi email aktivasi gagal. Periksa readiness email lalu kirim ulang undangan."
            : "User aktif berhasil dibuat.";
        return ParentId.HasValue && ParentType is "company" or "branch" or "warehouse"
            ? RedirectToPage(
                "/MasterData/Overview",
                pageHandler: null,
                routeValues: new { type = ParentType, id = ParentId },
                fragment: "relation-user")
            : RedirectToPage("/Users/Index");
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
    }

    private async Task<bool> LoadParentContextAsync(bool setDefaults)
    {
        if (!ParentId.HasValue || string.IsNullOrWhiteSpace(ParentType)) return true;
        if (ParentType == "company")
        {
            var company = await db.Companies.AsNoTracking()
                .Where(x => x.Id == ParentId.Value && !x.IsDeleted)
                .Select(x => new { x.Code })
                .SingleOrDefaultAsync();
            if (company is null) return false;
            ParentCode = company.Code;
            ParentLabel = "Company";
            if (setDefaults) Input.DefaultCompanyId = ParentId.Value;
            return true;
        }
        if (ParentType == "branch")
        {
            var branch = Branches.SingleOrDefault(x => x.Id == ParentId.Value);
            if (branch is null) return false;
            ParentCode = branch.Code;
            ParentLabel = "Branch";
            if (setDefaults)
            {
                Input.DefaultCompanyId = branch.CompanyId;
                Input.DefaultBranchId = branch.Id;
            }
            return true;
        }
        if (ParentType == "warehouse")
        {
            var warehouse = Warehouses.SingleOrDefault(x => x.Id == ParentId.Value);
            if (warehouse is null) return false;
            ParentCode = warehouse.Code;
            ParentLabel = "Warehouse";
            if (setDefaults)
            {
                Input.DefaultWarehouseId = warehouse.Id;
                Input.DefaultBranchId = warehouse.BranchId;
                Input.DefaultCompanyId = Branches.FirstOrDefault(x => x.Id == warehouse.BranchId)?.CompanyId;
            }
            return true;
        }
        return false;
    }

    private void ValidateRoles()
    {
        Input.SelectedRoleIds = Input.SelectedRoleIds.Distinct().ToList();
        if (Input.SelectedRoleIds.Count == 0) ModelState.AddModelError("Input.SelectedRoleIds", "Pilih minimal satu role.");
        if (!Input.PrimaryRoleId.HasValue || !Input.SelectedRoleIds.Contains(Input.PrimaryRoleId.Value)) ModelState.AddModelError("Input.PrimaryRoleId", "Primary role harus termasuk role yang dipilih.");
        if (Input.SelectedRoleIds.Any(id => Roles.All(x => x.Id != id))) ModelState.AddModelError("Input.SelectedRoleIds", "Role tidak valid.");
    }
}
