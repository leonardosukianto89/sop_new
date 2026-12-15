using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Banks;

[Authorize]
public sealed class EditModel(
    ApplicationDbContext db,
    IBankingService bankingService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public BankInput Input { get; set; } = new();
    [BindProperty] public Guid MergeTargetBankId { get; set; }
    public string Code { get; private set; } = string.Empty;
    public bool CanDelete { get; private set; }
    public IReadOnlyList<BankOption> MergeTargets { get; private set; } = [];
    public IReadOnlyList<string> BankTypes => SOPMODEL.Entities.MasterData.BankTypes.All;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanEditAsync())
        {
            return Forbid();
        }
        var bank = await db.Banks.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (bank is null)
        {
            return NotFound();
        }
        await BindAsync(bank);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        CancellationToken cancellationToken)
    {
        var result = await bankingService.SoftDeleteBankAsync(
            User,
            Input.Id,
            Input.Version,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }
        TempData["Success"] = $"Bank {result.Code} berhasil diarsipkan.";
        return RedirectToPage(
            "/MasterData/Index",
            new { type = "bank" });
    }

    public async Task<IActionResult> OnPostMergeAsync(
        CancellationToken cancellationToken)
    {
        var result = await bankingService.MergeBankAsync(
            User,
            new MergeBankCommand(
                Input.Id,
                MergeTargetBankId,
                Input.Version),
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }
        TempData["Success"] =
            $"{result.Code} berhasil di-merge ke Bank target.";
        return RedirectToPage(
            "/MasterData/Overview",
            new { type = "bank", id = MergeTargetBankId });
    }

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Bank,
            PermissionActions.Edit);

    private async Task BindAsync(Bank bank)
    {
        Code = bank.Code;
        Input = new BankInput
        {
            Id = bank.Id,
            Version = bank.Version,
            ReferenceCode = bank.ReferenceCode,
            BankCode = bank.BankCode,
            Name = bank.Name,
            ShortName = bank.ShortName,
            BankType = bank.BankType,
            CountryCode = bank.CountryCode,
            SwiftBic = bank.SwiftBic,
            Website = bank.Website,
            IsActive = bank.IsActive,
            InternalNote = bank.InternalNote
        };
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Bank,
            PermissionActions.Delete);
        MergeTargets = CanDelete
            ? await db.Banks.AsNoTracking()
                .Where(x =>
                    x.Id != bank.Id &&
                    x.IsActive &&
                    !x.IsDeleted)
                .OrderBy(x => x.Code)
                .Select(x => new BankOption(
                    x.Id,
                    x.Code,
                    x.BankCode,
                    x.Name))
                .ToListAsync()
            : [];
    }

    public sealed class BankInput
    {
        public Guid Id { get; set; }
        public long Version { get; set; }

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(30)]
        public string BankCode { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ShortName { get; set; }

        [Required]
        public string BankType { get; set; } =
            SOPMODEL.Entities.MasterData.BankTypes.Commercial;

        [Required, MaxLength(2)]
        public string CountryCode { get; set; } = "ID";

        [MaxLength(20)]
        public string? SwiftBic { get; set; }

        [MaxLength(255)]
        public string? Website { get; set; }

        public bool IsActive { get; set; }

        [MaxLength(2000)]
        public string? InternalNote { get; set; }
    }

    public sealed record BankOption(
        Guid Id,
        string Code,
        string BankCode,
        string Name);
}
