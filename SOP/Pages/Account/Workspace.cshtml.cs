using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Services;

namespace SOP.Pages.Account;

[Authorize]
public sealed class WorkspaceModel(WorkspaceSelectionService workspace) : PageModel
{
    public async Task<IActionResult> OnPostAsync(Guid? companyId, Guid? branchId, long expectedVersion, string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        if (!ModelState.IsValid) { TempData["Error"] = "Invalid company or branch selection.";return RedirectToPage("/Account/Preferences"); }
        var result = await workspace.ChangeAsync(companyId, branchId, expectedVersion, User, HttpContext.RequestAborted);
        if (!result.Succeeded) { TempData["Error"] = result.Error;return RedirectToPage("/Account/Preferences"); }
        TempData["Success"] = "Company dan cabang aktif berhasil diperbarui.";
        // Always return to a fresh list/dashboard after switching, never to a stale edit form.
        return LocalRedirect(Url.IsLocalUrl(returnUrl) && returnUrl!.Split('?')[0].Equals("/Account/Preferences", StringComparison.OrdinalIgnoreCase) ? returnUrl : "/");
    }
    public IActionResult OnGet() => RedirectToPage("/Account/Preferences");
}
