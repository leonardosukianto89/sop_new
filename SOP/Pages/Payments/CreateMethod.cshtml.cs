using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.Payments;

public sealed class CreateMethodModel(
    IPaymentService service,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public MethodInput Input { get; set; } = new();
    public IReadOnlyList<string> MethodTypes { get; } = PaymentMethodTypes.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.PaymentMethod,
                PermissionActions.Create))
        {
            return Forbid();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.PaymentMethod,
                PermissionActions.Create))
        {
            return Forbid();
        }
        var result = await service.CreateMethodAsync(
            new CreatePaymentMethodCommand(
                Input.ReferenceCode,
                Input.Name,
                Input.MethodType,
                Input.SupportsInbound,
                Input.SupportsOutbound,
                Input.RequiresBankAccount,
                Input.RequiresInstrument,
                Input.SupportsGateway,
                Input.ClearingDays,
                Input.InternalNote),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        TempData["Success"] = $"Payment Method {result.Code} berhasil ditambahkan.";
        return RedirectToPage(
            "/MasterData/Overview",
            new { type = "payment-method", id = result.Id });
    }

    public sealed class MethodInput
    {
        [MaxLength(50)] public string? ReferenceCode { get; set; }
        [Required, MaxLength(200)] public string Name { get; set; } = string.Empty;
        [Required, MaxLength(30)] public string MethodType { get; set; } = PaymentMethodTypes.BankTransfer;
        public bool SupportsInbound { get; set; } = true;
        public bool SupportsOutbound { get; set; } = true;
        public bool RequiresBankAccount { get; set; } = true;
        public bool RequiresInstrument { get; set; }
        public bool SupportsGateway { get; set; }
        [Range(0, 365)] public int ClearingDays { get; set; }
        [MaxLength(1000)] public string? InternalNote { get; set; }
    }
}
