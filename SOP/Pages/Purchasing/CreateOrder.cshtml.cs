using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing;

public sealed class CreateOrderModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPurchasingService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PurchaseRequestId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public string PurchaseRequestNumber { get; private set; } = string.Empty;
    public SelectList Suppliers { get; private set; } = default!;
    public SelectList PaymentTerms { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (PurchaseRequestId == Guid.Empty) return RedirectToPage("/Purchasing/DirectOrder");
        if (!await LoadHeaderAsync()) return NotFound();
        await LoadOptionsAsync();
        Input.PurchaseRequestId = PurchaseRequestId;
        Input.OrderDate = DateOnly.FromDateTime(DateTime.UtcNow);
        Input.RequiredDate = Input.OrderDate.AddDays(7);
        Input.ExchangeRateSnapshot = 1m;
        Input.Lines = await LoadAvailableLinesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!ModelState.IsValid)
        {
            await LoadHeaderAsync();
            await LoadOptionsAsync();
            return Page();
        }
        var lines = Input.Lines
            .Where(x => x.IsSelected)
            .Select(x => new CreatePurchaseOrderLineFromRequestCommand(
                x.PurchaseRequestLineId,
                x.Quantity,
                x.UnitPrice,
                x.DiscountAmount,
                x.TaxAmount,
                x.Note))
            .ToArray();
        var result = await service.CreatePurchaseOrderFromRequestAsync(
            new CreatePurchaseOrderFromRequestCommand(
                Input.PurchaseRequestId,
                Input.SupplierId,
                Input.PaymentTermId,
                Input.OrderDate,
                Input.RequiredDate,
                Input.ExchangeRateSnapshot,
                Input.FreightAmount,
                Input.Note,
                Input.IdempotencyKey,
                lines),
            User);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? []));
            await LoadHeaderAsync();
            await LoadOptionsAsync();
            return Page();
        }
        return RedirectToPage(
            "/Purchasing/Overview",
            new { id = result.Id, type = "order" });
    }

    private async Task<bool> LoadHeaderAsync()
    {
        var header = await db.PurchaseRequests.AsNoTracking()
            .Where(x =>
                x.Id == PurchaseRequestId &&
                (x.Status == PurchaseRequestStatuses.Approved ||
                 x.Status == PurchaseRequestStatuses.PartiallySourced))
            .Select(x => new { x.Number })
            .SingleOrDefaultAsync();
        if (header is null) return false;
        PurchaseRequestNumber = header.Number;
        return true;
    }

    private async Task<IList<LineInput>> LoadAvailableLinesAsync() =>
        await (from line in db.PurchaseRequestLines.AsNoTracking()
               join product in db.Products.AsNoTracking()
                   on line.ProductId equals product.Id
               where line.PurchaseRequestId == PurchaseRequestId &&
                     line.SourcedQuantity < line.RequestedQuantity
               orderby line.LineNumber
               select new LineInput
               {
                   IsSelected = true,
                   PurchaseRequestLineId = line.Id,
                   Label = product.Code + " - " + product.Name,
                   RemainingQuantity = line.RequestedQuantity - line.SourcedQuantity,
                   Quantity = line.RequestedQuantity - line.SourcedQuantity,
                   UnitPrice = line.EstimatedUnitPrice,
                   TaxAmount = decimal.Round((line.RequestedQuantity - line.SourcedQuantity) * line.EstimatedUnitPrice * 0.11m, 2)
               })
            .ToListAsync();

    private async Task LoadOptionsAsync()
    {
        Suppliers = new SelectList(
            await db.BusinessPartners.AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    (x.PartnerType == "Supplier" || x.PartnerType == "Both"))
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
        PaymentTerms = new SelectList(
            await db.PaymentTerms.AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    !x.IsDeleted &&
                    (x.AppliesTo == "Purchase" || x.AppliesTo == "Both"))
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.Create);

    public sealed class InputModel
    {
        public Guid PurchaseRequestId { get; set; }
        public Guid SupplierId { get; set; }
        public Guid? PaymentTermId { get; set; }
        public DateOnly OrderDate { get; set; }
        public DateOnly RequiredDate { get; set; }
        public decimal ExchangeRateSnapshot { get; set; } = 1m;
        public decimal FreightAmount { get; set; }
        public string? Note { get; set; }
        public string? IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public IList<LineInput> Lines { get; set; } = [];
    }

    public sealed class LineInput
    {
        public bool IsSelected { get; set; }
        public Guid PurchaseRequestLineId { get; set; }
        public string Label { get; set; } = string.Empty;
        public decimal RemainingQuantity { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public string? Note { get; set; }
    }
}
