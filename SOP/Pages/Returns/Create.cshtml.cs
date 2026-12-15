using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Returns;

[Authorize]
public sealed class CreateModel(ApplicationDbContext db, ITradeReturnService service, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "Sales";
    [BindProperty(SupportsGet = true)] public Guid SourceInvoiceId { get; set; }
    [BindProperty] public Guid WarehouseId { get; set; }
    [BindProperty] public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public string Reason { get; set; } = "";
    [BindProperty] public string? Note { get; set; }
    [BindProperty] public string? ReferenceNumber { get; set; }
    [BindProperty] public string? DeliveryNoteNumber { get; set; }
    [BindProperty] public List<LineInput> Lines { get; set; } = [];
    public IReadOnlyList<SelectListItem> Invoices { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Warehouses { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Conditions { get; private set; } = [];
    public Dictionary<Guid, string> Labels { get; } = [];
    public Dictionary<Guid, decimal> Maximums { get; } = [];
    public Dictionary<Guid, List<SelectListItem>> Units { get; } = [];
    public async Task<IActionResult> OnGetAsync() => await LoadAsync(true) ? Page() : Forbid();
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync(false)) return Forbid();
        if (!ModelState.IsValid) return Page();
        var result = await service.CreateAsync(new(Direction, SourceInvoiceId, WarehouseId, Date, Reason, Note, ReferenceNumber, DeliveryNoteNumber, Lines.Where(x => x.Quantity > 0).Select(x => new ReturnLineInput(x.Id, x.Quantity, x.ConditionId, x.SerialIds, x.Note)).ToArray()), User);
        if (result.Succeeded) return RedirectToPage("Overview", new { id = result.Id });
        ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? [])); return Page();
    }
    private async Task<bool> LoadAsync(bool initialize)
    {
        if (Direction is not "Sales" and not "Purchase" || !await permissions.HasPermissionAsync(User, TradeReturnService.Resource(Direction), PermissionActions.Create)) return false;
        Invoices = Direction == "Sales"
            ? await db.SalesInvoices.AsNoTracking().Where(x => x.Status == "Approved" || x.Status == "Posted").OrderByDescending(x => x.InvoiceDate).Take(500).Select(x => new SelectListItem(x.Number, x.Id.ToString())).ToListAsync()
            : await db.SupplierInvoices.AsNoTracking().Where(x => x.Status == "Approved" || x.Status == "Posted").OrderByDescending(x => x.InvoiceDate).Take(500).Select(x => new SelectListItem(x.Number + " · " + x.SupplierInvoiceNumber, x.Id.ToString())).ToListAsync();
        if (SourceInvoiceId == Guid.Empty) return true;
        var sourceBranch = Direction == "Sales"
            ? await db.SalesInvoices.AsNoTracking().Where(x => x.Id == SourceInvoiceId && (x.Status == "Approved" || x.Status == "Posted")).Select(x => (Guid?)x.BranchId).SingleOrDefaultAsync()
            : await db.SupplierInvoices.AsNoTracking().Where(x => x.Id == SourceInvoiceId && (x.Status == "Approved" || x.Status == "Posted")).Select(x => (Guid?)x.BranchId).SingleOrDefaultAsync();
        if (!sourceBranch.HasValue) return false;
        Warehouses = await db.Warehouses.AsNoTracking().Where(x => x.BranchId == sourceBranch && x.IsActive).OrderBy(x => x.Code).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        Conditions = await db.DistributionReferences.AsNoTracking().Where(x => x.Kind == "Condition" && x.IsActive).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        var sourceLines = Direction == "Sales"
            ? await (from line in db.SalesInvoiceLines.AsNoTracking() join product in db.Products.AsNoTracking() on line.ProductId equals product.Id where line.SalesInvoiceId == SourceInvoiceId select new SourceLine(line.Id, product.Code + " · " + product.Name, line.Quantity, (Guid?)null)).ToListAsync()
            : await (from line in db.SupplierInvoiceLines.AsNoTracking() join product in db.Products.AsNoTracking() on line.ProductId equals product.Id where line.SupplierInvoiceId == SourceInvoiceId select new SourceLine(line.Id, product.Code + " · " + product.Name, line.Quantity, (Guid?)line.PurchaseOrderLineId)).ToListAsync();
        foreach (var line in sourceLines)
        {
            Labels[line.Id] = line.Label;
            var returned = await (from other in db.TradeReturnLines join head in db.TradeReturns on other.TradeReturnId equals head.Id where other.SourceInvoiceLineId == line.Id && head.Status == "Posted" select other.Quantity).SumAsync();
            Maximums[line.Id] = line.Quantity - returned;
            Units[line.Id] = Direction == "Sales"
                ? await (from sale in db.StockUnitSales.AsNoTracking() join unit in db.StockLotSerials.AsNoTracking() on sale.StockLotSerialId equals unit.Id where sale.SalesInvoiceLineId == line.Id && !sale.IsReturned && unit.Status == "Sold" select new SelectListItem(unit.Number + " · " + unit.Condition, unit.Id.ToString())).ToListAsync()
                : await (from unit in db.StockLotSerials.AsNoTracking() join receipt in db.PurchaseReceiptLines.AsNoTracking() on unit.PurchaseReceiptLineId equals receipt.Id where receipt.PurchaseOrderLineId == line.PurchaseOrderLineId && (unit.Status == "Available" || unit.Status == "Blocked") && unit.Quantity == 1 && db.StockUnitEvents.Any(e => e.StockLotSerialId == unit.Id && e.SourceType == "SupplierInvoice" && e.EventType == "Invoice" && e.SourceLineId == line.Id) select new SelectListItem(unit.Number + " · " + unit.Condition, unit.Id.ToString())).ToListAsync();
        }
        if (initialize) Lines = sourceLines.Select(x => new LineInput { Id = x.Id }).ToList();
        return true;
    }
    private sealed record SourceLine(Guid Id, string Label, decimal Quantity, Guid? PurchaseOrderLineId);
    public sealed class LineInput
    {
        public Guid Id { get; set; }
        public decimal Quantity { get; set; }
        public Guid? ConditionId { get; set; }
        public List<Guid> SerialIds { get; set; } = [];
        public string? Note { get; set; }
    }
}
