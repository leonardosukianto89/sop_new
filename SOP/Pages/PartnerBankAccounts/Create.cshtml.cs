using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PartnerBankAccounts;

[Authorize]
public sealed class CreateModel(
    ApplicationDbContext db,
    IBankingService bankingService,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? ParentType { get; set; }

    [BindProperty(SupportsGet = true)]
    public Guid? ParentId { get; set; }

    [BindProperty] public AccountInput Input { get; set; } = new();
    public string GeneratedCode { get; private set; } = string.Empty;
    public IReadOnlyList<OptionItem> Partners { get; private set; } = [];
    public IReadOnlyList<OptionItem> Banks { get; private set; } = [];
    public IReadOnlyList<OptionItem> Currencies { get; private set; } = [];
    public IReadOnlyList<string> Purposes => BankAccountPurposes.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        if (ParentId.HasValue)
        {
            switch (ParentType?.Trim().ToLowerInvariant())
            {
                case "business-partner":
                    Input.BusinessPartnerId = ParentId.Value;
                    break;
                case "bank":
                    Input.BankId = ParentId.Value;
                    break;
                case "currency":
                    Input.CurrencyId = ParentId.Value;
                    break;
            }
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
        await LoadOptionsAsync();
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await bankingService.CreatePartnerBankAccountAsync(
            User,
            new CreatePartnerBankAccountCommand(
                Input.BusinessPartnerId,
                Input.ReferenceCode,
                Input.BankId,
                Input.BankBranchName,
                Input.AccountNumber,
                Input.AccountHolderName,
                Input.CurrencyId,
                Input.SwiftBic,
                Input.Purpose,
                Input.InternalNote),
            cancellationToken);
        if (!result.Mutation.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.Mutation.Error ??
                "Rekening gagal dibuat.");
            return Page();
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
            $"Rekening {result.Mutation.Code} berhasil ditambahkan.";
        return RedirectToPage(
            "/PartnerBankAccounts/Overview",
            new { id = result.Mutation.EntityId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.PartnerBankAccount,
            PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        GeneratedCode = await codeService.PeekCodeAsync(
            PermissionResources.PartnerBankAccount,
            "PBA",
            5);
        Partners = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(
                x.Id,
                x.Code,
                x.Name))
            .ToListAsync();
        Banks = await db.Banks.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CountryCode)
            .ThenBy(x => x.BankCode)
            .Select(x => new OptionItem(
                x.Id,
                x.BankCode,
                x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new OptionItem(
                x.Id,
                x.CurrencyCode,
                x.Name))
            .ToListAsync();
    }

    public sealed class AccountInput
    {
        [Required]
        public Guid BusinessPartnerId { get; set; }

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required]
        public Guid BankId { get; set; }

        [MaxLength(150)]
        public string? BankBranchName { get; set; }

        [Required(ErrorMessage = "Nomor rekening wajib diisi.")]
        [StringLength(80, MinimumLength = 4)]
        public string AccountNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama pemilik wajib diisi.")]
        [MaxLength(200)]
        public string AccountHolderName { get; set; } = string.Empty;

        [Required]
        public Guid CurrencyId { get; set; }

        [MaxLength(20)]
        public string? SwiftBic { get; set; }

        [Required]
        public string Purpose { get; set; } =
            BankAccountPurposes.Both;

        [MaxLength(2000)]
        public string? InternalNote { get; set; }
    }

    public sealed record OptionItem(
        Guid Id,
        string Code,
        string Name);
}
