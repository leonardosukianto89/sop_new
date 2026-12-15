using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.Payments;

public sealed class AddAllocationModel(
    ApplicationDbContext db,
    IPaymentService paymentService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PaymentId { get; set; }
    [BindProperty] public long BaseVersion { get; set; }
    [BindProperty] public AllocationInput Input { get; set; } = new();
    public string PaymentNumber { get; private set; } = string.Empty;
    public string PaymentSummary { get; private set; } = string.Empty;
    public IReadOnlyList<OpenItemOption> OpenItems { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        return await LoadAsync() ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadAsync())
        {
            return NotFound();
        }
        var result = await paymentService.AddAllocationAsync(
            new AddPaymentAllocationCommand(
                PaymentId,
                Input.OpenItemId,
                Input.Amount,
                Input.DiscountAmount,
                Input.WriteOffAmount,
                Input.RealizedFxGainLoss,
                Input.ExchangeRateSnapshot,
                Input.Note, Input.FeeAmount, BaseVersion, Input.SequenceReference, Input.MethodReference, Input.ReferenceNumber),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        TempData["Success"] = $"Allocation berhasil ditambahkan ke Payment {result.Number}.";
        return RedirectToPage(
            "/Payments/Overview",
            null,
            new { type = "payment", id = PaymentId },
            "relation-allocation");
    }

    private async Task<bool> LoadAsync()
    {
        var payment = await PaymentRecordAccess.FindAsync(db, User, PaymentId, PermissionActions.Edit);
        if (payment is null || payment.Status != PaymentStatuses.Draft)
        {
            return false;
        }
        if (BaseVersion == 0) BaseVersion = payment.Version;
        PaymentNumber = payment.Number;
        PaymentSummary =
            $"{payment.Direction} \u00B7 Amount {payment.Amount:N2} \u00B7 Applied {payment.AppliedAmount:N2}";
        if (Input.ExchangeRateSnapshot <= 0m)
        {
            Input.ExchangeRateSnapshot = payment.ExchangeRateSnapshot;
        }

        var allocated = await (
            from allocation in db.PaymentAllocations.AsNoTracking()
            join otherPayment in db.Payments.AsNoTracking()
                on allocation.PaymentId equals otherPayment.Id
            where otherPayment.Status == PaymentStatuses.Draft || otherPayment.Status == PaymentStatuses.PendingApproval ||
                otherPayment.Status == PaymentStatuses.Approved &&
                    (db.OpenItemSettlementEvents.Where(e => e.SourceType == "Payment" && e.SourceId == otherPayment.Id).Sum(e => (decimal?)e.Amount) ?? 0m) == 0m
            group allocation by allocation.OpenItemId into g
            select new
            {
                OpenItemId = g.Key,
                Amount = g.Sum(x =>
                    x.Amount +
                    x.DiscountAmount +
                    x.WriteOffAmount)
            }).ToDictionaryAsync(x => x.OpenItemId, x => x.Amount);

        var candidates = await db.OpenItems.AsNoTracking()
            .Where(x =>
                x.BranchId == payment.BranchId &&
                x.BusinessPartnerId == payment.BusinessPartnerId &&
                x.CurrencyId == payment.CurrencyId &&
                x.Status != OpenItemStatuses.Cancelled &&
                x.Status != OpenItemStatuses.Settled)
            .OrderBy(x => x.DueDate)
            .ThenBy(x => x.Number)
            .ToListAsync();
        OpenItems = candidates
            .Select(x =>
            {
                var remaining = x.OriginalAmount -
                    x.SettledAmount -
                    (allocated.TryGetValue(x.Id, out var value)
                        ? value
                        : 0m);
                return new { Item = x, Remaining = remaining };
            })
            .Where(x =>
                x.Remaining > 0m &&
                DirectionSupportsOpenItem(
                    payment,
                    x.Item.ItemType))
            .Select(x => new OpenItemOption(
                x.Item.Id,
                x.Item.Number,
                x.Item.SourceNumber,
                x.Item.ItemType,
                x.Remaining))
            .ToList();
        return true;
    }

    private static bool DirectionSupportsOpenItem(
        Payment payment,
        string openItemType) =>
        payment.Direction switch
        {
            PaymentDirections.Inbound =>
                openItemType == OpenItemTypes.Receivable,
            PaymentDirections.Outbound =>
                openItemType == OpenItemTypes.Payable,
            PaymentDirections.Refund =>
                payment.BalanceSide == "Customer" ? openItemType is OpenItemTypes.CustomerAdvance or OpenItemTypes.CreditNote : payment.BalanceSide == "Supplier" && openItemType is OpenItemTypes.SupplierAdvance or OpenItemTypes.DebitNote,
            PaymentDirections.Advance => false,
            _ => false
        };

    private Task<bool> CanEditAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Payment,
            PermissionActions.Edit);

    public sealed class AllocationInput
    {
        public Guid OpenItemId { get; set; }
        [Range(typeof(decimal), "0.01", "999999999999999")]
        public decimal Amount { get; set; }
        public decimal FeeAmount { get; set; }
        public string? SequenceReference { get; set; }
        public string? MethodReference { get; set; }
        public string? ReferenceNumber { get; set; }
        [Range(typeof(decimal), "0", "999999999999999")]
        public decimal DiscountAmount { get; set; }
        [Range(typeof(decimal), "0", "999999999999999")]
        public decimal WriteOffAmount { get; set; }
        public decimal RealizedFxGainLoss { get; set; }
        [Range(typeof(decimal), "0.000000000001", "999999999999999")]
        public decimal ExchangeRateSnapshot { get; set; } = 1m;
        [MaxLength(500)] public string? Note { get; set; }
    }

    public sealed record OpenItemOption(
        Guid Id,
        string Number,
        string SourceNumber,
        string ItemType,
        decimal Remaining);
}
