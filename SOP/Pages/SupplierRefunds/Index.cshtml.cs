using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.SupplierRefunds;

public sealed class IndexModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    public bool CanCreate { get; private set; }
    public IReadOnlyList<RefundRow> Refunds { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.View))
            return Forbid();

        CanCreate = await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Create);
        Refunds = await (
            from refund in db.SupplierRefunds.AsNoTracking()
            join line in db.PurchaseReceiptLines.AsNoTracking() on refund.PurchaseReceiptLineId equals line.Id
            join receipt in db.PurchaseReceipts.AsNoTracking() on line.PurchaseReceiptId equals receipt.Id
            join supplier in db.BusinessPartners.AsNoTracking() on receipt.SupplierId equals supplier.Id
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            join currency in db.Currencies.AsNoTracking() on receipt.CurrencyId equals currency.Id
            orderby refund.RefundDate descending, refund.Number descending
            select new RefundRow(refund.Id, refund.Number, refund.RefundDate,
                supplier.Code + " · " + supplier.Name, product.Code + " · " + product.Name,
                refund.TotalAmount, refund.TotalAmount - db.SupplierRefundOffsets
                    .Where(x => x.SupplierRefundId == refund.Id).Sum(x => x.Amount), currency.CurrencyCode)
            ).ToListAsync(token);
        var direct = await (from refund in db.SupplierRefunds.AsNoTracking()
            join supplier in db.BusinessPartners on refund.SupplierId equals supplier.Id
            join currency in db.Currencies on refund.CurrencyId equals currency.Id
            where refund.PurchaseReceiptLineId == null
            select new RefundRow(refund.Id, refund.Number, refund.RefundDate, supplier.Name, "Koreksi invoice",
                refund.TotalAmount, refund.TotalAmount - db.SupplierRefundOffsets.Where(x => x.SupplierRefundId == refund.Id).Sum(x => x.Amount), currency.CurrencyCode)).ToListAsync(token);
        Refunds = Refunds.Concat(direct).OrderByDescending(x => x.Date).ThenByDescending(x => x.Number).ToList();
        return Page();
    }

    public sealed record RefundRow(
        Guid Id, string Number, DateOnly Date, string Supplier, string Product, decimal Total, decimal Remaining, string Currency);
}
