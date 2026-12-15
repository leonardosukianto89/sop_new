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
public sealed class OverviewModel(
    ApplicationDbContext db,
    ITaxCodeService service,
    IPermissionChecker permissions) : PageModel
{
    public TaxCode TaxCode { get; private set; } = null!;
    public IReadOnlyList<RateRow> Rates { get; private set; } = [];
    public IReadOnlyList<AccountLink> Accounts { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanCreateRate { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanReject { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissions.HasPermissionAsync(User,
                PermissionResources.TaxCode, PermissionActions.View)) return Forbid();
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostCreateRateAsync(
        Guid id, long expectedTaxCodeVersion, decimal? ratePercentage,
        decimal? fixedAmount, DateOnly validFrom, DateOnly validTo,
        CancellationToken cancellationToken, decimal taxableBaseNumerator = 1m, decimal taxableBaseDenominator = 1m, bool compoundOnPrevious = false)
    {
        var result = await service.CreateRateVersionAsync(User,
            new CreateTaxRateVersionCommand(id, expectedTaxCodeVersion,
                ratePercentage, fixedAmount, validFrom, validTo, taxableBaseNumerator, taxableBaseDenominator, compoundOnPrevious), cancellationToken);
        SetResult(result, "Draft rate baru berhasil dibuat.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostSubmitAsync(
        Guid id, Guid rateId, long version, CancellationToken cancellationToken)
    {
        var result = await service.SubmitRateAsync(
            User, rateId, version, cancellationToken);
        SetResult(result, "Tax Rate dikirim untuk approval.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostApproveAsync(
        Guid id, Guid rateId, long version, CancellationToken cancellationToken)
    {
        var result = await service.ApproveRateAsync(
            User, rateId, version, cancellationToken);
        SetResult(result, "Tax Rate disetujui dan Published.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRejectAsync(
        Guid id, Guid rateId, long version, string reason,
        CancellationToken cancellationToken)
    {
        var result = await service.RejectRateAsync(
            User, rateId, version, reason, cancellationToken);
        SetResult(result, "Tax Rate ditolak.");
        return RedirectToPage(new { id });
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        TaxCode = await db.TaxCodes.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted) ?? null!;
        if (TaxCode is null) return false;
        Rates = await db.TaxRateVersions.AsNoTracking()
            .Where(x => x.TaxCodeId == id)
            .OrderByDescending(x => x.VersionNo)
            .Select(x => new RateRow(x.Id, x.VersionNo, x.RatePercentage,
                x.FixedAmount, x.ValidFrom, x.ValidTo, x.Status, x.Version,
                x.SubmittedAt, x.PublishedAt, x.RejectionReason, x.TaxableBaseNumerator, x.TaxableBaseDenominator, x.CompoundOnPrevious))
            .ToListAsync();
        var mappings = new[]
        {
            ("Input Tax Account", TaxCode.InputTaxAccountId),
            ("Output Tax Account", TaxCode.OutputTaxAccountId),
            ("Payable Account", TaxCode.PayableAccountId),
            ("Receivable Account", TaxCode.ReceivableAccountId)
        };
        var ids = mappings.Where(x => x.Item2.HasValue)
            .Select(x => x.Item2!.Value).Distinct().ToArray();
        var accountRows = await db.FinanceAccounts.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);
        Accounts = mappings.Where(x => x.Item2.HasValue &&
                accountRows.ContainsKey(x.Item2.Value))
            .Select(x =>
            {
                var account = accountRows[x.Item2!.Value];
                return new AccountLink(x.Item1, account.Id,
                    account.AccountNumber, account.Name);
            }).ToList();
        CanEdit = await CanAsync(PermissionActions.Edit);
        CanCreateRate = CanEdit && !Rates.Any(x =>
            x.Status is TaxRateStatuses.Draft or TaxRateStatuses.PendingApproval);
        CanSubmit = await CanAsync(PermissionActions.Submit);
        CanApprove = await CanAsync(PermissionActions.Approve);
        CanReject = await CanAsync(PermissionActions.Reject);
        return true;
    }

    private Task<bool> CanAsync(string action) => permissions.HasPermissionAsync(
        User, PermissionResources.TaxCode, action);
    private void SetResult(MasterMutationResult result, string success)
    {
        if (result.Succeeded) TempData["Success"] = success;
        else TempData["Error"] = result.Error;
    }
    public sealed record RateRow(Guid Id, int VersionNo,
        decimal? RatePercentage, decimal? FixedAmount, DateOnly ValidFrom,
        DateOnly ValidTo, string Status, long Version, DateTime? SubmittedAt,
        DateTime? PublishedAt, string? RejectionReason, decimal TaxableBaseNumerator, decimal TaxableBaseDenominator, bool CompoundOnPrevious);
    public sealed record AccountLink(string Label, Guid Id, string Number, string Name);
}
