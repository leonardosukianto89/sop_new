using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Security;

namespace SOP.Pages.Inventory;

public sealed class CountGuideModel(InventoryCountGuidanceService guidance, IPermissionChecker permissions) : PageModel
{
    public IReadOnlyList<InventoryCountSource> Sources { get; private set; } = [];
    public IReadOnlyList<InventoryCountExample> Examples { get; private set; } = [];
    public bool CanCreate { get; private set; }
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!await guidance.CanReadAsync(User, token)) return Forbid();
        Sources = await guidance.SourcesAsync(User, token: token);Examples = await guidance.ExamplesAsync(User, token);
        CanCreate = await permissions.HasPermissionAsync(User, "INVENTORY", "CREATE");return Page();
    }
}
