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
public sealed class EditLineModel(
    ApplicationDbContext db,
    IPaymentTermService paymentTermService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public LineInput Input { get; set; } = new();
    public Guid PaymentTermId { get; private set; }
    public string TermCode { get; private set; } = string.Empty;
    public bool TermIsActive { get; private set; }
    public bool CanEdit { get; private set; }
    public bool IsReadOnly => TermIsActive || !CanEdit;
    public IReadOnlyList<string> DueBases =>
        PaymentTermDueBases.All;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanViewAsync())
        {
            return Forbid();
        }
        CanEdit = await CanEditAsync();
        if (!await BindAsync(id))
        {
            return NotFound();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        var line = await db.PaymentTermLines.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == Input.Id);
        if (line is null)
        {
            return NotFound();
        }
        var result = await paymentTermService.DeleteLineAsync(
            User,
            new DeletePaymentTermLineCommand(
                Input.Id,
                Input.Version),
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }
        TempData["Success"] = "Installment berhasil dihapus.";
        return RedirectToPage(
            "/MasterData/Overview",
            new
            {
                type = "payment-term",
                id = line.PaymentTermId
            });
    }

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PaymentTerm,
            PermissionActions.Edit);

    private Task<bool> CanViewAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PaymentTerm,
            PermissionActions.View);

    private async Task<bool> BindAsync(Guid id)
    {
        var line = await db.PaymentTermLines.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (line is null)
        {
            return false;
        }
        var term = await db.PaymentTerms.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == line.PaymentTermId &&
                !x.IsDeleted);
        if (term is null)
        {
            return false;
        }
        PaymentTermId = term.Id;
        TermCode = term.Code;
        TermIsActive = term.IsActive;
        Input = new LineInput
        {
            Id = line.Id,
            Version = line.Version,
            SequenceNo = line.SequenceNo,
            Percentage = line.Percentage,
            DueBasis = line.DueBasis,
            DueDays = line.DueDays,
            DayOfMonth = line.DayOfMonth,
            Description = line.Description
        };
        return true;
    }

    public sealed class LineInput
    {
        public Guid Id { get; set; }
        public long Version { get; set; }

        [Range(1, 1000)]
        public int SequenceNo { get; set; }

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
