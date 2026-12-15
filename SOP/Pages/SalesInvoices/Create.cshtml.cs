using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesInvoices;

public sealed class CreateModel(
    ApplicationDbContext db,
    ISalesInvoiceService salesInvoiceService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public Guid? SalesOrderId { get; set; }

    public IReadOnlyList<SelectListItem> SalesOrderOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> BranchOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> TaxOptions { get; private set; } = [];
    public SalesOrderSummary? SelectedSalesOrder { get; private set; }
    public IReadOnlyList<LineView> Lines { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!SalesOrderId.HasValue && Request.Query["source"] != "order")
            return RedirectToPage("/Sales/Direct", new { kind = "invoice" });
        await LoadOptionsAsync();
        Input.SalesOrderId = SalesOrderId ?? FirstOptionId(SalesOrderOptions);
        Input.BranchId = await db.SalesOrders.AsNoTracking().Where(x => x.Id == Input.SalesOrderId)
            .Select(x => x.BranchId).SingleOrDefaultAsync() ??
            (await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted))?.BranchId ?? Guid.Empty;
        Input.InvoiceDate = await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db);
        Input.DueDate = Input.InvoiceDate.AddDays(30);
        await LoadSelectedSalesOrderAsync(defaultQuantities: true);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        await LoadSelectedSalesOrderAsync(defaultQuantities: false);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var lines = Input.Lines
            .Where(x => x.Quantity > 0m)
            .Select(x => new CreateSalesInvoiceLineCommand(
                x.SalesOrderLineId,
                x.Quantity,
                x.Note, x.SerialUnitIds))
            .ToList();
        var result = await salesInvoiceService.CreateAsync(
            new CreateSalesInvoiceCommand(
                Input.BranchId,
                Input.InvoiceDate,
                Input.DueDate,
                Input.FreightAmount,
                Input.Note,
                Input.IdempotencyKey,
                lines, Input.UseTaxCodes ? Input.TaxCodeIds : null),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            await LoadSelectedSalesOrderAsync(defaultQuantities: false);
            return Page();
        }

        return RedirectToPage(
            "/SalesInvoices/Overview",
            new { id = result.Id });
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        if (await permissionChecker.HasPermissionAsync(User, PermissionResources.TaxCode, PermissionActions.View))
            TaxOptions = await db.TaxCodes.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive && !x.IsWithholding && (x.AppliesTo == "Sales" || x.AppliesTo == "Both"))
                .OrderBy(x => x.CalculationSequence).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        var orderOptions = await (
            from order in db.SalesOrders.AsNoTracking()
            join customer in db.BusinessPartners.AsNoTracking()
                on order.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on order.CurrencyId equals currency.Id
            where !order.IsDeleted &&
                  (order.Status == SalesOrderStatuses.Confirmed ||
                   order.Status == SalesOrderStatuses.Processing ||
                   order.Status == SalesOrderStatuses.PartiallyFulfilled ||
                   order.Status == SalesOrderStatuses.Completed)
            orderby order.Number descending
            select new
            {
                order.Id,
                order.Number,
                Customer = customer.Code + " · " + customer.Name,
                currency.CurrencyCode
            }).ToListAsync();
        var orderIds = orderOptions.Select(x => x.Id).ToArray();
        var invoiceableOrderIds = await db.SalesOrderLines.AsNoTracking()
            .Where(x => orderIds.Contains(x.SalesOrderId) &&
                        x.Quantity - x.CancelledQuantity - x.InvoicedQuantity > 0m)
            .Select(x => x.SalesOrderId)
            .Distinct()
            .ToListAsync();
        SalesOrderOptions = orderOptions
            .Where(x => invoiceableOrderIds.Contains(x.Id))
            .Select(x => new SelectListItem(
                x.Number + " · " + x.Customer + " · " + x.CurrencyCode,
                x.Id.ToString()))
            .ToList();

        BranchOptions = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
    }

    private async Task LoadSelectedSalesOrderAsync(bool defaultQuantities)
    {
        SelectedSalesOrder = await (
            from order in db.SalesOrders.AsNoTracking()
            join quotation in db.Quotations.AsNoTracking()
                on order.QuotationId equals quotation.Id into quotations
            from quotation in quotations.DefaultIfEmpty()
            join opportunity in db.Opportunities.AsNoTracking()
                on quotation.OpportunityId equals opportunity.Id into opportunities
            from opportunity in opportunities.DefaultIfEmpty()
            join customer in db.BusinessPartners.AsNoTracking()
                on order.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on order.CurrencyId equals currency.Id
            where order.Id == Input.SalesOrderId &&
                  !order.IsDeleted
            select new SalesOrderSummary(
                order.Id,
                order.Number,
                order.Status,
                quotation == null ? Guid.Empty : quotation.Id,
                quotation == null ? "Direct sale" : quotation.Number,
                opportunity == null ? Guid.Empty : opportunity.Id,
                opportunity == null ? "-" : opportunity.Number,
                opportunity == null ? "-" : opportunity.Title,
                customer.Code + " · " + customer.Name,
                currency.CurrencyCode,
                order.OrderDate,
                order.GrandTotal))
            .SingleOrDefaultAsync();
        if (SelectedSalesOrder is null)
        {
            Lines = [];
            Input.Lines = [];
            return;
        }

        var postedQuantities = Input.Lines
            .GroupBy(x => x.SalesOrderLineId)
            .ToDictionary(x => x.Key, x => x.Last());
        Lines = await (
            from line in db.SalesOrderLines.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id
            join uom in db.UnitsOfMeasure.AsNoTracking()
                on line.UnitOfMeasureId equals uom.Id into uoms
            from uom in uoms.DefaultIfEmpty()
            join warehouse in db.Warehouses.AsNoTracking()
                on line.WarehouseId equals warehouse.Id into warehouses
            from warehouse in warehouses.DefaultIfEmpty()
            where line.SalesOrderId == Input.SalesOrderId
            orderby line.LineNumber
            select new
            {
                Line = line,
                ProductCode = product.Code,
                ProductName = product.Name,
                UomCode = uom == null ? "-" : uom.Code,
                WarehouseCode = warehouse == null ? "-" : warehouse.Code + " · " + warehouse.Name
            }).ToListAsync()
            .ContinueWith(task => task.Result.Select(x =>
            {
                var remaining =
                    x.Line.Quantity -
                    x.Line.CancelledQuantity -
                    x.Line.InvoicedQuantity;
                if (remaining < 0m)
                {
                    remaining = 0m;
                }
                var posted = postedQuantities.GetValueOrDefault(x.Line.Id);
                var quantity = defaultQuantities
                    ? remaining
                    : posted?.Quantity ?? 0m;
                return new LineView(
                    x.Line.Id,
                    x.Line.LineNumber,
                    x.Line.ProductId,
                    x.ProductCode,
                    x.ProductName,
                    x.UomCode,
                    x.Line.WarehouseId,
                    x.WarehouseCode,
                    x.Line.Description,
                    x.Line.Quantity,
                    x.Line.CancelledQuantity,
                    x.Line.InvoicedQuantity,
                    remaining,
                    x.Line.UnitPrice,
                    x.Line.DiscountPercent,
                    x.Line.TaxPercent,
                    quantity,
                    posted?.Note);
            }).ToList());
        Input.Lines = Lines
            .Select(x => new LineInput
            {
                SalesOrderLineId = x.SalesOrderLineId,
                Quantity = x.Quantity,
                Note = x.Note,
                SerialUnitIds = postedQuantities.TryGetValue(x.SalesOrderLineId, out var input) ? input.SerialUnitIds : []
            })
            .ToList();
    }

    public Task<SOP.Services.SerialChoiceSet> SerialChoicesAsync(Guid lineId) => SOP.Services.SerialUnitChoices.ForLineAsync(db, lineId, true);

    private static Guid FirstOptionId(IReadOnlyList<SelectListItem> options) =>
        Guid.TryParse(options.FirstOrDefault()?.Value, out var id)
            ? id
            : Guid.Empty;

    public sealed class InputModel
    {
        public bool UseTaxCodes { get; set; }
        public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public List<Guid> TaxCodeIds { get; set; } = [];
        public Guid SalesOrderId { get; set; }
        public Guid BranchId { get; set; }
        public DateOnly InvoiceDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        public decimal FreightAmount { get; set; }
        public string? Note { get; set; }
        public List<LineInput> Lines { get; set; } = [];
    }

    public sealed class LineInput
    {
        public List<Guid> SerialUnitIds { get; set; } = [];
        public Guid SalesOrderLineId { get; set; }
        public decimal Quantity { get; set; }
        public string? Note { get; set; }
    }

    public sealed record SalesOrderSummary(
        Guid Id,
        string Number,
        string Status,
        Guid QuotationId,
        string QuotationNumber,
        Guid OpportunityId,
        string OpportunityNumber,
        string OpportunityTitle,
        string Customer,
        string CurrencyCode,
        DateTime OrderDate,
        decimal GrandTotal);

    public sealed record LineView(
        Guid SalesOrderLineId,
        int LineNumber,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        string UomCode,
        Guid? WarehouseId,
        string WarehouseLabel,
        string Description,
        decimal QuantityOrdered,
        decimal CancelledQuantity,
        decimal InvoicedQuantity,
        decimal RemainingQuantity,
        decimal UnitPrice,
        decimal DiscountPercent,
        decimal TaxPercent,
        decimal Quantity,
        string? Note);
}
