using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.MasterData;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PaymentTerms;

[Authorize]
public sealed class CreateModel(
    IPaymentTermService paymentTermService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public PaymentTermInput Input { get; set; } = new();
    public IReadOnlyList<string> AppliesToOptions =>
        PaymentTermAppliesTo.All;
    public IReadOnlyList<string> BusinessDayAdjustments =>
        PaymentTermBusinessDayAdjustments.All;
    public IReadOnlyList<string> DueBases =>
        PaymentTermDueBases.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return Page();
        }
        var result = await paymentTermService.CreateAsync(
            User,
            new CreatePaymentTermCommand(
                Input.ReferenceCode,
                Input.Name,
                Input.AppliesTo,
                Input.BusinessDayAdjustment,
                Input.Description,
                Input.InternalNote,
                Input.InitialDueBasis,
                Input.InitialDueDays,
                Input.InitialDayOfMonth,
                Input.InitialLineDescription),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.Error ?? "Payment Term gagal dibuat.");
            return Page();
        }

        TempData["Success"] =
            $"Payment Term {result.Code} berhasil dibuat.";
        return RedirectToPage(
            "/MasterData/Overview",
            new
            {
                type = "payment-term",
                id = result.EntityId
            });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PaymentTerm,
            PermissionActions.Create);

    public sealed class PaymentTermInput
    {
        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string AppliesTo { get; set; } =
            PaymentTermAppliesTo.Both;

        [Required]
        public string BusinessDayAdjustment { get; set; } =
            PaymentTermBusinessDayAdjustments.NextBusinessDay;

        [MaxLength(2000)]
        public string? Description { get; set; }

        [MaxLength(2000)]
        public string? InternalNote { get; set; }

        [Required]
        public string InitialDueBasis { get; set; } =
            PaymentTermDueBases.InvoiceDate;

        [Range(0, 3650)]
        public int InitialDueDays { get; set; } = 30;

        [Range(1, 31)]
        public int? InitialDayOfMonth { get; set; }

        [MaxLength(255)]
        public string? InitialLineDescription { get; set; } =
            "Pelunasan";
    }
}
