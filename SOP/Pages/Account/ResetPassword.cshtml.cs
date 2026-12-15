using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.Account;

public sealed class ResetPasswordModel(
    UserManager<ApplicationUser> userManager,
    AccountTokenService tokenService,
    AuditService audit) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required]
        [EmailAddress]
        public string? Email { get; set; }

        [Required]
        public string? Token { get; set; }

        [Required(ErrorMessage = "Password baru wajib diisi.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Konfirmasi password wajib diisi.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Konfirmasi password tidak sama.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet(string? email, string? token)
    {
        Input.Email = email;
        Input.Token = token;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(Input.Email) || string.IsNullOrWhiteSpace(Input.Token))
        {
            return Page();
        }

        var user = await userManager.FindByEmailAsync(Input.Email);
        if (user is null || user.IsDeleted || user.IsBuiltinAdmin)
        {
            ModelState.AddModelError(string.Empty, "Tautan reset tidak valid atau sudah kedaluwarsa.");
            return Page();
        }

        var storedToken = await tokenService.ValidateAsync(user.Id, Input.Token, TokenPurposes.ResetPassword);
        if (storedToken is null)
        {
            ModelState.AddModelError(string.Empty, "Tautan reset tidak valid atau sudah kedaluwarsa.");
            return Page();
        }

        var identityToken = await userManager.GeneratePasswordResetTokenAsync(user);
        var result = await userManager.ResetPasswordAsync(user, identityToken, Input.Password);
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
        await tokenService.MarkUsedAsync(storedToken);
        await audit.WriteAsync(null, "RESET_PASSWORD", "AUTH", user.Id.ToString(), $"Password {user.FullName} diperbarui melalui forgot password.");

        TempData["Success"] = "Password berhasil diperbarui. Silakan masuk kembali.";
        return RedirectToPage("/Account/Login");
    }
}
