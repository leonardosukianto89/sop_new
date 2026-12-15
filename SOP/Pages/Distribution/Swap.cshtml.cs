using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Inventory;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOP.Pages.Distribution;

public sealed class SwapModel(ApplicationDbContext db, IPermissionChecker permissions, IStockUnitSwapService service, StockUnitSwapGuidanceService guidance) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public long Version { get; set; }
    [BindProperty] public Guid InvoiceLineId { get; set; }
    [BindProperty] public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public string Reason { get; set; } = "";
    [BindProperty] public string? ReplacementToken { get; set; }
    [BindProperty] public string? Serial { get; set; }
    [BindProperty] public string? Imei1 { get; set; }
    [BindProperty] public string? Imei2 { get; set; }
    [BindProperty] public string? Engine { get; set; }
    [BindProperty] public string? ConditionCode { get; set; }
    [BindProperty] public Guid? ReturnedConditionId { get; set; }
    public StockLotSerial Unit { get; private set; } = null!;
    public string Direction => Unit.Status == "Sold" ? "Sales" : "Purchase";
    public IReadOnlyList<SelectListItem> InvoiceLines { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ReplacementUnits { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Conditions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ConditionCodes { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync()) return NotFound();
        Date = await BusinessDateClock.CompanyTodayAsync(db, HttpContext.RequestAborted);return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync()) return NotFound();
        if (!ModelState.IsValid) return Page();
        Guid? replacementId = null; long replacementVersion = 0;
        if (Direction == "Sales")
        {
            var parts = ReplacementToken?.Split(':') ?? [];
            if (parts.Length != 2 || !Guid.TryParse(parts[0], out var parsedId) || !long.TryParse(parts[1], out replacementVersion)) { ModelState.AddModelError("", "Select a replacement unit."); return Page(); }
            replacementId = parsedId;
        }
        var result = await service.SwapAsync(new(Direction, Id, Version, InvoiceLineId, Date, Reason, replacementId, replacementVersion, Direction == "Purchase" ? new(Serial, Imei1, Imei2, Engine, ConditionCode, Reason) : null, ReturnedConditionId), User);
        if (result.Succeeded) return RedirectToPage("Units", new { id = result.UnitId });
        ModelState.AddModelError("", result.Error ?? "Operation failed."); return Page();
    }
    private async Task<bool> LoadAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Inventory, PermissionActions.View) || !await permissions.HasPermissionAsync(User, PermissionResources.Inventory, PermissionActions.Post)) return false;
        Unit = (await db.StockLotSerials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id && x.TrackingType == "Serial" && (x.Status == "Available" || x.Status == "Blocked" || x.Status == "Sold")))!;
        if (Unit is null) return false;
        if (!await guidance.AllowsAsync(User, Unit, Direction, HttpContext.RequestAborted)) return false;
        var resource = Direction == "Sales" ? PermissionResources.SalesInvoice : PermissionResources.Purchasing;
        if (!await permissions.HasPermissionAsync(User, resource, PermissionActions.View) || !await permissions.HasPermissionAsync(User, resource, PermissionActions.Post)) return false;
        if (!Request.HasFormContentType) Version = Unit.Version;
        var branch = await db.Warehouses.Where(x => x.Id == Unit.WarehouseId).Select(x => x.BranchId).SingleAsync();
        if (Direction == "Sales")
        {
            InvoiceLines = await (from sale in db.StockUnitSales.AsNoTracking() join line in db.SalesInvoiceLines on sale.SalesInvoiceLineId equals line.Id join head in db.SalesInvoices on line.SalesInvoiceId equals head.Id where sale.StockLotSerialId == Id && !sale.IsReturned && head.BranchId == branch && (head.Status == "Approved" || head.Status == "Posted") select new SelectListItem(head.Number + " · " + line.LineNumber, line.Id.ToString())).ToListAsync();
            ReplacementUnits = await db.StockLotSerials.AsNoTracking().Where(x => x.ProductId == Unit.ProductId && x.WarehouseId == Unit.WarehouseId && x.Status == "Available" && x.Quantity == 1 && x.Id != Id &&
                (!x.ConditionId.HasValue || db.DistributionReferences.Any(c => c.Id == x.ConditionId && c.IsActive && c.CanSell)) &&
                !db.InventoryReservations.Where(InventoryReservationRules.Open).Any(r => r.StockLotSerialId == x.Id))
                .OrderBy(x => x.Number).Select(x => new SelectListItem(x.Number + " · " + x.Condition, x.Id + ":" + x.Version)).ToListAsync();
        }
        else InvoiceLines = await (from e in db.StockUnitEvents.AsNoTracking() join line in db.SupplierInvoiceLines on e.SourceLineId equals line.Id join head in db.SupplierInvoices on line.SupplierInvoiceId equals head.Id where e.StockLotSerialId == Id && e.SourceType == "SupplierInvoice" && e.EventType == "Invoice" && head.BranchId == branch && (head.Status == "Approved" || head.Status == "Posted") select new SelectListItem(head.Number + " · " + line.LineNumber, line.Id.ToString())).Distinct().ToListAsync();
        var conditions = await db.DistributionReferences.Where(x => x.Kind == "Condition" && x.IsActive).OrderBy(x => x.Code).ToListAsync();
        Conditions = conditions.Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToArray();
        ConditionCodes = conditions.Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Code)).ToArray();
        return true;
    }
}
