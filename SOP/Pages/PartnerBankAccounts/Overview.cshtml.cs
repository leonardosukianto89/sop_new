using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PartnerBankAccounts;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IBankingService bankingService,
    IPermissionChecker permissionChecker,
    IFieldAccessService fieldAccessService) : PageModel
{
    [BindProperty] public long ExpectedVersion { get; set; }
    [BindProperty] public string NewAccountNumber { get; set; } = string.Empty;
    [BindProperty] public string Direction { get; set; } =
        BankAccountDirections.Payment;
    [BindProperty] public string VerificationStatus { get; set; } =
        BankAccountVerificationStatuses.Unverified;

    public AccountView Item { get; private set; } = default!;
    public IReadOnlyList<OptionItem> Banks { get; private set; } = [];
    public IReadOnlyList<OptionItem> Currencies { get; private set; } = [];
    public IReadOnlyList<string> Purposes => BankAccountPurposes.All;
    public IReadOnlyList<string> VerificationStatuses =>
        BankAccountVerificationStatuses.All;
    public bool CanEdit { get; private set; }
    public bool CanCreate { get; private set; }
    public bool CanDelete { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanUnmask { get; private set; }
    public bool CanOpenBusinessPartner { get; private set; }
    public bool CanSelectBank { get; private set; }
    public bool CanSelectCurrency { get; private set; }
    public bool CanOpenBank { get; private set; }
    public bool CanOpenCurrency { get; private set; }
    public bool IsPrimaryReceipt { get; private set; }
    public bool IsPrimaryPayment { get; private set; }
    public string? UnmaskedAccountNumber { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanViewAsync())
        {
            return Forbid();
        }
        return await LoadAsync(id)
            ? Page()
            : NotFound();
    }

    public async Task<IActionResult> OnPostUnmaskAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await CanViewAsync())
        {
            return Forbid();
        }
        var result = await bankingService.UnmaskPartnerBankAccountAsync(
            User,
            id,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id });
        }
        Response.Headers.CacheControl = "no-store, max-age=0";
        UnmaskedAccountNumber = result.AccountNumber;
        return await LoadAsync(id)
            ? Page()
            : NotFound();
    }

    public async Task<IActionResult> OnPostReplaceNumberAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result =
            await bankingService.ReplacePartnerBankAccountNumberAsync(
                User,
                new ReplacePartnerBankAccountNumberCommand(
                    id,
                    ExpectedVersion,
                    NewAccountNumber),
                cancellationToken);
        if (!result.Mutation.Succeeded)
        {
            TempData["Error"] = result.Mutation.Error;
            return RedirectToPage(new { id });
        }
        if (result.DuplicateWarnings.Count > 0)
        {
            TempData["Warning"] =
                "Nomor rekening juga ditemukan pada: " +
                string.Join(
                    ", ",
                    result.DuplicateWarnings.Select(x =>
                        $"{x.PartnerCode}/{x.AccountCode} {x.MaskedAccountNumber}"));
        }
        TempData["Success"] =
            "Nomor rekening berhasil diganti dan status verifikasi direset.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostPrimaryAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result =
            await bankingService.SetPartnerBankAccountPrimaryAsync(
                User,
                new SetPartnerBankAccountPrimaryCommand(
                    id,
                    ExpectedVersion,
                    Direction),
                cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded
                ? $"Rekening ditetapkan sebagai primary {Direction}."
                : result.Error;
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostVerifyAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await bankingService.VerifyPartnerBankAccountAsync(
            User,
            new VerifyPartnerBankAccountCommand(
                id,
                ExpectedVersion,
                VerificationStatus),
            cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded
                ? $"Status verifikasi menjadi {VerificationStatus}."
                : result.Error;
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var businessPartnerId = await db.PartnerBankAccounts.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => (Guid?)x.BusinessPartnerId)
            .SingleOrDefaultAsync(cancellationToken);
        var result =
            await bankingService.SoftDeletePartnerBankAccountAsync(
                User,
                id,
                ExpectedVersion,
                cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id });
        }
        TempData["Success"] =
            $"Rekening {result.Code} berhasil diarsipkan.";
        return RedirectToPage(
            "/MasterData/Overview",
            new
            {
                type = "business-partner",
                id = businessPartnerId
            });
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        var item = await (
            from account in db.PartnerBankAccounts.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on account.BusinessPartnerId equals partner.Id
            join bank in db.Banks.AsNoTracking()
                on account.BankId equals bank.Id
            join currency in db.Currencies.AsNoTracking()
                on account.CurrencyId equals currency.Id
            where account.Id == id && !account.IsDeleted
            select new AccountView(
                account.Id,
                account.Code,
                account.Version,
                account.BusinessPartnerId,
                partner.Code,
                partner.Name,
                account.ReferenceCode,
                account.BankId,
                bank.Code,
                bank.BankCode,
                bank.Name,
                bank.IsDeleted,
                account.BankBranchName,
                account.AccountNumberLast4,
                account.AccountHolderName,
                account.CurrencyId,
                currency.CurrencyCode,
                currency.Name,
                currency.IsDeleted,
                account.SwiftBic,
                account.Purpose,
                account.VerificationStatus,
                account.VerifiedAt,
                account.IsActive,
                account.InternalNote))
            .SingleOrDefaultAsync();
        if (item is null)
        {
            return false;
        }
        Item = item;
        ExpectedVersion = item.Version;
        VerificationStatus = item.VerificationStatus;
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.Edit);
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.Create);
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.Delete);
        CanApprove = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.Approve);
        CanOpenBusinessPartner =
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.BusinessPartner,
                PermissionActions.View);
        CanSelectBank = await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Bank,
                PermissionActions.View);
        CanOpenBank = !item.BankIsDeleted && CanSelectBank;
        CanSelectCurrency = await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Currency,
                PermissionActions.View);
        CanOpenCurrency =
            !item.CurrencyIsDeleted && CanSelectCurrency;
        var policy = await fieldAccessService.GetPolicyAsync(
            User,
            PermissionResources.PartnerBankAccount);
        CanUnmask = policy.Rules.TryGetValue(
                "accountNumber",
                out var accountNumberRule) &&
            accountNumberRule.FormVisible &&
            accountNumberRule.CanViewUnmasked;
        var directions = await db.PartnerBankAccountPrimaries.AsNoTracking()
            .Where(x => x.PartnerBankAccountId == id)
            .Select(x => x.Direction)
            .ToListAsync();
        IsPrimaryReceipt =
            directions.Contains(BankAccountDirections.Receipt);
        IsPrimaryPayment =
            directions.Contains(BankAccountDirections.Payment);
        Banks = await db.Banks.AsNoTracking()
            .Where(x =>
                x.Id == item.BankId ||
                (x.IsActive && !x.IsDeleted))
            .OrderBy(x => x.BankCode)
            .Select(x => new OptionItem(
                x.Id,
                x.BankCode,
                x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x =>
                x.Id == item.CurrencyId ||
                (x.IsActive && !x.IsDeleted))
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new OptionItem(
                x.Id,
                x.CurrencyCode,
                x.Name))
            .ToListAsync();
        return true;
    }

    private Task<bool> CanViewAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.View);

    public sealed record AccountView(
        Guid Id,
        string Code,
        long Version,
        Guid BusinessPartnerId,
        string BusinessPartnerCode,
        string BusinessPartnerName,
        string? ReferenceCode,
        Guid BankId,
        string BankInternalCode,
        string BankCode,
        string BankName,
        bool BankIsDeleted,
        string? BankBranchName,
        string AccountNumberLast4,
        string AccountHolderName,
        Guid CurrencyId,
        string CurrencyCode,
        string CurrencyName,
        bool CurrencyIsDeleted,
        string? SwiftBic,
        string Purpose,
        string VerificationStatus,
        DateTime? VerifiedAt,
        bool IsActive,
        string? InternalNote);

    public sealed record OptionItem(
        Guid Id,
        string Code,
        string Name);
}
