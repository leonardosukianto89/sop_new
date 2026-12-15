using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;

namespace SOP.Pages.Distribution;

public sealed class SwapGuideModel(StockUnitSwapGuidanceService guidance) : PageModel
{
    public IReadOnlyList<StockUnitSwapExample> Examples { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!await guidance.CanReadAsync(User, token)) return Forbid();
        Examples = await guidance.ExamplesAsync(User, token);return Page();
    }
}
