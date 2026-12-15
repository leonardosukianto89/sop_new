using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Communication;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.Account;

public sealed class ForgotPasswordModel(
    UserManager<ApplicationUser> userManager,
    AccountTokenService tokenService,
    IEmailDelivery emailDelivery,
    AuditService audit) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsSubmitted { get; private set; }
    public string? DevelopmentLink { get; private set; }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Email wajib diisi.")]
        [EmailAddress(ErrorMessage = "Format email tidak valid.")]
        public string Email { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        IsSubmitted = true;
        var user = await userManager.FindByEmailAsync(Input.Email.Trim());
        if (user is null || user.IsDeleted || user.Status != UserStatuses.Active || user.IsBuiltinAdmin)
        {
            return Page();
        }

        var token = await tokenService.CreateAsync(user.Id, TokenPurposes.ResetPassword, TimeSpan.FromHours(1));
        var link = Url.Page(
            "/Account/ResetPassword",
            pageHandler: null,
            values: new { email = user.Email, token },
            protocol: Request.Scheme)!;
        var delivery = await emailDelivery.SendAsync(new EmailMessage(
            user.Email!,
            SOP.Localization.UiText.Get("SOP ERP password reset"),
            SOP.Localization.UiText.Get("Use the following link to reset your password (valid for 1 hour): {0}", link),
            "<p>" + System.Net.WebUtility.HtmlEncode(SOP.Localization.UiText.Get(
                "Use the following link to reset your password (valid for 1 hour): {0}", ""))
            + $"<a href=\"{System.Net.WebUtility.HtmlEncode(link)}\">"
            + System.Net.WebUtility.HtmlEncode(SOP.Localization.UiText.Get("Reset password")) + "</a></p>"));
        await audit.WriteAsync(
            null,
            delivery.Succeeded ? delivery.Channel == "local-demo" ? "RESET_EMAIL_CAPTURED" : "RESET_EMAIL_SENT" : "RESET_EMAIL_FAILED",
            "AUTH",
            user.Id.ToString(),
            delivery.Succeeded
                ? delivery.Channel == "local-demo" ? "Reset password captured in administrator local demo inbox." : "Email reset password dikirim."
                : $"Email reset password gagal; code={delivery.ErrorCode}.");

        return Page();
    }
}
