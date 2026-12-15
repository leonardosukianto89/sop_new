using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Pages.Account;

public sealed class LogoutModel(SignInManager<ApplicationUser> signInManager, AuditService audit) : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        await audit.WriteAsync(User, "LOGOUT", "AUTH", null, "User logout dari aplikasi.");
        await signInManager.SignOutAsync();
        return RedirectToPage("/Account/Login");
    }
}
