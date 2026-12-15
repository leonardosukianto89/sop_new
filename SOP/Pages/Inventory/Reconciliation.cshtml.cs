using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Inventory;

namespace SOP.Pages.Inventory;

public sealed class ReconciliationModel(IInventoryReconciliationService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public Guid? ProductId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? WarehouseId { get; set; }
    public InventoryReconciliationPage Result { get; private set; } = new(1, 40, 0, DateTime.UtcNow, []);
    public async Task<IActionResult> OnGetAsync()
    {
        try { Result = await service.ReadAsync(User, PageNumber, ProductId, WarehouseId, HttpContext.RequestAborted);return Page(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
}
