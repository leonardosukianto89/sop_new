using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.SupplierRefunds;

public sealed class CreateModel(
    ApplicationDbContext db, ISupplierRefundService service, IPermissionChecker permissions) : PageModel
{
    [BindProperty] public RefundInput Input { get; set; } = new();
    public SupplierRefundSource? Source { get; private set; }
    public IReadOnlyList<SupplierRefundSource> Sources { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid? receiptLineId, CancellationToken token)
    {
        if (!await CanCreateAsync()) return Forbid();

        Sources = await service.GetSourcesAsync(User, receiptLineId: receiptLineId, token: token);
        if (!receiptLineId.HasValue) return Page();

        Source = Sources.SingleOrDefault();
        if (Source is null) return NotFound();
        var today = await BusinessDateClock.CompanyTodayAsync(db, token);
        Input = new RefundInput
        {
            RequestId = Guid.NewGuid(), ReceiptLineId = Source.ReceiptLineId, Quantity = Source.EligibleQuantity,
            Date = today < Source.ReceiptDate ? Source.ReceiptDate : today
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(new CreateSupplierRefundCommand(
                Input.RequestId, Input.ReceiptLineId, Input.Date, Input.Quantity,
                Input.NewUnitPrice!.Value, Input.ReferenceNumber, Input.Note), User, token);
            if (result.Succeeded) return RedirectToPage("Overview", new { id = result.Id });
            ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        }

        Sources = await service.GetSourcesAsync(User, receiptLineId: Input.ReceiptLineId, token: token);
        Source = Sources.SingleOrDefault();
        return Page();
    }

    private async Task<bool> CanCreateAsync() =>
        await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.View) &&
        await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Create);

    public sealed class RefundInput
    {
        public Guid RequestId { get; set; }
        public Guid ReceiptLineId { get; set; }
        public DateOnly Date { get; set; }
        public decimal Quantity { get; set; }
        [Required] public decimal? NewUnitPrice { get; set; }
        [StringLength(100)] public string? ReferenceNumber { get; set; }
        [StringLength(500)] public string? Note { get; set; }
    }
}
