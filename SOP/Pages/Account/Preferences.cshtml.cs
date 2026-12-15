using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Account;

[Authorize]
public sealed class PreferencesModel(WorkspaceSelectionService workspace, IPermissionChecker permissions) : PageModel
{
    public WorkspaceOptions Workspace { get; private set; } = new([], [], null, null, 0);
    public bool CanConfigureSystem { get; private set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        Workspace = await workspace.OptionsAsync(User, HttpContext.RequestAborted);
        CanConfigureSystem = await permissions.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.View);
        return Page();
    }
}
