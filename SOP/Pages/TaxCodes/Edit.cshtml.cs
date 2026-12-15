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
public sealed class EditModel(
    ApplicationDbContext db,
    ITaxCodeService service,
    IPermissionChecker permissions) : PageModel
{
    public TaxCode TaxCode { get; private set; } = null!;
    public TaxRateVersion? Rate { get; private set; }
    public IReadOnlyList<AccountOption> Accounts { get; private set; } = [];
    public IReadOnlyList<string> TaxTypeOptions => TaxTypes.All;
    public IReadOnlyList<string> AppliesToOptions => TaxAppliesTo.All;
    public IReadOnlyList<string> CalculationOptions => TaxCalculationMethods.All;
    public IReadOnlyList<string> RoundingOptions => TaxRoundingLevels.All;
    public bool CanDelete { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? rateId)
    {
        if (!await permissions.HasPermissionAsync(User,
                PermissionResources.TaxCode, PermissionActions.Edit)) return Forbid();
        TaxCode = await db.TaxCodes.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted) ?? null!;
        if (TaxCode is null) return NotFound();
        Rate = rateId.HasValue
            ? await db.TaxRateVersions.AsNoTracking().SingleOrDefaultAsync(
                x => x.Id == rateId && x.TaxCodeId == id)
            : await db.TaxRateVersions.AsNoTracking()
                .Where(x => x.TaxCodeId == id && x.Status == TaxRateStatuses.Draft)
                .OrderByDescending(x => x.VersionNo).FirstOrDefaultAsync();
        Accounts = await db.FinanceAccounts.AsNoTracking()
            .Where(x => !x.IsDeleted &&
                x.Status == FinanceAccountStatuses.Active && x.IsPostable)
            .OrderBy(x => x.AccountNumber)
            .Select(x => new AccountOption(x.Id, x.AccountNumber, x.Name))
            .ToListAsync();
        CanDelete = await permissions.HasPermissionAsync(
            User, PermissionResources.TaxCode, PermissionActions.Delete);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        Guid id, long version, CancellationToken cancellationToken)
    {
        var result = await service.SoftDeleteAsync(User, id, version, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id });
        }
        TempData["Success"] = $"Tax Code {result.Code} berhasil diarsipkan.";
        return RedirectToPage("/MasterData/Index", new { type = "tax-code" });
    }
    public sealed record AccountOption(Guid Id, string Number, string Name);
}
