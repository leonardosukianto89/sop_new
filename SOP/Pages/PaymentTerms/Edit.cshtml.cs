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
public sealed class EditModel(
    ApplicationDbContext db,
    IPaymentTermService paymentTermService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public PaymentTermInput Input { get; set; } = new();
    public bool CanDelete { get; private set; }
    public IReadOnlyList<PaymentTermLine> Lines { get; private set; } = [];
    public int LineCount => Lines.Count;
    public decimal TotalPercentage =>
        Lines.Sum(x => x.Percentage);
    public IReadOnlyList<string> AppliesToOptions =>
        PaymentTermAppliesTo.All;
    public IReadOnlyList<string> BusinessDayAdjustments =>
        PaymentTermBusinessDayAdjustments.All;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        var term = await db.PaymentTerms.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == id &&
                !x.IsDeleted);
        if (term is null)
        {
            return NotFound();
        }
        await BindAsync(term);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        CancellationToken cancellationToken)
    {
        var result = await paymentTermService.SoftDeleteAsync(
            User,
            Input.Id,
            Input.Version,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }
        TempData["Success"] =
            $"Payment Term {result.Code} berhasil diarsipkan.";
        return RedirectToPage(
            "/MasterData/Index",
            new { type = "payment-term" });
    }

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PaymentTerm,
            PermissionActions.Edit);

    private async Task BindAsync(PaymentTerm term)
    {
        Input = new PaymentTermInput
        {
            Id = term.Id,
            Code = term.Code,
            Version = term.Version,
            ReferenceCode = term.ReferenceCode,
            Name = term.Name,
            AppliesTo = term.AppliesTo,
            BusinessDayAdjustment =
                term.BusinessDayAdjustment,
            Description = term.Description,
            IsActive = term.IsActive,
            InternalNote = term.InternalNote
        };
        Lines = await db.PaymentTermLines.AsNoTracking()
            .Where(x => x.PaymentTermId == term.Id)
            .OrderBy(x => x.SequenceNo)
            .ToListAsync();
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PaymentTerm,
            PermissionActions.Delete);
    }

    public sealed class PaymentTermInput
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public long Version { get; set; }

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
        public bool IsActive { get; set; }

        [MaxLength(2000)]
        public string? InternalNote { get; set; }
    }
}
