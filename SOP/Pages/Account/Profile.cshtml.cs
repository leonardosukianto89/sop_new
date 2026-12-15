using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Security;

namespace SOP.Pages.Account;

[Authorize]
public sealed class ProfileModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext db,
    IOptions<GoogleSsoOptions> googleOptions,
    AuditService audit) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string FullName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public bool GoogleEnabled => googleOptions.Value.IsConfigured;
    public bool GoogleLinked { get; private set; }
    public string? GoogleEmail { get; private set; }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Password saat ini wajib diisi.")]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password baru wajib diisi.")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Konfirmasi password wajib diisi.")]
        [DataType(DataType.Password)]
        [Compare(
            nameof(NewPassword),
            ErrorMessage = "Konfirmasi password tidak sama.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || user.IsDeleted)
        {
            return Challenge();
        }
        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || user.IsDeleted)
        {
            return Challenge();
        }
        await LoadAsync(user);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await userManager.ChangePasswordAsync(
            user, Input.CurrentPassword, Input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return Page();
        }

        user.PasswordChangedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);
        await audit.WriteAsync(
            User,
            "CHANGE_PASSWORD",
            "AUTH",
            user.Id.ToString(),
            "User mengubah password miliknya sendiri.");
        TempData["Success"] = "Password berhasil diubah.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostLinkGoogleAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || user.IsDeleted)
        {
            return Challenge();
        }
        if (!GoogleEnabled)
        {
            TempData["Error"] = "Google SSO belum dikonfigurasi.";
            return RedirectToPage();
        }

        var callback = Url.Page(
            "/Account/Profile",
            "LinkGoogleCallback",
            null,
            Request.Scheme)!;
        var properties = signInManager.ConfigureExternalAuthenticationProperties(
            GoogleSsoOptions.Scheme,
            callback,
            user.Id.ToString());
        return Challenge(properties, GoogleSsoOptions.Scheme);
    }

    public async Task<IActionResult> OnGetLinkGoogleCallbackAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || user.IsDeleted)
        {
            return Challenge();
        }

        var info = await signInManager.GetExternalLoginInfoAsync(
            user.Id.ToString());
        var googleEmail = info?.Principal.FindFirstValue(ClaimTypes.Email);
        var verifiedValue = info?.Principal.FindFirst("email_verified")?.Value;
        if (info is null ||
            string.IsNullOrWhiteSpace(googleEmail) ||
            !bool.TryParse(verifiedValue, out var verified) ||
            !verified ||
            EmailCanonicalizer.Canonicalize(googleEmail) != user.EmailCanonical)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            TempData["Error"] =
                "Google identity harus verified dan memakai email canonical yang sama.";
            return RedirectToPage();
        }

        var existing = await db.UserIdentities.SingleOrDefaultAsync(x =>
            x.Provider == GoogleSsoOptions.Scheme &&
            x.ProviderSubject == info.ProviderKey);
        if (existing is not null && existing.UserId != user.Id)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            TempData["Error"] =
                "Google identity tersebut sudah terhubung ke user lain.";
            return RedirectToPage();
        }

        if (existing is null)
        {
            db.UserIdentities.Add(new UserIdentity
            {
                UserId = user.Id,
                Provider = GoogleSsoOptions.Scheme,
                ProviderSubject = info.ProviderKey,
                ProviderEmail = googleEmail,
                IsVerified = true
            });
            await db.SaveChangesAsync();
            await audit.WriteAsync(
                User,
                "LINK_GOOGLE_IDENTITY",
                "AUTH",
                user.Id.ToString(),
                "User menautkan Google identity terverifikasi.");
        }

        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        TempData["Success"] = "Google identity berhasil ditautkan.";
        return RedirectToPage();
    }

    private async Task LoadAsync(ApplicationUser user)
    {
        FullName = user.FullName;
        Email = user.Email ?? string.Empty;
        var identity = await db.UserIdentities.AsNoTracking()
            .Where(x =>
                x.UserId == user.Id &&
                x.Provider == GoogleSsoOptions.Scheme &&
                x.IsVerified)
            .Select(x => new { x.ProviderEmail })
            .FirstOrDefaultAsync();
        GoogleLinked = identity is not null;
        GoogleEmail = identity?.ProviderEmail;
    }
}
