using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Security;

namespace SOP.Pages.CustomerReturns;

public sealed class IndexModel(IPermissionChecker permissionChecker) : PageModel
{
    public async Task<IActionResult> OnGetAsync()
    {
        var canViewSalesInvoice = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.View);
        var canViewSalesOrder = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.View);

        return canViewSalesInvoice || canViewSalesOrder
            ? RedirectToPage("/Returns/Index", new { direction = "Sales" })
            : Forbid();
    }
}
