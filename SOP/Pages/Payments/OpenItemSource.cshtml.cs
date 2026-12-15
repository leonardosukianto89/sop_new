using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Security;

namespace SOP.Pages.Payments;

[Authorize]
public sealed class OpenItemSourceModel(IPermissionChecker permissionChecker) : PageModel
{
    public bool CanCreateForeignOpening { get; private set; }
    public bool CanCreateSalesInvoice { get; private set; }
    public bool CanCreateSupplierInvoice { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Payment,
                PermissionActions.Create))
        {
            return Forbid();
        }

        CanCreateSalesInvoice = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Create);
        CanCreateSupplierInvoice = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.Create);
        CanCreateForeignOpening =
            await permissionChecker.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.Create) &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.Edit);
        return Page();
    }
}
