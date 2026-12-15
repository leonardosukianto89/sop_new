using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Purchasing;

public sealed class CreateInvoiceModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPurchasingService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PurchaseOrderId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public string PurchaseOrderNumber { get; private set; } = string.Empty;
    public IReadOnlyList<SelectListItem> TaxOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadHeaderAsync()) return NotFound();
        Input.PurchaseOrderId = PurchaseOrderId;
        Input.InvoiceDate = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db);
        Input.DueDate = Input.InvoiceDate.AddDays(30);
        Input.SupplierInvoiceNumber = $"SUP-{DateTime.UtcNow:yyyyMMddHHmmss}";
        Input.Lines = await LoadAvailableLinesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        PurchaseOrderId = Input.PurchaseOrderId;
        if (!await LoadHeaderAsync()) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadHeaderAsync();
            return Page();
        }
        var lines = Input.Lines
            .Where(x => x.IsSelected)
            .Select(x => new CreateSupplierInvoiceLineCommand(
                x.PurchaseOrderLineId,
                null,
                x.Quantity,
                x.UnitPrice,
                x.TaxAmount,
                x.Note, x.SerialUnitIds))
            .ToArray();
        var result = await service.CreateSupplierInvoiceAsync(
            new CreateSupplierInvoiceCommand(
                Input.PurchaseOrderId,
                Input.SupplierInvoiceNumber,
                Input.InvoiceDate,
                Input.DueDate,
                Input.FreightAmount,
                Input.Note,
                Input.IdempotencyKey,
                lines, Input.UseTaxCodes ? Input.TaxCodeIds : null),
            User);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? []));
            await LoadHeaderAsync();
            return Page();
        }
        return RedirectToPage(
            "/Purchasing/Overview",
            new { id = result.Id, type = "invoice" });
    }

    private async Task<bool> LoadHeaderAsync()
    {
        if (await permissionChecker.HasPermissionAsync(User, PermissionResources.TaxCode, PermissionActions.View))
            TaxOptions = await db.TaxCodes.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive && !x.IsWithholding && (x.AppliesTo == "Purchase" || x.AppliesTo == "Both"))
                .OrderBy(x => x.CalculationSequence).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        var header = await db.PurchaseOrders.AsNoTracking()
            .Where(x =>
                x.Id == PurchaseOrderId &&
                (x.Status == "Received" ||
                 x.Status == "PartiallyReceived" ||
                 x.Status == "PartiallyInvoiced"))
            .Select(x => new { x.Number })
            .SingleOrDefaultAsync();
        if (header is null) return false;
        PurchaseOrderNumber = header.Number;
        return true;
    }

    private async Task<IList<LineInput>> LoadAvailableLinesAsync() =>
        await (from line in db.PurchaseOrderLines.AsNoTracking()
               join product in db.Products.AsNoTracking()
                   on line.ProductId equals product.Id
               where line.PurchaseOrderId == PurchaseOrderId &&
                     line.InvoicedQuantity < line.ReceivedQuantity
               orderby line.LineNumber
               select new LineInput
               {
                   IsSelected = true,
                   PurchaseOrderLineId = line.Id,
                   Label = product.Code + " - " + product.Name,
                   RemainingQuantity = line.ReceivedQuantity - line.InvoicedQuantity,
                   Quantity = line.ReceivedQuantity - line.InvoicedQuantity,
                   UnitPrice = line.UnitPrice,
                   TaxAmount = decimal.Round((line.ReceivedQuantity - line.InvoicedQuantity) * line.UnitPrice * 0.11m, 2)
               })
            .ToListAsync();

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.Create);

    public sealed class InputModel
    {
        public bool UseTaxCodes { get; set; }
        public List<Guid> TaxCodeIds { get; set; } = [];
        public Guid PurchaseOrderId { get; set; }
        public string SupplierInvoiceNumber { get; set; } = string.Empty;
        public DateOnly InvoiceDate { get; set; }
        public DateOnly DueDate { get; set; }
        public decimal FreightAmount { get; set; }
        public string? Note { get; set; }
        public string? IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public IList<LineInput> Lines { get; set; } = [];
    }

    public sealed class LineInput
    {
        public List<Guid> SerialUnitIds { get; set; } = [];
        public bool IsSelected { get; set; }
        public Guid PurchaseOrderLineId { get; set; }
        public string Label { get; set; } = string.Empty;
        public decimal RemainingQuantity { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TaxAmount { get; set; }
        public string? Note { get; set; }
    }
}
