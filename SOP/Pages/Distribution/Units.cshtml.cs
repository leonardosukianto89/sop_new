using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Inventory;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;

namespace SOP.Pages.Distribution;

public sealed class UnitsModel(ApplicationDbContext db, IPermissionChecker permissions, IStockUnitOperationsService service, InventoryCountGuidanceService countGuidance) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty] public long Version { get; set; }
    [BindProperty] public string Operation { get; set; } = "Condition";
    [BindProperty] public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public string Reason { get; set; } = "";
    [BindProperty] public Guid? WarehouseId { get; set; }
    [BindProperty] public Guid? ConditionId { get; set; }
    [BindProperty] public Guid? ServicePartnerId { get; set; }
    [BindProperty] public string? Reference { get; set; }
    public IReadOnlyList<StockLotSerial> Units { get; private set; } = [];
    public IReadOnlyList<StockUnitEvent> Events { get; private set; } = [];
    public StockLotSerial? Unit { get; private set; }
    public IReadOnlyList<SelectListItem> Warehouses { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Conditions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Partners { get; private set; } = [];
    public bool CanPost { get; private set; }
    public bool CanCount { get; private set; }
    public async Task<IActionResult> OnGetAsync() => await LoadAsync() ? Page() : Forbid();
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync()) return Forbid();
        if (Unit is null) return NotFound();
        if (!ModelState.IsValid) return Page();
        var result = await service.ExecuteAsync(new(Unit.Id, Version, Operation, Date, Reason, WarehouseId, ConditionId, ServicePartnerId, Reference), User);
        if (result.Succeeded) return RedirectToPage(new { id = Unit.Id });
        ModelState.AddModelError("", result.Error ?? "Operation failed."); return Page();
    }
    private async Task<bool> LoadAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Inventory, PermissionActions.View)) return false;
        CanPost = await permissions.HasPermissionAsync(User, PermissionResources.Inventory, PermissionActions.Post);
        var query = db.StockLotSerials.AsNoTracking().Where(x => x.TrackingType == "Serial");
        if (!string.IsNullOrWhiteSpace(Search)) query = query.Where(x => x.Number.Contains(Search) || db.StockSerialIdentifiers.Any(i => i.StockLotSerialId == x.Id && i.Value.Contains(Search)));
        Units = await query.OrderBy(x => x.Number).Take(200).ToListAsync();
        if (Id.HasValue)
        {
            Unit = await db.StockLotSerials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id && x.TrackingType == "Serial");
            if (Unit is null) return false;
            CanCount = await countGuidance.UnitSourceAsync(User, Unit.Id, HttpContext.RequestAborted) is not null;
            if (!Request.HasFormContentType) Version = Unit.Version;
            Events = await db.StockUnitEvents.AsNoTracking().Where(x => x.StockLotSerialId == Id).OrderBy(x => x.EffectiveAt).ThenBy(x => x.CreatedAt).ToListAsync();
            var branchId = await db.Warehouses.Where(x => x.Id == Unit.WarehouseId).Select(x => x.BranchId).SingleOrDefaultAsync();
            Warehouses = await db.Warehouses.Where(x => x.IsActive && x.BranchId == branchId && x.Id != Unit.WarehouseId)
                .OrderBy(x => x.Code).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
            Conditions = await db.DistributionReferences.Where(x => x.Kind == "Condition" && x.IsActive).OrderBy(x => x.Code).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
            if (await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, PermissionActions.View))
                Partners = await db.BusinessPartners.Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        }
        return true;
    }
}
