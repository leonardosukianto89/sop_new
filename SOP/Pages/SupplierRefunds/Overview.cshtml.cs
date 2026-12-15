using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.SupplierRefunds;

public sealed class OverviewModel(
    ApplicationDbContext db, ISupplierRefundService service, IPermissionChecker permissions) : PageModel
{
    [BindProperty] public OffsetInput Input { get; set; } = new();
    public RefundDetails Details { get; private set; } = null!;
    public decimal Remaining { get; private set; }
    public bool CanApply { get; private set; }
    public IReadOnlyList<InvoiceOption> Invoices { get; private set; } = [];
    public IReadOnlyList<OffsetRow> Offsets { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken token)
    {
        if (!await CanViewAsync()) return Forbid();
        if (await db.SupplierRefunds.AnyAsync(x => x.Id == id && x.PurchaseReceiptLineId == null, token)) return RedirectToPage("/Standalone/Overview", new { kind = "refund", id });
        if (!await LoadAsync(id, token)) return NotFound();
        if (CanApply)
        {
            var today = await BusinessDateClock.CompanyTodayAsync(db, token);
            Input = new OffsetInput
            {
                RequestId = Guid.NewGuid(), Amount = Remaining,
                Date = today < Details.Refund.RefundDate ? Details.Refund.RefundDate : today
            };
        }
        return Page();
    }

    public async Task<IActionResult> OnPostApplyAsync(Guid id, CancellationToken token)
    {
        if (!await CanViewAsync() ||
            !await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Post))
            return Forbid();

        if (ModelState.IsValid)
        {
            var result = await service.ApplyAsync(new ApplySupplierRefundCommand(
                Input.RequestId, id, Input.TargetOpenItemId, Input.Date, Input.Amount), User, token);
            if (result.Succeeded) return RedirectToPage(new { id });
            ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        }
        return await LoadAsync(id, token) ? Page() : NotFound();
    }

    private Task<bool> CanViewAsync() =>
        permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.View);

    private async Task<bool> LoadAsync(Guid id, CancellationToken token)
    {
        var details = await (
            from refund in db.SupplierRefunds.AsNoTracking()
            join line in db.PurchaseReceiptLines.AsNoTracking() on refund.PurchaseReceiptLineId equals line.Id
            join receipt in db.PurchaseReceipts.AsNoTracking() on line.PurchaseReceiptId equals receipt.Id
            join supplier in db.BusinessPartners.AsNoTracking() on receipt.SupplierId equals supplier.Id
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            join currency in db.Currencies.AsNoTracking() on receipt.CurrencyId equals currency.Id
            where refund.Id == id
            select new RefundDetails(refund, receipt.Id, receipt.Number, receipt.SupplierId,
                supplier.Code + " · " + supplier.Name, product.Id, product.Code + " · " + product.Name,
                receipt.CurrencyId, currency.CurrencyCode, line.Uom)
            ).SingleOrDefaultAsync(token);
        if (details is null) return false;
        Details = details;

        var offsets = db.SupplierRefundOffsets.AsNoTracking().Where(x => x.SupplierRefundId == id);
        Remaining = details.Refund.TotalAmount - await offsets.SumAsync(x => x.Amount, token);
        if (await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.View))
        {
            Offsets = await (
                from offset in offsets
                join item in db.OpenItems.AsNoTracking() on offset.TargetOpenItemId equals item.Id
                orderby offset.OffsetDate descending, offset.CreatedAt descending
                select new OffsetRow(item.SourceId, item.SourceNumber, offset.OffsetDate, offset.Amount)
                ).ToListAsync(token);
        }

        CanApply = Remaining > 0 &&
            await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Post) &&
            details.Refund.BranchId.HasValue &&
            await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.Payment, PermissionActions.Post, details.Refund.BranchId, token: token);
        if (!CanApply) return true;

        using var scope = new RecordCommandScope(db, PermissionResources.Payment, PermissionActions.Post);
        Invoices = await (
            from item in db.OpenItems.AsNoTracking()
            join invoice in db.SupplierInvoices.AsNoTracking() on item.Id equals invoice.OpenItemId
            where item.ItemType == OpenItemTypes.Payable && item.BusinessPartnerId == details.SupplierId &&
                item.BranchId == details.Refund.BranchId && item.CompanyId == details.Refund.CompanyId &&
                invoice.BranchId == details.Refund.BranchId && invoice.CompanyId == details.Refund.CompanyId &&
                item.CurrencyId == details.CurrencyId &&
                item.SourceType == "SupplierInvoice" && item.SourceId == invoice.Id &&
                (invoice.Status == SupplierInvoiceStatuses.Approved || invoice.Status == SupplierInvoiceStatuses.Posted) &&
                (item.Status == OpenItemStatuses.Open || item.Status == OpenItemStatuses.PartiallySettled) &&
                item.OriginalAmount > item.SettledAmount
            orderby item.DueDate, invoice.Number
            select new InvoiceOption(item.Id, invoice.Number, invoice.SupplierInvoiceNumber, item.OriginalAmount - item.SettledAmount)
            ).ToListAsync(token);
        return true;
    }

    public sealed class OffsetInput
    {
        public Guid RequestId { get; set; }
        public Guid TargetOpenItemId { get; set; }
        public DateOnly Date { get; set; }
        public decimal Amount { get; set; }
    }

    public sealed record RefundDetails(SupplierRefund Refund, Guid ReceiptId, string ReceiptNumber,
        Guid SupplierId, string Supplier, Guid ProductId, string Product, Guid CurrencyId, string Currency, string Uom);
    public sealed record InvoiceOption(Guid Id, string Number, string SupplierNumber, decimal Outstanding);
    public sealed record OffsetRow(Guid? InvoiceId, string InvoiceNumber, DateOnly Date, decimal Amount);
}
