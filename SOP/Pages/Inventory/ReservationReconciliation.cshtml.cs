using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Inventory;

namespace SOP.Pages.Inventory;

public sealed class ReservationReconciliationModel(IInventoryReservationService reservations) : PageModel
{
    [BindProperty] public Guid RequestId { get; set; } = Guid.NewGuid();
    [BindProperty] public string Reason { get; set; } = "";
    public ReservationReconciliation Reconciliation { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync()
    {
        try { Reconciliation = await reservations.GetReconciliationAsync(User); return Page(); }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        // Authorization is checked before preview and before mutation in the domain service.
        try { Reconciliation = await reservations.GetReconciliationAsync(User); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        var result = await reservations.ReconcileAsync(Reason, RequestId, User);
        if (result.Succeeded)
        {
            TempData["Success"] = "Rekonsiliasi reservasi selesai. Periksa saldo dan audit.";
            return RedirectToPage();
        }
        foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
        return Page();
    }
}
