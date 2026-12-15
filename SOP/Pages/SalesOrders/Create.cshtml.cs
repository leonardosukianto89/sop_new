using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesOrders;

public sealed class CreateModel(
    ApplicationDbContext db,
    ISalesOrderService salesOrderService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public Guid? QuotationId { get; set; }

    public IReadOnlyList<SelectListItem> QuotationOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> WarehouseOptions { get; private set; } = [];
    public QuotationSummary? SelectedQuotation { get; private set; }
    public IReadOnlyList<LineView> Lines { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        Input.QuotationId = QuotationId ?? Guid.Empty;
        if (!QuotationId.HasValue && Request.Query["source"] != "quotation")
            return RedirectToPage("/Sales/Direct", new { kind = "order" });
        Input.OrderDate = DateTime.UtcNow.Date;
        await LoadOptionsAsync();
        if (Input.QuotationId == Guid.Empty &&
            Guid.TryParse(QuotationOptions.FirstOrDefault()?.Value, out var quotationId))
        {
            Input.QuotationId = quotationId;
        }
        await LoadSelectedQuotationAsync(defaultQuantities: true);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        await LoadSelectedQuotationAsync(defaultQuantities: false);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var quantities = Input.Lines
            .Where(x => x.Quantity > 0)
            .ToDictionary(x => x.QuotationLineId, x => x.Quantity);
        var result = await salesOrderService.CreateFromQuotationAsync(
            new CreateSalesOrderFromQuotationCommand(
                Input.QuotationId,
                Input.OrderDate,
                Input.WarehouseId,
                quantities,
                Input.Notes,
                Input.IdempotencyKey),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            await LoadSelectedQuotationAsync(defaultQuantities: false);
            return Page();
        }

        return RedirectToPage(
            "/SalesOrders/Overview",
            new { id = result.Id });
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        QuotationOptions = await (
            from quotation in db.Quotations.AsNoTracking()
            join customer in db.BusinessPartners.AsNoTracking()
                on quotation.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on quotation.CurrencyId equals currency.Id
            where !quotation.IsDeleted &&
                  quotation.Status == QuotationStatuses.Accepted &&
                  quotation.ValidUntil.Date >= DateTime.UtcNow.Date
            orderby quotation.Number descending
            select new SelectListItem(
                quotation.Number + " \u00B7 " + customer.Code + " \u00B7 " +
                currency.CurrencyCode + " \u00B7 " + quotation.GrandTotal.ToString("N2"),
                quotation.Id.ToString()))
            .ToListAsync();

        WarehouseOptions = [new SelectListItem("Tanpa Warehouse", "")];
        WarehouseOptions = WarehouseOptions.Concat(await db.Warehouses.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " \u00B7 " + x.Name,
                x.Id.ToString()))
            .ToListAsync()).ToList();
    }

    private async Task LoadSelectedQuotationAsync(bool defaultQuantities)
    {
        SelectedQuotation = await (
            from quotation in db.Quotations.AsNoTracking()
            join opportunity in db.Opportunities.AsNoTracking()
                on quotation.OpportunityId equals opportunity.Id into opportunities
            from opportunity in opportunities.DefaultIfEmpty()
            join customer in db.BusinessPartners.AsNoTracking()
                on quotation.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on quotation.CurrencyId equals currency.Id
            where quotation.Id == Input.QuotationId &&
                  !quotation.IsDeleted
            select new QuotationSummary(
                quotation.Id,
                quotation.Number,
                quotation.Status,
                opportunity == null ? Guid.Empty : opportunity.Id,
                opportunity == null ? "" : opportunity.Number,
                opportunity == null ? "" : opportunity.Title,
                customer.Code + " \u00B7 " + customer.Name,
                currency.CurrencyCode,
                quotation.QuotationDate,
                quotation.ValidUntil,
                quotation.GrandTotal))
            .SingleOrDefaultAsync();
        if (SelectedQuotation is null)
        {
            Lines = [];
            Input.Lines = [];
            return;
        }

        var quotationLines = await (
            from line in db.QuotationLines.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id
            join uom in db.UnitsOfMeasure.AsNoTracking()
                on line.UnitOfMeasureId equals uom.Id into uoms
            from uom in uoms.DefaultIfEmpty()
            where line.QuotationId == Input.QuotationId &&
                  line.AcceptedQuantity > 0
            orderby line.LineNumber
            select new
            {
                Line = line,
                ProductCode = product.Code,
                ProductName = product.Name,
                UomCode = uom == null ? "-" : uom.Code
            }).ToListAsync();
        var lineIds = quotationLines.Select(x => x.Line.Id).ToArray();
        var orderedByLine = await (
            from salesLine in db.SalesOrderLines.IgnoreQueryFilters().AsNoTracking()
            join order in db.SalesOrders.IgnoreQueryFilters().AsNoTracking()
                on salesLine.SalesOrderId equals order.Id
            where salesLine.QuotationLineId.HasValue &&
                  lineIds.Contains(salesLine.QuotationLineId.Value) &&
                  !order.IsDeleted &&
                  order.Status != SalesOrderStatuses.Cancelled
            group salesLine by salesLine.QuotationLineId!.Value
            into grouped
            select new
            {
                QuotationLineId = grouped.Key,
                Quantity = grouped.Sum(x => x.Quantity - x.CancelledQuantity)
            }).ToDictionaryAsync(x => x.QuotationLineId, x => x.Quantity);

        var postedQuantities = Input.Lines
            .GroupBy(x => x.QuotationLineId)
            .ToDictionary(x => x.Key, x => x.Last().Quantity);
        Lines = quotationLines
            .Select(x =>
            {
                var ordered = orderedByLine.GetValueOrDefault(x.Line.Id);
                var remaining = x.Line.AcceptedQuantity - ordered;
                if (remaining < 0)
                {
                    remaining = 0;
                }
                var quantity = defaultQuantities
                    ? remaining
                    : postedQuantities.GetValueOrDefault(x.Line.Id);
                return new LineView(
                    x.Line.Id,
                    x.Line.LineNumber,
                    x.Line.ProductId,
                    x.ProductCode,
                    x.ProductName,
                    x.UomCode,
                    x.Line.AcceptedQuantity,
                    ordered,
                    remaining,
                    x.Line.BaseUnitPrice,
                    x.Line.DiscountPercent,
                    x.Line.TaxPercent,
                    quantity);
            })
            .ToList();
        Input.Lines = Lines
            .Select(x => new LineInput
            {
                QuotationLineId = x.QuotationLineId,
                Quantity = x.Quantity
            })
            .ToList();
    }

    public sealed class InputModel
    {
        public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public Guid QuotationId { get; set; }
        public DateTime OrderDate { get; set; } = DateTime.UtcNow.Date;
        public Guid? WarehouseId { get; set; }
        public List<LineInput> Lines { get; set; } = [];
        public string? Notes { get; set; }
    }

    public sealed class LineInput
    {
        public Guid QuotationLineId { get; set; }
        public decimal Quantity { get; set; }
    }

    public sealed record QuotationSummary(
        Guid Id,
        string Number,
        string Status,
        Guid OpportunityId,
        string OpportunityNumber,
        string OpportunityTitle,
        string Customer,
        string CurrencyCode,
        DateTime QuotationDate,
        DateTime ValidUntil,
        decimal GrandTotal);

    public sealed record LineView(
        Guid QuotationLineId,
        int LineNumber,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        string UomCode,
        decimal AcceptedQuantity,
        decimal OrderedQuantity,
        decimal RemainingQuantity,
        decimal BaseUnitPrice,
        decimal DiscountPercent,
        decimal TaxPercent,
        decimal Quantity);
}
