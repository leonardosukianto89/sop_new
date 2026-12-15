using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Security;

namespace SOP.Pages.SupplierReturns;

public sealed class IndexModel(IPermissionChecker permissionChecker) : PageModel
{
    public async Task<IActionResult> OnGetAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.View)
            ? RedirectToPage("/Returns/Index", new { direction = "Purchase" })
            : Forbid();
}
