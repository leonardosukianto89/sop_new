using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Standalone;

public sealed class OverviewModel(ApplicationDbContext db, IPermissionChecker permissions, ISupplierRefundService refunds) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } = "issue";
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public Guid RequestId { get; set; } = Guid.NewGuid();
    [BindProperty] public Guid TargetId { get; set; }
    [BindProperty] public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    [BindProperty] public decimal Amount { get; set; }
    public string Title => StandaloneTransactionService.Title(Kind);
    public string Number { get; private set; } = "";
    public string Partner { get; private set; } = "";
    public string Status { get; private set; } = "";
    public DateOnly DocumentDate { get; private set; }
    public decimal Total { get; private set; }
    public decimal Remaining { get; private set; }
    public bool CanApply { get; private set; }
    public List<Row> Rows { get; private set; } = [];
    public IReadOnlyList<DeliveryReference> Deliveries { get; private set; } = [];
    public List<SelectListItem> Targets { get; private set; } = [];
    public sealed record Row(string Product, string Reference, decimal Quantity, decimal Price, decimal Amount, string Serials);
    public sealed record DeliveryReference(Guid Id, string Number);
    public async Task<IActionResult> OnGetAsync() {
        if (Kind is "invoice" or "receipt") return RedirectToPage("/Purchasing/Overview", new { type = Kind, id = Id });
        if (Kind is "customer-return" or "supplier-return") return RedirectToPage("/Returns/Overview", new { id = Id });
        return await LoadAsync() ? Page() : NotFound();
    }
    public async Task<IActionResult> OnPostApplyAsync() {
        if (Kind != "refund") return BadRequest();
        if (ModelState.IsValid) {
            var result = await refunds.ApplyAsync(new(RequestId, Id, TargetId, Date, Amount), User);
            if (result.Succeeded) return RedirectToPage(new { kind = Kind, id = Id });
            foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
        }
        return await LoadAsync() ? Page() : NotFound();
    }
    private async Task<bool> LoadAsync() {
        if (Kind is not ("issue" or "refund") || !await permissions.HasPermissionAsync(User, StandaloneTransactionService.Resource(Kind), PermissionActions.View)) return false;
        if (Kind == "issue") {
            var header = await (from doc in db.SalesGoodsIssues.AsNoTracking() join partner in db.BusinessPartners on doc.CustomerId equals partner.Id where doc.Id == Id select new { doc, partner.Name }).SingleOrDefaultAsync();
            if (header is null) return false;
            Number = header.doc.Number; Partner = header.Name; Status = header.doc.Status; DocumentDate = header.doc.IssueDate;
            Deliveries = await (from link in db.OrderDeliveryGoodsIssues.AsNoTracking()
                                join delivery in db.OrderDeliveries.AsNoTracking() on link.OrderDeliveryId equals delivery.Id
                                where link.SalesGoodsIssueId == Id
                                orderby delivery.Number
                                select new DeliveryReference(delivery.Id, delivery.Number)).ToListAsync();
            var lines = await (from line in db.SalesGoodsIssueLines.AsNoTracking() join product in db.Products on line.ProductId equals product.Id where line.SalesGoodsIssueId == Id select new { line, product.Name }).ToListAsync();
            foreach (var x in lines) {
                var serials = await (from sale in db.StockUnitSales join unit in db.StockLotSerials on sale.StockLotSerialId equals unit.Id where sale.SalesGoodsIssueLineId == x.line.Id select unit.Number).ToListAsync();
                Rows.Add(new(x.Name, x.line.Uom, x.line.Quantity, 0, 0, string.Join(", ", serials)));
            }
        } else {
            var header = await (from doc in db.SupplierRefunds.AsNoTracking() join partner in db.BusinessPartners on doc.SupplierId equals partner.Id where doc.Id == Id select new { doc, partner.Name }).SingleOrDefaultAsync();
            if (header is null) return false;
            Number = header.doc.Number; Partner = header.Name; Status = "Klaim"; DocumentDate = header.doc.RefundDate; Total = header.doc.TotalAmount;
            Remaining = Total - await db.SupplierRefundOffsets.Where(x => x.SupplierRefundId == Id).SumAsync(x => x.Amount);
            Rows = await (from line in db.SupplierRefundLines.AsNoTracking() join source in db.SupplierInvoiceLines on line.SupplierInvoiceLineId equals source.Id
                join invoice in db.SupplierInvoices on source.SupplierInvoiceId equals invoice.Id join product in db.Products on source.ProductId equals product.Id
                where line.SupplierRefundId == Id select new Row(product.Name, invoice.Number + " / " + invoice.SupplierInvoiceNumber, line.Quantity, line.OriginalUnitPrice - line.NewUnitPrice, line.Amount, "")).ToListAsync();
            CanApply = Remaining > 0 && await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Post) &&
                await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.Payment, PermissionActions.Post, header.doc.BranchId);
            if (CanApply) {
                using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Post);
                Targets = await (from item in db.OpenItems.AsNoTracking() join invoice in db.SupplierInvoices on item.Id equals invoice.OpenItemId
                    where item.BusinessPartnerId == header.doc.SupplierId && item.CurrencyId == header.doc.CurrencyId && item.BranchId == header.doc.BranchId &&
                        item.CompanyId == header.doc.CompanyId && (invoice.Status == "Approved" || invoice.Status == "Posted") && item.OriginalAmount > item.SettledAmount
                    select new SelectListItem(invoice.Number + " / " + invoice.SupplierInvoiceNumber + " · sisa " + (item.OriginalAmount - item.SettledAmount), item.Id.ToString())).ToListAsync();
            }
        }
        return true;
    }
}
