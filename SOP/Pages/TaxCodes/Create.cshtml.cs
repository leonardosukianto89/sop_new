using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.TaxCodes;

[Authorize]
public sealed class CreateModel(
    ApplicationDbContext db,
    ITaxCodeService service,
    IPermissionChecker permissions) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<AccountOption> Accounts { get; private set; } = [];
    public IReadOnlyList<string> TaxTypeOptions => TaxTypes.All;
    public IReadOnlyList<string> AppliesToOptions => TaxAppliesTo.All;
    public IReadOnlyList<string> CalculationMethodOptions => TaxCalculationMethods.All;
    public IReadOnlyList<string> RoundingOptions => TaxRoundingLevels.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadAccountsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!ModelState.IsValid)
        {
            await LoadAccountsAsync();
            return Page();
        }
        var result = await service.CreateAsync(User, new CreateTaxCodeCommand(
            Input.ReferenceCode, Input.GovernmentCode, Input.Name, Input.TaxType,
            Input.AppliesTo, Input.CalculationMethod, Input.RoundingLevel,
            Input.CalculationSequence, Input.IsWithholding, Input.IsRecoverable,
            Input.InputTaxAccountId, Input.OutputTaxAccountId,
            Input.PayableAccountId, Input.ReceivableAccountId, Input.InternalNote,
            Input.RatePercentage, Input.FixedAmount, Input.ValidFrom, Input.ValidTo,
            Input.TaxableBaseNumerator, Input.TaxableBaseDenominator, Input.CompoundOnPrevious),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Tax Code gagal dibuat.");
            await LoadAccountsAsync();
            return Page();
        }
        TempData["Success"] = $"Tax Code {result.Code} berhasil dibuat sebagai Draft.";
        return RedirectToPage("/TaxCodes/Overview", new { id = result.EntityId });
    }

    private Task<bool> CanCreateAsync() => permissions.HasPermissionAsync(
        User, PermissionResources.TaxCode, PermissionActions.Create);
    private async Task LoadAccountsAsync() => Accounts = await db.FinanceAccounts
        .AsNoTracking().Where(x => !x.IsDeleted &&
            x.Status == FinanceAccountStatuses.Active && x.IsPostable)
        .OrderBy(x => x.AccountNumber)
        .Select(x => new AccountOption(x.Id, x.AccountNumber, x.Name)).ToListAsync();

    public sealed record AccountOption(Guid Id, string Number, string Name);
    public sealed class InputModel
    {
        [Range(typeof(decimal), "0", "1000000")] public decimal TaxableBaseNumerator { get; set; } = 1m;
        [Range(typeof(decimal), "0.00000001", "1000000")] public decimal TaxableBaseDenominator { get; set; } = 1m;
        public bool CompoundOnPrevious { get; set; }
        [MaxLength(100)] public string? ReferenceCode { get; set; }
        [MaxLength(50)] public string? GovernmentCode { get; set; }
        [Required, MaxLength(150)] public string Name { get; set; } = string.Empty;
        [Required] public string TaxType { get; set; } = TaxTypes.Ppn;
        [Required] public string AppliesTo { get; set; } = TaxAppliesTo.Both;
        [Required] public string CalculationMethod { get; set; } = TaxCalculationMethods.Percentage;
        [Required] public string RoundingLevel { get; set; } = TaxRoundingLevels.Line;
        [Range(1, 1000)] public int CalculationSequence { get; set; } = 1;
        public bool IsWithholding { get; set; }
        public bool IsRecoverable { get; set; }
        public Guid? InputTaxAccountId { get; set; }
        public Guid? OutputTaxAccountId { get; set; }
        public Guid? PayableAccountId { get; set; }
        public Guid? ReceivableAccountId { get; set; }
        [MaxLength(2000)] public string? InternalNote { get; set; }
        public decimal? RatePercentage { get; set; } = 11m;
        public decimal? FixedAmount { get; set; }
        public DateOnly ValidFrom { get; set; } = new(DateTime.UtcNow.Year, 1, 1);
        public DateOnly ValidTo { get; set; } = new(9999, 12, 31);
    }
}
