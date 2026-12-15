using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Setup;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Identity;

namespace SOP.Pages.Account;

public sealed class LoginModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext db,
    IOptions<GoogleSsoOptions> googleOptions,
    AuditService audit,
    SetupWizardService setupWizard) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }
    public bool GoogleEnabled => googleOptions.Value.IsConfigured;

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Username atau email wajib diisi.")]
        public string Login { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password wajib diisi.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }

    public IActionResult OnGet(string? externalError)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Index");
        }

        if (!string.IsNullOrWhiteSpace(externalError))
        {
            ModelState.AddModelError(
                string.Empty, "Login Google gagal atau dibatalkan.");
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        ReturnUrl = Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : Url.Page("/Index");
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var lookup = Input.Login.Trim();
        var user = lookup.Contains('@')
            ? await userManager.FindByEmailAsync(lookup)
            : await userManager.FindByNameAsync(lookup);

        if (user is null || user.IsDeleted || user.Status is UserStatuses.Disabled or UserStatuses.Invited)
        {
            ModelState.AddModelError(string.Empty, "Username/email atau password tidak valid.");
            await audit.WriteAsync(null, "LOGIN_FAILED", "AUTH", null, "Percobaan login gagal.");
            return Page();
        }

        if (user.Status == UserStatuses.Locked)
        {
            ModelState.AddModelError(string.Empty, "Akun sedang dikunci. Hubungi administrator.");
            return Page();
        }

        var result = await signInManager.PasswordSignInAsync(user, Input.Password, Input.RememberMe, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty,
                result.IsLockedOut ? "Terlalu banyak percobaan. Coba kembali nanti." : "Username/email atau password tidak valid.");
            await audit.WriteAsync(null, "LOGIN_FAILED", "AUTH", user.Id.ToString(), "Percobaan login gagal.");
            return Page();
        }

        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync(User, "LOGIN", "AUTH", user.Id.ToString(), $"{user.FullName} berhasil login.");
        return await RedirectAfterSignInAsync(ReturnUrl!);
    }

    public IActionResult OnPostGoogle()
    {
        if (!GoogleEnabled)
        {
            ModelState.AddModelError(
                string.Empty, "Google SSO belum dikonfigurasi.");
            return Page();
        }

        var returnUrl = Url.IsLocalUrl(ReturnUrl)
            ? ReturnUrl
            : Url.Page("/Index");
        var callback = Url.Page(
            "/Account/Login",
            "GoogleCallback",
            new { returnUrl },
            Request.Scheme)!;
        var properties = signInManager.ConfigureExternalAuthenticationProperties(
            GoogleSsoOptions.Scheme, callback);
        return Challenge(properties, GoogleSsoOptions.Scheme);
    }

    public async Task<IActionResult> OnGetGoogleCallbackAsync(
        string? returnUrl)
    {
        returnUrl = Url.IsLocalUrl(returnUrl)
            ? returnUrl
            : Url.Page("/Index");
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null || !IsVerifiedGoogleEmail(info))
        {
            return RedirectToPage(new
            {
                externalError = "GOOGLE_IDENTITY_INVALID",
                returnUrl
            });
        }

        var identity = await db.UserIdentities.SingleOrDefaultAsync(x =>
            x.Provider == GoogleSsoOptions.Scheme &&
            x.ProviderSubject == info.ProviderKey);
        if (identity is null || !identity.IsVerified)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return RedirectToPage(new
            {
                externalError = "GOOGLE_IDENTITY_NOT_LINKED",
                returnUrl
            });
        }

        var user = await userManager.FindByIdAsync(identity.UserId.ToString());
        if (user is null ||
            user.IsDeleted ||
            user.Status != UserStatuses.Active)
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            return RedirectToPage(new
            {
                externalError = "GOOGLE_USER_INACTIVE",
                returnUrl
            });
        }

        identity.LastSignInAt = DateTime.UtcNow;
        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        await signInManager.SignInAsync(
            user, isPersistent: false, GoogleSsoOptions.Scheme);
        await audit.WriteAsync(
            null,
            "LOGIN_GOOGLE",
            "AUTH",
            user.Id.ToString(),
            "User berhasil login melalui Google SSO.");
        return await RedirectAfterSignInAsync(returnUrl!);
    }

    private async Task<IActionResult> RedirectAfterSignInAsync(
        string returnUrl)
    {
        if (await setupWizard.IsSetupRequiredAsync())
        {
            return RedirectToPage(
                "/Setup/Index",
                new { returnUrl });
        }

        return LocalRedirect(returnUrl);
    }

    private static bool IsVerifiedGoogleEmail(ExternalLoginInfo info)
    {
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        var verified = info.Principal.FindFirst("email_verified")?.Value;
        return !string.IsNullOrWhiteSpace(email) &&
               bool.TryParse(verified, out var isVerified) &&
               isVerified;
    }
}
