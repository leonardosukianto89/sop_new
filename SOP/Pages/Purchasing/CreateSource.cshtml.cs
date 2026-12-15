using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing;

[Authorize]
public sealed class CreateSourceModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "order";
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public IReadOnlyList<SourceRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Purchasing,
                PermissionActions.Create))
        {
            return Forbid();
        }

        Type = Normalize(Type);
        Items = Type switch
        {
            "receipt" => await LoadReceiptSourcesAsync(),
            "invoice" => await LoadInvoiceSourcesAsync(),
            _ => await LoadOrderSourcesAsync()
        };
        return Page();
    }

    private async Task<IReadOnlyList<SourceRow>> LoadOrderSourcesAsync()
    {
        Title = "Tambah Purchase Order";
        Description = "Pilih Purchase Request Approved yang masih memiliki kuantitas belum di-source.";
        var rows = await (
            from request in db.PurchaseRequests.AsNoTracking()
            join branch in db.Branches.AsNoTracking() on request.BranchId equals branch.Id
            join department in db.Departments.AsNoTracking() on request.DepartmentId equals department.Id
            where (request.Status == PurchaseRequestStatuses.Approved ||
                   request.Status == PurchaseRequestStatuses.PartiallySourced) &&
                  db.PurchaseRequestLines.Any(line =>
                      line.PurchaseRequestId == request.Id &&
                      line.RequestedQuantity > line.SourcedQuantity)
            orderby request.RequiredDate, request.Number
            select new { request.Id, request.Number, Department = department.Name, Branch = branch.Name, request.Status, request.RequiredDate })
            .ToListAsync();
        return rows.Select(x => new SourceRow(
            x.Id,
            x.Number,
            x.Department,
            x.Branch,
            x.Status,
            $"Required {x.RequiredDate:dd/MM/yyyy}"))
            .ToList();
    }

    private async Task<IReadOnlyList<SourceRow>> LoadReceiptSourcesAsync()
    {
        Title = "Tambah Goods Receipt";
        Description = "Pilih Purchase Order Approved yang masih memiliki kuantitas belum diterima.";
        var rows = await (
            from order in db.PurchaseOrders.AsNoTracking()
            join supplier in db.BusinessPartners.AsNoTracking() on order.SupplierId equals supplier.Id
            join branch in db.Branches.AsNoTracking() on order.BranchId equals branch.Id
            where (order.Status == PurchaseOrderStatuses.Approved ||
                   order.Status == PurchaseOrderStatuses.PartiallyReceived) &&
                  db.PurchaseOrderLines.Any(line =>
                      line.PurchaseOrderId == order.Id &&
                      line.OrderedQuantity - line.CancelledQuantity > line.ReceivedQuantity)
            orderby order.RequiredDate, order.Number
            select new { order.Id, order.Number, Supplier = supplier.Name, Branch = branch.Name, order.Status, order.RequiredDate })
            .ToListAsync();
        return rows.Select(x => new SourceRow(
            x.Id,
            x.Number,
            x.Supplier,
            x.Branch,
            x.Status,
            $"Required {x.RequiredDate:dd/MM/yyyy}"))
            .ToList();
    }

    private async Task<IReadOnlyList<SourceRow>> LoadInvoiceSourcesAsync()
    {
        Title = "Tambah Supplier Invoice";
        Description = "Pilih Purchase Order yang sudah menerima barang/jasa dan masih memiliki kuantitas belum ditagihkan.";
        var rows = await (
            from order in db.PurchaseOrders.AsNoTracking()
            join supplier in db.BusinessPartners.AsNoTracking() on order.SupplierId equals supplier.Id
            join branch in db.Branches.AsNoTracking() on order.BranchId equals branch.Id
            where (order.Status == PurchaseOrderStatuses.Received ||
                   order.Status == PurchaseOrderStatuses.PartiallyReceived ||
                   order.Status == PurchaseOrderStatuses.PartiallyInvoiced) &&
                  db.PurchaseOrderLines.Any(line =>
                      line.PurchaseOrderId == order.Id &&
                      line.ReceivedQuantity > line.InvoicedQuantity)
            orderby order.OrderDate descending, order.Number
            select new { order.Id, order.Number, Supplier = supplier.Name, Branch = branch.Name, order.Status, order.OrderDate })
            .ToListAsync();
        return rows.Select(x => new SourceRow(
            x.Id,
            x.Number,
            x.Supplier,
            x.Branch,
            x.Status,
            $"Order {x.OrderDate:dd/MM/yyyy}"))
            .ToList();
    }

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "receipt" => "receipt",
        "invoice" => "invoice",
        _ => "order"
    };

    public sealed record SourceRow(
        Guid Id,
        string Code,
        string Name,
        string Reference,
        string Status,
        string Summary);
}
