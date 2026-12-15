using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PaymentTerms;

[Authorize]
public sealed class CreateLineModel(
    ApplicationDbContext db,
    IPaymentTermService paymentTermService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public LineInput Input { get; set; } = new();
    public string TermCode { get; private set; } = string.Empty;
    public IReadOnlyList<string> DueBases =>
        PaymentTermDueBases.All;

    public async Task<IActionResult> OnGetAsync(
        Guid parentId,
        string? parentType)
    {
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        if (!string.Equals(
                parentType,
                "payment-term",
                StringComparison.OrdinalIgnoreCase))
        {
            return NotFound();
        }
        var term = await LoadTermAsync(parentId);
        if (term is null)
        {
            return NotFound();
        }
        if (term.IsActive)
        {
            TempData["Error"] =
                "Nonaktifkan Payment Term sebelum menambah installment.";
            return RedirectToPage(
                "/PaymentTerms/Edit",
                new { id = term.Id });
        }
        TermCode = term.Code;
        Input.PaymentTermId = term.Id;
        Input.ExpectedPaymentTermVersion = term.Version;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        var term = await LoadTermAsync(Input.PaymentTermId);
        if (term is null)
        {
            return NotFound();
        }
        TermCode = term.Code;
        if (!ModelState.IsValid)
        {
            return Page();
        }
        var result = await paymentTermService.CreateLineAsync(
            User,
            new CreatePaymentTermLineCommand(
                Input.PaymentTermId,
                Input.ExpectedPaymentTermVersion,
                Input.Percentage,
                Input.DueBasis,
                Input.DueDays,
                Input.DayOfMonth,
                Input.Description),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.Error ?? "Installment gagal dibuat.");
            Input.ExpectedPaymentTermVersion = term.Version;
            return Page();
        }
        TempData["Success"] =
            $"{result.Code} berhasil ditambahkan.";
        return RedirectToPage(
            "/MasterData/Overview",
            new
            {
                type = "payment-term",
                id = term.Id
            });
    }

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PaymentTerm,
            PermissionActions.Edit);

    private Task<PaymentTerm?> LoadTermAsync(Guid id) =>
        db.PaymentTerms.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == id &&
                 !x.IsDeleted);

    public sealed class LineInput
    {
        public Guid PaymentTermId { get; set; }
        public long ExpectedPaymentTermVersion { get; set; }

        [Range(typeof(decimal), "0.0001", "100")]
        public decimal Percentage { get; set; }

        [Required]
        public string DueBasis { get; set; } =
            PaymentTermDueBases.InvoiceDate;

        [Range(0, 3650)]
        public int DueDays { get; set; }

        [Range(1, 31)]
        public int? DayOfMonth { get; set; }

        [MaxLength(255)]
        public string? Description { get; set; }
    }
}
