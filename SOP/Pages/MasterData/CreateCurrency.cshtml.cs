using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.MasterData;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class CreateCurrencyModel(
    ICurrencyService currencyService,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService) : PageModel
{
    [BindProperty] public CurrencyInput Input { get; set; } = new();
    public string GeneratedCode { get; private set; } = string.Empty;
    public IReadOnlyList<IsoCurrencyDefinition> IsoCurrencies =>
        IsoCurrencyCatalog.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        GeneratedCode = await codeService.PeekCodeAsync(
            PermissionResources.Currency,
            "CUR",
            4);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        GeneratedCode = await codeService.PeekCodeAsync(
            PermissionResources.Currency,
            "CUR",
            4);
        if (!ModelState.IsValid) return Page();

        var result = await currencyService.CreateAsync(
            User,
            new CreateCurrencyCommand(
                Input.ReferenceCode,
                Input.CurrencyCode,
                Input.IsoCode,
                Input.IsoNumericCode,
                Input.Name,
                Input.Symbol,
                Input.MinorUnitDigits,
                Input.RoundingIncrement,
                Input.SymbolPosition,
                Input.IsIsoCurrency,
                Input.IsSalesEnabled,
                Input.IsPurchaseEnabled,
                Input.InternalNote),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }

        TempData["Success"] =
            $"Currency {result.Code} berhasil ditambahkan.";
        return RedirectToPage(
            "/MasterData/Overview",
            new { type = "currency", id = result.EntityId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Currency,
            PermissionActions.Create);

    public sealed class CurrencyInput
    {
        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required(ErrorMessage = "Currency code wajib diisi.")]
        [StringLength(10, MinimumLength = 1)]
        public string CurrencyCode { get; set; } = string.Empty;

        [StringLength(3, MinimumLength = 3)]
        public string? IsoCode { get; set; }

        [RegularExpression(
            "^[0-9]{3}$",
            ErrorMessage = "ISO numeric code harus tiga digit.")]
        public string? IsoNumericCode { get; set; }

        [Required(ErrorMessage = "Nama Currency wajib diisi.")]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Simbol Currency wajib diisi.")]
        [MaxLength(20)]
        public string Symbol { get; set; } = string.Empty;

        [Range(0, 9)]
        public int MinorUnitDigits { get; set; } = 2;

        [Range(typeof(decimal), "0.000000001", "9999999999")]
        public decimal RoundingIncrement { get; set; } = 0.01m;

        [Required]
        public string SymbolPosition { get; set; } =
            CurrencySymbolPositions.Before;

        public bool IsIsoCurrency { get; set; } = true;
        public bool IsSalesEnabled { get; set; } = true;
        public bool IsPurchaseEnabled { get; set; } = true;

        [MaxLength(1000)]
        public string? InternalNote { get; set; }
    }
}
