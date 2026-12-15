using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Purchasing;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "request";
    public string Title { get; private set; } = "Purchase Request";
    public string Description { get; private set; } = string.Empty;
    public string? CreateLabel { get; private set; }
    public string? CreatePage { get; private set; }
    public int PageSize { get; private set; }
    public IReadOnlyList<Row> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Purchasing,
                PermissionActions.View))
        {
            return Forbid();
        }

        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        var canCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.Create);
        if (canCreate)
        {
            (CreateLabel, CreatePage) = Type switch
            {
                "order" => ("Create Purchase Order", "/Purchasing/DirectOrder"),
                "receipt" => ("Create Goods/Service Receipt", "/Purchasing/CreateReceipt"),
                "invoice" => ("Create Supplier Invoice", "/Purchasing/CreateSource"),
                _ => ("Create Purchase Request", "/Purchasing/CreateRequest")
            };
        }
        Items = Type switch
        {
            "order" => await LoadOrdersAsync(),
            "receipt" => await LoadReceiptsAsync(),
            "invoice" => await LoadInvoicesAsync(),
            _ => await LoadRequestsAsync()
        };
        return Page();
    }

    private async Task<IReadOnlyList<Row>> LoadRequestsAsync()
    {
        Title = "Purchase Request";
        Description = "Daftar kebutuhan pembelian internal sebelum sourcing/PO.";
        return await (from request in db.PurchaseRequests.AsNoTracking()
                      join branch in db.Branches.AsNoTracking()
                          on request.BranchId equals branch.Id
                      join department in db.Departments.AsNoTracking()
                          on request.DepartmentId equals department.Id
                      join currency in db.Currencies.AsNoTracking()
                          on request.CurrencyId equals currency.Id
                      where request.Status != "Cancelled"
                      orderby request.RequestDate descending, request.Number
                      select new Row(
                          request.Id,
                          request.Number,
                          department.Name,
                          branch.Name,
                          request.Status,
                          $"{currency.CurrencyCode} {request.EstimatedTotal:N2}",
                          request.RequestDate.ToString("yyyy-MM-dd")))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<Row>> LoadOrdersAsync()
    {
        Title = "Purchase Order";
        Description = "Daftar PO supplier dan saldo receipt/invoice.";
        return await (from order in db.PurchaseOrders.AsNoTracking()
                      join supplier in db.BusinessPartners.AsNoTracking()
                          on order.SupplierId equals supplier.Id
                      join branch in db.Branches.AsNoTracking()
                          on order.BranchId equals branch.Id
                      join currency in db.Currencies.AsNoTracking()
                          on order.CurrencyId equals currency.Id
                      where order.Status != "Cancelled"
                      orderby order.OrderDate descending, order.Number
                      select new Row(
                          order.Id,
                          order == null ? "Langsung" : order.Number,
                          supplier.Name,
                          branch.Name,
                          order.Status,
                          $"{currency.CurrencyCode} {order.TotalAmount:N2}",
                          order.OrderDate.ToString("yyyy-MM-dd")))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<Row>> LoadReceiptsAsync()
    {
        Title = "Goods/Service Receipt";
        Description = "Daftar penerimaan dari Purchase Order.";
        return await (from receipt in db.PurchaseReceipts.AsNoTracking()
                      join order0 in db.PurchaseOrders.AsNoTracking()
                          on receipt.PurchaseOrderId equals order0.Id into sourceOrders
                      from order in sourceOrders.DefaultIfEmpty()
                      join supplier in db.BusinessPartners.AsNoTracking()
                          on receipt.SupplierId equals supplier.Id
                      where receipt.Status != "Cancelled"
                      orderby receipt.ReceiptDate descending, receipt.Number
                      select new Row(
                          receipt.Id,
                          receipt.Number,
                          supplier.Name,
                          order == null ? "Langsung" : order.Number,
                          receipt.Status,
                          $"{receipt.ReceiptType} · {receipt.AcceptedAmount:N2}",
                          receipt.ReceiptDate.ToString("yyyy-MM-dd")))
            .ToListAsync();
    }

    private async Task<IReadOnlyList<Row>> LoadInvoicesAsync()
    {
        Title = "Supplier Invoice";
        Description = "Daftar invoice supplier dan hasil three-way match.";
        return await (from invoice in db.SupplierInvoices.AsNoTracking()
                      join order0 in db.PurchaseOrders.AsNoTracking()
                          on invoice.PurchaseOrderId equals order0.Id into sourceOrders
                      from order in sourceOrders.DefaultIfEmpty()
                      join supplier in db.BusinessPartners.AsNoTracking()
                          on invoice.SupplierId equals supplier.Id
                      join currency in db.Currencies.AsNoTracking()
                          on invoice.CurrencyId equals currency.Id
                      where invoice.Status != "Cancelled"
                      orderby invoice.InvoiceDate descending, invoice.Number
                      select new Row(
                          invoice.Id,
                          invoice.Number,
                          supplier.Name,
                          order == null ? "Langsung" : order.Number,
                          invoice.Status,
                          $"{currency.CurrencyCode} {invoice.TotalAmount:N2}",
                          invoice.InvoiceDate.ToString("yyyy-MM-dd")))
            .ToListAsync();
    }

    private static string Normalize(string? type) =>
        type?.Trim().ToLowerInvariant() switch
        {
            "order" => "order",
            "receipt" => "receipt",
            "invoice" => "invoice",
            _ => "request"
        };

    public sealed record Row(
        Guid Id,
        string Code,
        string Name,
        string Reference,
        string Status,
        string Amount,
        string Date);
}
