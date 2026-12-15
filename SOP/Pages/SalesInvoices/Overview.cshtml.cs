using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.SalesInvoices;

public sealed class OverviewModel(
    ApplicationDbContext db,
    ISalesInvoiceService salesInvoiceService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public DateOnly EditInvoiceDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public DateOnly EditDueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public decimal EditFreightAmount { get; set; }
    [BindProperty] public string? EditNote { get; set; }
    [BindProperty] public string ActionReason { get; set; } = string.Empty;

    [TempData] public string? Flash { get; set; }

    public SalesInvoiceDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<SalesInvoiceLineRow> Lines { get; private set; } = [];
    public IReadOnlyList<SourceOrderRow> SourceOrders { get; private set; } = [];
    public int PageSize { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanCancel { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await salesInvoiceService.UpdateDetailsAsync(
            new UpdateSalesInvoiceDetailsCommand(
                id,
                EditInvoiceDate,
                EditDueDate,
                EditFreightAmount,
                EditNote,
                version),
            User);
        Flash = Message(result, "Detail Sales Invoice berhasil diperbarui.");
        return RedirectToPage("/SalesInvoices/Overview", new { id });
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid id, long version)
    {
        var result = await salesInvoiceService.ApproveAsync(
            new ApproveSalesInvoiceCommand(id, version),
            User);
        Flash = Message(result, "Sales Invoice berhasil diapprove dan Open Item AR dibuat.");
        return RedirectToPage("/SalesInvoices/Overview", new { id });
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id, long version)
    {
        var result = await salesInvoiceService.CancelAsync(
            new CancelSalesInvoiceCommand(id, ActionReason, version),
            User);
        Flash = Message(result, "Sales Invoice berhasil dicancel.");
        return RedirectToPage("/SalesInvoices/Overview", new { id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.SalesInvoice,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Edit);
        CanApprove = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Approve);
        CanCancel = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Cancel);
        PageSize = await preferences.GetListPageSizeAsync();

        Item = await (
            from invoice in db.SalesInvoices.AsNoTracking()
            join branch in db.Branches.AsNoTracking()
                on invoice.BranchId equals branch.Id
            join customer in db.BusinessPartners.AsNoTracking()
                on invoice.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on invoice.CurrencyId equals currency.Id
            join paymentTerm in db.PaymentTerms.AsNoTracking()
                on invoice.PaymentTermId equals paymentTerm.Id into paymentTerms
            from paymentTerm in paymentTerms.DefaultIfEmpty()
            join openItem in db.OpenItems.AsNoTracking()
                on invoice.OpenItemId equals openItem.Id into openItems
            from openItem in openItems.DefaultIfEmpty()
            where invoice.Id == Id
            select new SalesInvoiceDetails(
                invoice.Id,
                invoice.Number,
                invoice.BranchId,
                branch.Code,
                branch.Name,
                invoice.CustomerId,
                customer.Code,
                customer.Name,
                invoice.CurrencyId,
                currency.CurrencyCode,
                currency.Name,
                invoice.PaymentTermId,
                paymentTerm == null ? null : paymentTerm.Code + " · " + paymentTerm.Name,
                invoice.InvoiceDate,
                invoice.DueDate,
                invoice.ExchangeRateSnapshot,
                invoice.SubtotalAmount,
                invoice.DiscountAmount,
                invoice.TaxAmount,
                invoice.FreightAmount,
                invoice.TotalAmount,
                invoice.OpenItemId,
                openItem == null ? null : openItem.Number,
                invoice.Status,
                invoice.Note,
                invoice.CancellationReason,
                invoice.ApprovedAt,
                invoice.PostedAt,
                invoice.CancelledAt,
                invoice.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }

        EditInvoiceDate = Item.InvoiceDate;
        EditDueDate = Item.DueDate;
        EditFreightAmount = Item.FreightAmount;
        EditNote = Item.Note;

        Fields =
        [
            RelatedField(
                "Branch",
                $"{Item.BranchCode} · {Item.BranchName}",
                "/MasterData/Overview",
                "branch",
                Item.BranchId),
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
            Item.PaymentTermId.HasValue
                ? RelatedField(
                    "Payment Term",
                    Item.PaymentTermLabel ?? "-",
                    "/MasterData/Overview",
                    "payment-term",
                    Item.PaymentTermId.Value)
                : new("Payment Term", "-", null, null, null),
            Item.OpenItemId.HasValue
                ? RelatedField(
                    "Open Item AR",
                    Item.OpenItemNumber ?? "-",
                    "/Payments/Overview",
                    "open-item",
                    Item.OpenItemId.Value)
                : new("Open Item AR", "-", null, null, null),
            new("Status", Item.Status, null, null, null),
            new("Invoice Date", Item.InvoiceDate.ToString("yyyy-MM-dd"), null, null, null),
            new("Due Date", Item.DueDate.ToString("yyyy-MM-dd"), null, null, null),
            new("Exchange Rate", Item.ExchangeRateSnapshot.ToString("N6"), null, null, null),
            new("Subtotal", $"{Item.CurrencyCode} {Item.SubtotalAmount:N2}", null, null, null),
            new("Discount", $"{Item.CurrencyCode} {Item.DiscountAmount:N2}", null, null, null),
            new("Tax", $"{Item.CurrencyCode} {Item.TaxAmount:N2}", null, null, null),
            new("Freight", $"{Item.CurrencyCode} {Item.FreightAmount:N2}", null, null, null),
            new("Total", $"{Item.CurrencyCode} {Item.TotalAmount:N2}", null, null, null),
            new("Notes", Item.Note ?? "-", null, null, null),
            new("Cancel Reason", Item.CancellationReason ?? "-", null, null, null),
            new("Approved At", Item.ApprovedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Posted At", Item.PostedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Cancelled At", Item.CancelledAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];

        Lines = await (
            from line in db.SalesInvoiceLines.AsNoTracking()
            join order in db.SalesOrders.AsNoTracking()
                on line.SalesOrderId equals order.Id into orders
            from order in orders.DefaultIfEmpty()
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id
            join uom in db.UnitsOfMeasure.AsNoTracking()
                on line.UnitOfMeasureId equals uom.Id into uoms
            from uom in uoms.DefaultIfEmpty()
            join warehouse in db.Warehouses.AsNoTracking()
                on line.WarehouseId equals warehouse.Id into warehouses
            from warehouse in warehouses.DefaultIfEmpty()
            where line.SalesInvoiceId == Item.Id
            orderby line.LineNumber
            select new SalesInvoiceLineRow(
                line.Id,
                line.LineNumber,
                line.SalesOrderId,
                order == null ? "Direct sale" : order.Number,
                line.SalesOrderLineId,
                line.ProductId,
                product.Code,
                product.Name,
                line.UnitOfMeasureId,
                uom == null ? "-" : uom.Code,
                line.WarehouseId,
                warehouse == null ? "-" : warehouse.Code + " · " + warehouse.Name,
                line.Description,
                line.Quantity,
                line.UnitPrice,
                line.DiscountPercent,
                line.DiscountAmount,
                line.TaxPercent,
                line.TaxAmount,
                line.LineTotal,
                line.Note))
            .ToListAsync();

        SourceOrders = Lines.Where(x => x.SalesOrderId.HasValue)
            .GroupBy(x => new { x.SalesOrderId, x.SalesOrderNumber })
            .Select(x => new SourceOrderRow(
                x.Key.SalesOrderId!.Value,
                x.Key.SalesOrderNumber,
                x.Sum(line => line.Quantity),
                x.Sum(line => line.LineTotal)))
            .OrderBy(x => x.Number)
            .ToList();
        return Page();
    }

    private static OverviewField RelatedField(
        string label,
        string value,
        string page,
        string? type,
        Guid id) =>
        new(label, value, page, type, id);

    private static string Message(SalesInvoiceResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record SalesInvoiceDetails(
        Guid Id,
        string Number,
        Guid BranchId,
        string BranchCode,
        string BranchName,
        Guid CustomerId,
        string CustomerCode,
        string CustomerName,
        Guid CurrencyId,
        string CurrencyCode,
        string CurrencyName,
        Guid? PaymentTermId,
        string? PaymentTermLabel,
        DateOnly InvoiceDate,
        DateOnly DueDate,
        decimal ExchangeRateSnapshot,
        decimal SubtotalAmount,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal FreightAmount,
        decimal TotalAmount,
        Guid? OpenItemId,
        string? OpenItemNumber,
        string Status,
        string? Note,
        string? CancellationReason,
        DateTime? ApprovedAt,
        DateTime? PostedAt,
        DateTime? CancelledAt,
        long Version);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);

    public sealed record SalesInvoiceLineRow(
        Guid Id,
        int LineNumber,
        Guid? SalesOrderId,
        string SalesOrderNumber,
        Guid? SalesOrderLineId,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        Guid? UnitOfMeasureId,
        string UnitOfMeasureCode,
        Guid? WarehouseId,
        string WarehouseLabel,
        string Description,
        decimal Quantity,
        decimal UnitPrice,
        decimal DiscountPercent,
        decimal DiscountAmount,
        decimal TaxPercent,
        decimal TaxAmount,
        decimal LineTotal,
        string? Note);

    public sealed record SourceOrderRow(
        Guid Id,
        string Number,
        decimal Quantity,
        decimal Amount);
}
