using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesOrders;

public sealed class OverviewModel(
    ApplicationDbContext db,
    ISalesOrderService salesOrderService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public Guid? EditSalesPriceListId { get; set; }
    [BindProperty] public Guid? EditPaymentTermId { get; set; }
    [BindProperty] public DateTime EditOrderDate { get; set; } = DateTime.UtcNow.Date;
    [BindProperty] public decimal EditExchangeRate { get; set; } = 1m;
    [BindProperty] public string? EditNotes { get; set; }
    [BindProperty] public string ActionReason { get; set; } = string.Empty;

    [TempData] public string? Flash { get; set; }
    [TempData] public bool FlashIsError { get; set; }

    public SalesOrderDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<SalesOrderLineRow> Lines { get; private set; } = [];
    public IReadOnlyList<SelectListItem> SalesPriceListOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PaymentTermOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> WarehouseOptions { get; private set; } = [];
    public int PageSize { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanCreatePurchaseRequest { get; private set; }
    public IReadOnlyList<PurchaseRequestRow> PurchaseRequests { get; private set; } = [];
    public bool CanSubmit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanCancel { get; private set; }
    public bool CanClose { get; private set; }
    public bool CanCreateSalesInvoice { get; private set; }
    public bool CanCreateGoodsIssue { get; private set; }
    public bool CanReserveStock { get; private set; }
    public IReadOnlyList<SalesInvoiceRow> SalesInvoices { get; private set; } = [];
    public IReadOnlyList<SalesGoodsIssueRow> GoodsIssues { get; private set; } = [];
    public IReadOnlyList<DeliveryPrintRow> Deliveries { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await salesOrderService.UpdateDetailsAsync(
            new UpdateSalesOrderDetailsCommand(
                id,
                EditSalesPriceListId,
                EditPaymentTermId,
                EditOrderDate,
                EditExchangeRate,
                EditNotes,
                version),
            User);
        SetFlash(result, "Detail Sales Order berhasil diperbarui.");
        return RedirectToPage("/SalesOrders/Overview", new { id });
    }

    public async Task<IActionResult> OnPostUpdateWarehouseAsync(Guid id, Guid lineId, Guid warehouseId, long version)
    {
        var result = warehouseId != Guid.Empty && version > 0
            ? await salesOrderService.UpdateLineWarehouseAsync(new(id, lineId, warehouseId, version), User)
            : SalesOrderResult.Failure("Pilih gudang yang valid.");
        SetFlash(result, "Gudang baris Sales Order berhasil diperbarui.");
        return RedirectToPage("/SalesOrders/Overview", null, new { id }, "line");
    }

    public async Task<IActionResult> OnPostSubmitAsync(Guid id, long version)
    {
        var result = await salesOrderService.SubmitAsync(
            new SubmitSalesOrderCommand(id, version),
            User);
        SetFlash(result, "Sales Order berhasil disubmit.");
        return RedirectToPage("/SalesOrders/Overview", new { id });
    }

    public async Task<IActionResult> OnPostReserveAsync(Guid id, long version)
    {
        var result = await salesOrderService.ReserveAvailableStockAsync(new(id, version), User);
        SetFlash(result, "Available stock reserved for this Sales Order.");
        return RedirectToPage("/SalesOrders/Overview", new { id });
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid id, long version)
    {
        var result = await salesOrderService.ApproveAsync(
            new ApproveSalesOrderCommand(id, version),
            User);
        SetFlash(result, "Sales Order berhasil diapprove/confirm.");
        return RedirectToPage("/SalesOrders/Overview", new { id });
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id, long version)
    {
        var result = await salesOrderService.CancelAsync(
            new CancelSalesOrderCommand(id, ActionReason, version),
            User);
        SetFlash(result, "Sales Order berhasil dicancel.");
        return RedirectToPage("/SalesOrders/Overview", new { id });
    }

    public async Task<IActionResult> OnPostCloseAsync(Guid id, long version)
    {
        var result = await salesOrderService.CloseAsync(
            new CloseSalesOrderCommand(id, ActionReason, version),
            User);
        SetFlash(result, "Sales Order berhasil diclose.");
        return RedirectToPage("/SalesOrders/Overview", new { id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.SalesOrder,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Edit);
        CanSubmit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Submit);
        CanApprove = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Approve);
        CanCancel = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Cancel);
        CanClose = CanEdit;
        CanCreateSalesInvoice = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        Item = await (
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
            join priceList in db.SalesPriceLists.AsNoTracking()
                on order.SalesPriceListId equals priceList.Id into priceLists
            from priceList in priceLists.DefaultIfEmpty()
            join paymentTerm in db.PaymentTerms.AsNoTracking()
                on order.PaymentTermId equals paymentTerm.Id into paymentTerms
            from paymentTerm in paymentTerms.DefaultIfEmpty()
            where order.Id == Id && !order.IsDeleted
            select new SalesOrderDetails(
                order.Id,
                order.Number,
                order.QuotationId,
                quotation == null ? "Direct sale" : quotation.Number,
                opportunity == null ? null : (Guid?)opportunity.Id,
                opportunity == null ? "-" : opportunity.Number,
                opportunity == null ? "-" : opportunity.Title,
                order.CustomerId,
                customer.Code,
                customer.Name,
                order.BranchId,
                order.CurrencyId,
                currency.CurrencyCode,
                currency.Name,
                order.SalesPriceListId,
                priceList == null ? null : priceList.Code + " · " + priceList.Name,
                order.PaymentTermId,
                paymentTerm == null ? null : paymentTerm.Code + " · " + paymentTerm.Name,
                order.Status,
                order.OrderDate,
                order.ExchangeRate,
                order.Subtotal,
                order.HeaderDiscountAmount,
                order.TaxAmount,
                order.GrandTotal,
                order.RequiresApproval,
                order.ApprovalReason,
                order.Notes,
                order.SubmittedAt,
                order.ConfirmedAt,
                order.CancelledAt,
                order.ClosedAt,
                order.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }

        CanCreatePurchaseRequest = Item.BranchId.HasValue &&
            (Item.Status is SalesOrderStatuses.Confirmed or SalesOrderStatuses.Processing or SalesOrderStatuses.PartiallyFulfilled) &&
            await permissionChecker.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Create);
        if (await permissionChecker.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.View))
        {
            PurchaseRequests = await (from link in db.SalesOrderPurchaseRequests.AsNoTracking()
                join request in db.PurchaseRequests.AsNoTracking() on link.PurchaseRequestId equals request.Id
                where link.SalesOrderId == Item.Id
                orderby request.Number
                select new PurchaseRequestRow(request.Id, request.Number, request.Status)).ToListAsync();
        }
        if (CanEdit && Item.Status == SalesOrderStatuses.Draft)
        {
            var owner = await db.SalesOrders.AsNoTracking().Where(x => x.Id == Id)
                .Select(x => x.CreatedBy).SingleAsync();
            var options = new List<SelectListItem>();
            foreach (var warehouse in await db.Warehouses.IgnoreQueryFilters().AsNoTracking()
                         .Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync())
            {
                if (await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.SalesOrder,
                        PermissionActions.Edit, warehouse.BranchId, warehouse.Id, owner))
                    options.Add(new(warehouse.Code + " · " + warehouse.Name, warehouse.Id.ToString()));
            }
            WarehouseOptions = options;
        }

        EditSalesPriceListId = Item.SalesPriceListId;
        EditPaymentTermId = Item.PaymentTermId;
        EditOrderDate = Item.OrderDate;
        EditExchangeRate = Item.ExchangeRate;
        EditNotes = Item.Notes;
        await LoadOptionsAsync(Item.CurrencyId);

        Fields =
        [
            RelatedField(
                "Quotation",
                Item.QuotationNumber,
                "/Quotations/Overview",
                null,
                Item.QuotationId),
            RelatedField(
                "Opportunity",
                $"{Item.OpportunityNumber} · {Item.OpportunityTitle}",
                "/Opportunities/Overview",
                null,
                Item.OpportunityId),
            RelatedField(
                "Customer",
                $"{Item.CustomerCode} · {Item.CustomerName}",
                "/MasterData/Overview",
                "business-partner",
                Item.CustomerId),
            RelatedField(
                "Currency",
                $"{Item.CurrencyCode} · {Item.CurrencyName}",
                "/MasterData/Overview",
                "currency",
                Item.CurrencyId),
            Item.SalesPriceListId.HasValue
                ? RelatedField(
                    "Sales Price List",
                    Item.SalesPriceListLabel ?? "-",
                    "/PriceLists/Overview",
                    null,
                    Item.SalesPriceListId.Value)
                : new("Sales Price List", "-", null, null, null),
            Item.PaymentTermId.HasValue
                ? RelatedField(
                    "Payment Term",
                    Item.PaymentTermLabel ?? "-",
                    "/MasterData/Overview",
                    "payment-term",
                    Item.PaymentTermId.Value)
                : new("Payment Term", "-", null, null, null),
            new("Status", Item.Status, null, null, null),
            new("Order Date", Item.OrderDate.ToString("yyyy-MM-dd"), null, null, null),
            new("Exchange Rate", Item.ExchangeRate.ToString("N6"), null, null, null),
            new("Subtotal", $"{Item.CurrencyCode} {Item.Subtotal:N2}", null, null, null),
            new("Header Discount", $"{Item.CurrencyCode} {Item.HeaderDiscountAmount:N2}", null, null, null),
            new("Tax", $"{Item.CurrencyCode} {Item.TaxAmount:N2}", null, null, null),
            new("Grand Total", $"{Item.CurrencyCode} {Item.GrandTotal:N2}", null, null, null),
            new("Requires Approval", Item.RequiresApproval ? "Ya" : "Tidak", null, null, null),
            new("Reason", Item.ApprovalReason ?? "-", null, null, null),
            new("Notes", Item.Notes ?? "-", null, null, null),
            new("Submitted At", Item.SubmittedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Confirmed At", Item.ConfirmedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Cancelled At", Item.CancelledAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Closed At", Item.ClosedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];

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
            where line.SalesOrderId == Item.Id
            orderby line.LineNumber
            select new SalesOrderLineRow(
                line.Id,
                line.LineNumber,
                line.QuotationLineId,
                line.ProductId,
                product.Code,
                product.Name,
                line.UnitOfMeasureId,
                uom == null ? "-" : uom.Code,
                line.WarehouseId,
                warehouse == null ? "-" : warehouse.Code + " · " + warehouse.Name,
                line.WarehouseId.HasValue
                    ? db.WarehouseProductLocations
                        .Where(x =>
                            x.WarehouseId == line.WarehouseId &&
                            x.ProductId == line.ProductId &&
                            x.IsActive &&
                            x.IsDefaultIssue)
                        .Select(x => x.Shelf)
                        .FirstOrDefault()
                    : null,
                line.Description,
                line.FulfillmentStatus,
                line.Quantity,
                line.BaseUnitPrice,
                line.DiscountPercent,
                line.DiscountAmount,
                line.TaxPercent,
                line.TaxAmount,
                line.LineTotal,
                line.ReservedQuantity,
                line.DeliveredQuantity,
                line.InvoicedQuantity,
                line.CancelledQuantity))
            .ToListAsync();

        CanCreateGoodsIssue = CanEdit &&
            (Item.Status is SalesOrderStatuses.Confirmed or
                SalesOrderStatuses.Processing or
                SalesOrderStatuses.PartiallyFulfilled) &&
            Lines.Any(x => x.ReservedQuantity > 0m);
        CanReserveStock = CanEdit && (Item.Status is SalesOrderStatuses.Confirmed or SalesOrderStatuses.Processing or SalesOrderStatuses.PartiallyFulfilled) &&
            await (from line in db.SalesOrderLines.AsNoTracking() join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
                where line.SalesOrderId == Id && product.IsActive && product.IsInventoryItem &&
                    line.Quantity > line.CancelledQuantity + line.DeliveredQuantity + line.ReservedQuantity
                select line.Id).AnyAsync();

        GoodsIssues = await (
            from issue in db.SalesGoodsIssues.AsNoTracking()
            join line in db.SalesGoodsIssueLines.AsNoTracking()
                on issue.Id equals line.SalesGoodsIssueId
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking()
                on line.WarehouseId equals warehouse.Id
            where issue.SalesOrderId == Item.Id
            orderby issue.IssueDate descending, issue.Number descending, line.LineNumber
            select new SalesGoodsIssueRow(
                issue.Id,
                issue.Number,
                issue.IssueDate,
                issue.Status,
                line.LineNumber,
                line.ProductId,
                product.Code,
                product.Name,
                line.WarehouseId,
                warehouse.Code + " · " + warehouse.Name,
                line.Shelf,
                line.Quantity,
                issue.Note))
            .ToListAsync();

        Deliveries = await db.OrderDeliveries.AsNoTracking()
            .Where(x => db.SalesOrderDeliveries.Any(link => link.SalesOrderId == Item.Id && link.OrderDeliveryId == x.Id))
            .OrderByDescending(x => x.DeliveryDate).ThenBy(x => x.Number)
            .Select(x => new DeliveryPrintRow(x.Id, x.Number, x.DeliveryDate, x.Status))
            .ToListAsync();

        var invoiceRows = await (
            from invoiceLine in db.SalesInvoiceLines.AsNoTracking()
            join invoice in db.SalesInvoices.AsNoTracking()
                on invoiceLine.SalesInvoiceId equals invoice.Id
            join openItem in db.OpenItems.AsNoTracking()
                on invoice.OpenItemId equals openItem.Id into openItems
            from openItem in openItems.DefaultIfEmpty()
            where invoiceLine.SalesOrderId == Item.Id
            select new
            {
                invoice.Id,
                invoice.Number,
                invoice.Status,
                invoice.InvoiceDate,
                invoice.DueDate,
                invoice.TotalAmount,
                invoice.Version,
                OpenItemId = openItem == null ? null : (Guid?)openItem.Id,
                OpenItemNumber = openItem == null ? null : openItem.Number,
                invoiceLine.LineTotal
            }).ToListAsync();
        SalesInvoices = invoiceRows
            .GroupBy(x => new
            {
                x.Id,
                x.Number,
                x.Status,
                x.InvoiceDate,
                x.DueDate,
                x.TotalAmount,
                x.Version,
                x.OpenItemId,
                x.OpenItemNumber
            })
            .Select(x => new SalesInvoiceRow(
                x.Key.Id,
                x.Key.Number,
                x.Key.Status,
                x.Key.InvoiceDate,
                x.Key.DueDate,
                x.Key.TotalAmount,
                x.Sum(line => line.LineTotal),
                x.Key.OpenItemId,
                x.Key.OpenItemNumber,
                x.Key.Version))
            .OrderByDescending(x => x.Number)
            .ToList();
        return Page();
    }

    private async Task LoadOptionsAsync(Guid currencyId)
    {
        SalesPriceListOptions =
        [
            new SelectListItem("Tanpa Sales Price List", "")
        ];
        SalesPriceListOptions = SalesPriceListOptions.Concat(
            await db.SalesPriceLists.AsNoTracking()
                .Where(x => x.IsActive &&
                            !x.IsDeleted &&
                            x.CurrencyId == currencyId)
                .OrderBy(x => x.Code)
                .Select(x => new SelectListItem(
                    x.Code + " · " + x.Name,
                    x.Id.ToString()))
                .ToListAsync())
            .ToList();
        PaymentTermOptions =
        [
            new SelectListItem("Tanpa Payment Term", "")
        ];
        PaymentTermOptions = PaymentTermOptions.Concat(
            await db.PaymentTerms.AsNoTracking()
                .Where(x => x.IsActive &&
                            !x.IsDeleted &&
                            (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                             x.AppliesTo == PaymentTermAppliesTo.Both))
                .OrderBy(x => x.Code)
                .Select(x => new SelectListItem(
                    x.Code + " · " + x.Name,
                    x.Id.ToString()))
                .ToListAsync())
            .ToList();
    }

    private static OverviewField RelatedField(
        string label,
        string value,
        string page,
        string? type,
        Guid? id) =>
        new(label, value, id.HasValue ? page : null, type, id);

    private void SetFlash(SalesOrderResult result, string success)
    {
        FlashIsError = !result.Succeeded;
        Flash = result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);
    }

    public sealed record DeliveryPrintRow(Guid Id, string Number, DateOnly DeliveryDate, string Status);
    public sealed record PurchaseRequestRow(Guid Id, string Number, string Status);

    public sealed record SalesOrderDetails(
        Guid Id,
        string Number,
        Guid? QuotationId,
        string QuotationNumber,
        Guid? OpportunityId,
        string OpportunityNumber,
        string OpportunityTitle,
        Guid CustomerId,
        string CustomerCode,
        string CustomerName,
        Guid? BranchId,
        Guid CurrencyId,
        string CurrencyCode,
        string CurrencyName,
        Guid? SalesPriceListId,
        string? SalesPriceListLabel,
        Guid? PaymentTermId,
        string? PaymentTermLabel,
        string Status,
        DateTime OrderDate,
        decimal ExchangeRate,
        decimal Subtotal,
        decimal HeaderDiscountAmount,
        decimal TaxAmount,
        decimal GrandTotal,
        bool RequiresApproval,
        string? ApprovalReason,
        string? Notes,
        DateTime? SubmittedAt,
        DateTime? ConfirmedAt,
        DateTime? CancelledAt,
        DateTime? ClosedAt,
        long Version);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);

    public sealed record SalesOrderLineRow(
        Guid Id,
        int LineNumber,
        Guid? QuotationLineId,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        Guid? UnitOfMeasureId,
        string UnitOfMeasureCode,
        Guid? WarehouseId,
        string WarehouseLabel,
        string? Shelf,
        string Description,
        string FulfillmentStatus,
        decimal Quantity,
        decimal BaseUnitPrice,
        decimal DiscountPercent,
        decimal DiscountAmount,
        decimal TaxPercent,
        decimal TaxAmount,
        decimal LineTotal,
        decimal ReservedQuantity,
        decimal DeliveredQuantity,
        decimal InvoicedQuantity,
        decimal CancelledQuantity);

    public sealed record SalesGoodsIssueRow(
        Guid Id,
        string Number,
        DateOnly IssueDate,
        string Status,
        int LineNumber,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        Guid WarehouseId,
        string WarehouseLabel,
        string Shelf,
        decimal Quantity,
        string? Note);

    public sealed record SalesInvoiceRow(
        Guid Id,
        string Number,
        string Status,
        DateOnly InvoiceDate,
        DateOnly DueDate,
        decimal TotalAmount,
        decimal SourceOrderAmount,
        Guid? OpenItemId,
        string? OpenItemNumber,
        long Version);
}
