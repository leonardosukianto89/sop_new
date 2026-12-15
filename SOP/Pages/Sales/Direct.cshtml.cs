using SOP.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Sales;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.Sales;

[Authorize]
public sealed class DirectModel(ApplicationDbContext db, IPermissionChecker permissions,
    ISalesOrderService orders, ISalesInvoiceService invoices) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } = "order";
    [BindProperty] public InputModel Input { get; set; } = new();
    public bool IsInvoice => Kind == "invoice";
    public string Resource => IsInvoice ? PermissionResources.SalesInvoice : PermissionResources.SalesOrder;
    public string Title => IsInvoice ? "Create Sales Invoice" : "Create Sales Order";
    public SelectList Customers { get; private set; } = default!;
    public SelectList Branches { get; private set; } = default!;
    public SelectList Warehouses { get; private set; } = default!;
    public SelectList Currencies { get; private set; } = default!;
    public SelectList PriceLists { get; private set; } = default!;
    public SelectList PaymentTerms { get; private set; } = default!;
    public Dictionary<Guid, string> Products { get; private set; } = [];
    public Dictionary<Guid, SelectList> Units { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!ValidKind()) return NotFound();
        if (!await CanCreateAsync()) return Forbid();
        var defaults = await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted);
        Input.Date = DateOnly.FromDateTime(defaults is null ? DateTime.UtcNow :
            BusinessDateClock.ToCompanyLocal(DateTime.UtcNow, defaults.Timezone));
        Input.DueDate = Input.Date.AddDays(30);
        Input.BranchId = defaults?.BranchId ?? Guid.Empty;
        Input.CurrencyId = defaults?.CurrencyId ?? Guid.Empty;
        Input.WarehouseId = defaults?.WarehouseId;
        await LoadOptionsAsync(); return Page();
    }

    public async Task<IActionResult> OnPostReviewAsync()
    {
        if (!ValidKind()) return NotFound();
        if (!await CanCreateAsync()) return Forbid();
        ModelState.Clear(); await LoadOptionsAsync(); return Page();
    }

    public async Task<IActionResult> OnPostAddLineAsync()
    {
        if (!ValidKind()) return NotFound();
        if (!await CanCreateAsync()) return Forbid();
        if (Input.Lines.Count < 100) Input.Lines.Add(new());
        ModelState.Clear(); await LoadOptionsAsync(); return Page();
    }

    public async Task<IActionResult> OnPostRemoveLineAsync(int index)
    {
        if (!ValidKind()) return NotFound();
        if (!await CanCreateAsync()) return Forbid();
        if (index >= 0 && index < Input.Lines.Count) Input.Lines.RemoveAt(index);
        if (Input.Lines.Count == 0) Input.Lines.Add(new());
        ModelState.Clear(); await LoadOptionsAsync(); return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ValidKind()) return NotFound();
        if (!await CanCreateAsync()) return Forbid();
        if (ModelState.IsValid)
        {
            var lines = new List<DirectSalesLineCommand>();
            using (db.BeginTransactionEntry())
            {
                foreach (var input in Input.Lines)
                {
                    var serials = input.SerialNumbers?.Split(['\r', '\n', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
                    if (serials.Length > 1000 || input.SerialNumbers?.Length > 100000)
                    { ModelState.AddModelError("", "Too many serial units."); break; }
                    var ids = await db.StockLotSerials.AsNoTracking().Where(x => x.ProductId == input.ProductId && x.WarehouseId == Input.WarehouseId &&
                        x.TrackingType == "Serial" && (serials.Contains(x.Number) || db.StockSerialIdentifiers.Any(i => i.StockLotSerialId == x.Id && serials.Contains(i.Value))))
                        .Select(x => x.Id).Take(1001).ToListAsync();
                    if (ids.Count != serials.Length) { ModelState.AddModelError("", "Select distinct available serial numbers for the product and warehouse."); break; }
                    Guid? lotId = null;
                    if (!string.IsNullOrWhiteSpace(input.LotNumber))
                    {
                        lotId = await db.StockLotSerials.AsNoTracking().Where(x => x.ProductId == input.ProductId && x.WarehouseId == Input.WarehouseId &&
                            x.TrackingType == "Lot" && x.Number == input.LotNumber.Trim()).Select(x => (Guid?)x.Id).SingleOrDefaultAsync();
                        if (!lotId.HasValue) { ModelState.AddModelError("", "Select an available lot for the product and warehouse."); break; }
                    }
                    lines.Add(new(input.ProductId, input.UnitOfMeasureId, input.Quantity, input.DiscountPercent, input.TaxPercent, ids, lotId));
                }
            }
            if (ModelState.IsValid)
            {
                if (IsInvoice)
                {
                    var result = await invoices.CreateDirectAsync(new(Input.BranchId, Input.CustomerId, Input.CurrencyId,
                        Input.SalesPriceListId, Input.PaymentTermId, Input.WarehouseId, Input.Date, Input.DueDate,
                        Input.ExchangeRate, Input.FreightAmount, Input.Note, Input.IdempotencyKey, lines), User, HttpContext.RequestAborted);
                    if (result.Succeeded) return await this.ToTransactionAsync<SalesInvoice>(db, result.Id, "/SalesInvoices/Overview", "/SalesInvoices/Index");
                    ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
                }
                else
                {
                    var result = await orders.CreateDirectAsync(new(Input.CustomerId, Input.CurrencyId, Input.SalesPriceListId,
                        Input.PaymentTermId, Input.WarehouseId, Input.Date, Input.ExchangeRate, Input.Note, Input.IdempotencyKey, lines,
                        BranchId: Input.BranchId == Guid.Empty ? null : Input.BranchId), User, HttpContext.RequestAborted);
                    if (result.Succeeded) return await this.ToTransactionAsync<SalesOrder>(db, result.Id, "/SalesOrders/Overview", "/SalesOrders/Index");
                    ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
                }
            }
        }
        await LoadOptionsAsync(); return Page();
    }

    private bool ValidKind() => Kind is "order" or "invoice";
    private Task<bool> CanCreateAsync() => permissions.HasPermissionAsync(User, Resource, PermissionActions.Create);
    private async Task LoadOptionsAsync()
    {
        using var entry = db.BeginTransactionEntry();
        Customers = new(await db.BusinessPartners.AsNoTracking().Where(x => x.Id == Input.CustomerId && x.IsActive &&
            (x.PartnerType == "Customer" || x.PartnerType == "Both")).Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).ToListAsync(), "Id", "Label");
        Branches = new(await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        Warehouses = new(await db.Warehouses.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        Currencies = new(await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.IsSalesEnabled).OrderBy(x => x.CurrencyCode)
            .Select(x => new { x.Id, Label = x.CurrencyCode + " · " + x.Name }).Take(100).ToListAsync(), "Id", "Label");
        PriceLists = new(await db.SalesPriceLists.AsNoTracking().Where(x => x.Id == Input.SalesPriceListId && x.IsActive && !x.IsDeleted)
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).ToListAsync(), "Id", "Label");
        PaymentTerms = new(await db.PaymentTerms.AsNoTracking().Where(x => x.Id == Input.PaymentTermId && x.IsActive && !x.IsDeleted)
            .Select(x => new { x.Id, Label = x.Code + " · " + x.Name }).ToListAsync(), "Id", "Label");
        var ids = Input.Lines.Select(x => x.ProductId).Distinct().ToArray();
        Products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id) && x.IsActive && x.IsSellable)
            .ToDictionaryAsync(x => x.Id, x => x.Code + " · " + x.Name + " · " + x.DefaultUom);
        foreach (var id in ids.Where(x => x != Guid.Empty))
        {
            var query = from unit in db.ProductUoms.AsNoTracking() join uom in db.UnitsOfMeasure on unit.UnitOfMeasureId equals uom.Id
                where unit.ProductId == id && unit.IsActive && unit.IsCurrent && unit.IsSalesUom && unit.ConversionFactorToBase == 1 && uom.IsActive
                orderby uom.Code select new { Id = uom.Id, Label = uom.Code };
            if (Input.SalesPriceListId.HasValue)
            {
                var quantity = Input.Lines.Where(x => x.ProductId == id).Min(x => x.Quantity);
                var prices = await QuotationPriceCatalog.QueryAsync(db, new Quotation { CurrencyId = Input.CurrencyId,
                    SalesPriceListId = Input.SalesPriceListId, QuotationDate = Input.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) }, quantity);
                query = query.Where(x => prices.Any(p => p.ProductId == id && p.UnitOfMeasureId == x.Id)).OrderBy(x => x.Label);
            }
            Units[id] = new(await query.Take(100).ToListAsync(), "Id", "Label");
        }
    }

    public sealed class InputModel
    {
        public Guid CustomerId { get; set; }
        public Guid BranchId { get; set; }
        public Guid CurrencyId { get; set; }
        public Guid? WarehouseId { get; set; }
        public Guid? SalesPriceListId { get; set; }
        public Guid? PaymentTermId { get; set; }
        public DateOnly Date { get; set; }
        public DateOnly DueDate { get; set; }
        public decimal ExchangeRate { get; set; } = 1;
        public decimal FreightAmount { get; set; }
        [MaxLength(1000)] public string? Note { get; set; }
        [Required, MaxLength(100)] public string IdempotencyKey { get; set; } = "direct-sale:" + Guid.NewGuid().ToString("N");
        public List<LineInput> Lines { get; set; } = [new()];
    }
    public sealed class LineInput
    {
        public Guid ProductId { get; set; }
        public Guid? UnitOfMeasureId { get; set; }
        public decimal Quantity { get; set; } = 1;
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public string? SerialNumbers { get; set; }
        public string? LotNumber { get; set; }
    }
}
