using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.MasterData;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Banks;

[Authorize]
public sealed class CreateModel(
    IBankingService bankingService,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService) : PageModel
{
    [BindProperty] public BankInput Input { get; set; } = new();
    public string GeneratedCode { get; private set; } = string.Empty;
    public IReadOnlyList<string> BankTypes => SOPMODEL.Entities.MasterData.BankTypes.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        GeneratedCode = await codeService.PeekCodeAsync(
            PermissionResources.Bank,
            "BNK",
            4);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        GeneratedCode = await codeService.PeekCodeAsync(
            PermissionResources.Bank,
            "BNK",
            4);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        MasterMutationResult result;
        try
        {
            result = await bankingService.CreateBankAsync(
                User,
                new CreateBankCommand(
                    Input.ReferenceCode,
                    Input.BankCode,
                    Input.Name,
                    Input.ShortName,
                    Input.BankType,
                    Input.CountryCode,
                    Input.SwiftBic,
                    Input.Website,
                    Input.InternalNote,
                    Input.ConfirmSimilarName),
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            ModelState.AddModelError(string.Empty, exception.Message);
            return Page();
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.Error ?? "Bank gagal dibuat.");
            return Page();
        }

        TempData["Success"] =
            $"Bank {result.Code} berhasil ditambahkan.";
        return RedirectToPage(
            "/MasterData/Overview",
            new { type = "bank", id = result.EntityId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Bank,
            PermissionActions.Create);

    public sealed class BankInput
    {
        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required(ErrorMessage = "Kode Bank wajib diisi.")]
        [MaxLength(30)]
        public string BankCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama Bank wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ShortName { get; set; }

        [Required]
        public string BankType { get; set; } =
            SOPMODEL.Entities.MasterData.BankTypes.Commercial;

        [Required]
        [RegularExpression(
            "^[A-Za-z]{2}$",
            ErrorMessage = "Country wajib dua huruf ISO.")]
        public string CountryCode { get; set; } = "ID";

        [RegularExpression(
            "^[A-Za-z0-9]{8}([A-Za-z0-9]{3})?$",
            ErrorMessage = "SWIFT/BIC wajib 8 atau 11 karakter.")]
        public string? SwiftBic { get; set; }

        [MaxLength(255)]
        public string? Website { get; set; }

        [MaxLength(2000)]
        public string? InternalNote { get; set; }

        public bool ConfirmSimilarName { get; set; }
    }
}
