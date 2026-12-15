using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Security;

namespace SOP.Pages.Inventory;

public sealed class TransferDemoModel(InventoryTransferDemoService demo, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? SourceBalanceId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? DestinationWarehouseId { get; set; }
    [BindProperty] public long SourceVersion { get; set; }
    [BindProperty] public long DestinationVersion { get; set; }
    public bool CanPrepare { get; private set; }
    public TransferDemoSource? Source { get; private set; }
    public IReadOnlyList<TransferDemoSource> Sources { get; private set; } = [];
    public IReadOnlyList<TransferDemoWarehouse> Destinations { get; private set; } = [];
    public IReadOnlyList<TransferDemoExample> Examples { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(User, "INVENTORY", "VIEW")) return Forbid();
        await LoadAsync(token);SourceVersion = Source?.Version ?? 0;
        DestinationVersion = Destinations.FirstOrDefault(x => x.Id == DestinationWarehouseId)?.Version ?? 0;return Page();
    }
    public async Task<IActionResult> OnPostPrepareAsync(CancellationToken token)
    {
        if (!ModelState.IsValid || !SourceBalanceId.HasValue || !DestinationWarehouseId.HasValue) return BadRequest();
        var result = await demo.PrepareAsync(new(SourceBalanceId.Value, SourceVersion, DestinationWarehouseId.Value, DestinationVersion), User, token);
        if (!result.Succeeded) { ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));await LoadAsync(token);return Page(); }
        TempData["Success"] = "Transfer examples are ready. Repeating preparation keeps the same documents and their actual progress.";
        return RedirectToPage(new { SourceBalanceId, DestinationWarehouseId });
    }
    private async Task LoadAsync(CancellationToken token)
    {
        CanPrepare = await demo.CanPrepareAsync(User, token);Examples = await demo.ExamplesAsync(User, token);
        if (!CanPrepare) return;
        Sources = await demo.SourcesAsync(User, token);SourceBalanceId ??= Sources.FirstOrDefault()?.BalanceId;
        Source = Sources.FirstOrDefault(x => x.BalanceId == SourceBalanceId);
        if (Source is not null) Destinations = await demo.DestinationsAsync(User, Source, token);
        DestinationWarehouseId ??= Destinations.FirstOrDefault()?.Id;
    }
}
