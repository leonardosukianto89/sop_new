using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPAPPLICATION.Communication;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.Users;

[Authorize(Policy = PermissionPolicies.UserView)]
public sealed class IndexModel(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IPermissionChecker permissionChecker,
    AccountTokenService tokenService,
    AuditService audit,
    IFieldAccessService fieldAccessService,
    UiPreferenceService uiPreferences,
    IEmailDelivery emailDelivery,
    IHostEnvironment environment) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? RoleId { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "name";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;
    [BindProperty] public List<Guid> SelectedIds { get; set; } = [];
    public IReadOnlyList<UserListItem> Users { get; private set; } = [];
    public IReadOnlyList<UserRoleOption> RoleFilters { get; private set; } = [];
    public int TotalCount { get; private set; }
    public int ActiveCount { get; private set; }
    public int InvitedCount { get; private set; }
    public int RestrictedCount { get; private set; }
    public int PageSize { get; private set; }
    public int FilteredCount { get; private set; }
    public int TotalPages { get; private set; }
    public int FirstItemNumber => FilteredCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, FilteredCount);

    public async Task OnGetAsync()
    {
        var fieldPolicy = await fieldAccessService.GetPolicyAsync(
            User,
            PermissionResources.User,
            auditUnmasked: true);
        var baseQuery = db.Users.AsNoTracking().Where(x => !x.IsDeleted);
        TotalCount = await baseQuery.CountAsync();
        ActiveCount = await baseQuery.CountAsync(x => x.Status == UserStatuses.Active);
        InvitedCount = await baseQuery.CountAsync(x => x.Status == UserStatuses.Invited);
        RestrictedCount = await baseQuery.CountAsync(x => x.Status == UserStatuses.Locked || x.Status == UserStatuses.Disabled);
        RoleFilters = await db.Roles.AsNoTracking().Where(x => !x.IsDeleted).OrderBy(x => x.Name)
            .Select(x => new UserRoleOption(x.Id, x.Code, x.Name!, x.IsSystem)).ToListAsync();

        var query = baseQuery;
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            query = fieldPolicy.IsTableVisible("email")
                ? query.Where(x =>
                    x.FullName.Contains(term) ||
                    x.UserName!.Contains(term) ||
                    x.Email!.Contains(term))
                : query.Where(x =>
                    x.FullName.Contains(term) ||
                    x.UserName!.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(Status)) query = query.Where(x => x.Status == Status);
        if (RoleId.HasValue) query = query.Where(x => db.UserRoles.Any(ur => ur.UserId == x.Id && ur.RoleId == RoleId.Value));

        PageSize = await uiPreferences.GetListPageSizeAsync();
        FilteredCount = await query.CountAsync();
        TotalPages = Math.Max(1, (int)Math.Ceiling(FilteredCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("desc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
        query = ApplySort(query, Sort, Direction == "desc");
        var users = await query.Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
        var items = new List<UserListItem>();
        foreach (var user in users)
        {
            var roles = await (from userRole in db.UserRoles join role in db.Roles on userRole.RoleId equals role.Id where userRole.UserId == user.Id && !role.IsDeleted orderby role.Priority descending select role.Name!).ToListAsync();
            items.Add(new UserListItem(
                user.Id,
                user.FullName,
                user.UserName!,
                fieldPolicy.ProtectTable("email", user.Email),
                user.Status,
                user.IsBuiltinAdmin,
                user.LastLoginAt,
                roles));
        }
        Users = items;
    }

    public string NextDirection(string column)
        => Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column)
        => Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IQueryable<ApplicationUser> ApplySort(
        IQueryable<ApplicationUser> query,
        string sort,
        bool descending)
        => (sort, descending) switch
        {
            ("username", true) => query.OrderByDescending(x => x.UserName),
            ("username", false) => query.OrderBy(x => x.UserName),
            ("status", true) => query.OrderByDescending(x => x.Status).ThenBy(x => x.FullName),
            ("status", false) => query.OrderBy(x => x.Status).ThenBy(x => x.FullName),
            ("login", true) => query.OrderByDescending(x => x.LastLoginAt).ThenBy(x => x.FullName),
            ("login", false) => query.OrderBy(x => x.LastLoginAt).ThenBy(x => x.FullName),
            ("name", true) => query.OrderByDescending(x => x.FullName),
            _ => query.OrderByDescending(x => x.IsBuiltinAdmin).ThenBy(x => x.FullName)
        };

    private static string NormalizeSort(string? sort)
        => sort?.Trim().ToLowerInvariant() switch
        {
            "username" => "username",
            "status" => "status",
            "login" => "login",
            _ => "name"
        };

    public async Task<IActionResult> OnPostResendInviteAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Edit)) return Forbid();
        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null || user.IsDeleted || user.Status != UserStatuses.Invited) return NotFound();
        var token = await tokenService.CreateAsync(user.Id, TokenPurposes.SetPassword, TimeSpan.FromDays(2));
        var link = Url.Page("/Account/Register", null, new { email = user.Email, token }, Request.Scheme)!;
        if (environment.IsDevelopment()) TempData["InvitationLink"] = link;
        var delivery = await emailDelivery.SendAsync(new EmailMessage(user.Email!, SOP.Localization.UiText.Get("SOP ERP account activation"),
            SOP.Localization.UiText.Get("Activate your account using the following link (valid for 2 days): {0}", link)));
        var local = delivery.Channel == "local-demo";
        TempData["Success"] = delivery.Succeeded
            ? local ? "Undangan baru tersimpan di Demo email inbox administrator. Tautan sebelumnya sudah tidak berlaku; tidak ada email eksternal dikirim."
                    : "Undangan baru berhasil dikirim; tautan sebelumnya sudah tidak berlaku."
            : "Pengiriman undangan gagal. Periksa readiness email lalu kirim ulang. Tautan sebelumnya sudah tidak berlaku.";
        await audit.WriteAsync(User, delivery.Succeeded ? local ? "INVITATION_EMAIL_CAPTURED" : "INVITATION_EMAIL_SENT" : "INVITATION_EMAIL_FAILED",
            PermissionResources.User, user.Id.ToString(), delivery.Succeeded ? local ? "Invitation captured in administrator local demo inbox." : "Email aktivasi user dikirim." : $"Email aktivasi gagal; code={delivery.ErrorCode}.");
        await audit.WriteAsync(User, "RESEND_INVITE", PermissionResources.User, user.Id.ToString(), $"membuat ulang undangan untuk {user.FullName}.");
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleStatusAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Edit)) return Forbid();
        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null || user.IsDeleted) return NotFound();
        if (user.IsBuiltinAdmin) return Forbid();
        user.Status = user.Status == UserStatuses.Active ? UserStatuses.Disabled : UserStatuses.Active;
        user.UpdatedAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);
        await userManager.UpdateSecurityStampAsync(user);
        await audit.WriteAsync(User, "STATUS", PermissionResources.User, user.Id.ToString(), $"mengubah status {user.FullName} menjadi {user.Status}.");
        TempData["Success"] = $"Status user diubah menjadi {user.Status}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.User, PermissionActions.Delete)) return Forbid();
        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null || user.IsDeleted) return NotFound();
        if (user.IsBuiltinAdmin) return Forbid();
        user.IsDeleted = true;
        user.Status = UserStatuses.Disabled;
        user.UpdatedAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);
        await userManager.UpdateSecurityStampAsync(user);
        await audit.WriteAsync(User, "DELETE", PermissionResources.User, user.Id.ToString(), $"menghapus user {user.FullName} secara soft delete.");
        TempData["Success"] = "User berhasil dihapus secara aman; histori audit tetap dipertahankan.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostBulkDeleteAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.User,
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
            TempData["Error"] = "Pilih minimal satu user untuk dihapus.";
            return RedirectToPage();
        }
        if (selectedIds.Count > 200)
        {
            TempData["Error"] = "Maksimal 200 user dapat dihapus sekaligus.";
            return RedirectToPage();
        }

        var users = await db.Users
            .Where(x => selectedIds.Contains(x.Id) && !x.IsDeleted && !x.IsBuiltinAdmin)
            .ToListAsync();
        foreach (var user in users)
        {
            user.IsDeleted = true;
            user.Status = UserStatuses.Disabled;
            user.UpdatedAt = DateTime.UtcNow;
            await userManager.UpdateSecurityStampAsync(user);
            await audit.WriteAsync(
                User,
                "DELETE",
                PermissionResources.User,
                user.Id.ToString(),
                $"menghapus user {user.FullName} melalui multiple soft delete.");
        }

        TempData["Success"] = $"{users.Count} user berhasil dihapus secara soft delete.";
        var skipped = selectedIds.Count - users.Count;
        if (skipped > 0)
            TempData["Error"] = $"{skipped} user dilewati karena dilindungi atau sudah dihapus.";
        return RedirectToPage();
    }

    public sealed record UserListItem(Guid Id, string FullName, string Username, string? Email, string Status, bool IsBuiltinAdmin, DateTime? LastLoginAt, IReadOnlyList<string> Roles)
    {
        public string Initials => string.Concat(FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => char.ToUpperInvariant(x[0])));
    }
}
