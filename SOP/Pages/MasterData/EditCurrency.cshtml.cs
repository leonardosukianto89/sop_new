using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class EditCurrencyModel(
    ApplicationDbContext db,
    ICurrencyService currencyService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public CurrencyInput Input { get; set; } = new();
    public string Code { get; private set; } = string.Empty;
    public bool CanDelete { get; private set; }
    public bool MetadataLocked { get; private set; }
    public IReadOnlyList<IsoCurrencyDefinition> IsoCurrencies =>
        IsoCurrencyCatalog.All;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanEditAsync()) return Forbid();
        var currency = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (currency is null) return NotFound();

        Bind(currency);
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Currency,
            PermissionActions.Delete);
        MetadataLocked =
            await db.Opportunities.AsNoTracking()
                .AnyAsync(x => x.CurrencyId == currency.Id) ||
            await db.Quotations.AsNoTracking()
                .AnyAsync(x => x.CurrencyId == currency.Id) ||
            await db.SalesOrders.AsNoTracking()
                .AnyAsync(x => x.CurrencyId == currency.Id) ||
            await db.ExchangeRates.AsNoTracking()
                .AnyAsync(x =>
                    x.CurrencyId == currency.Id ||
                    x.BaseCurrencyId == currency.Id) ||
            await db.SalesPriceLists.AsNoTracking()
                .AnyAsync(x => x.CurrencyId == currency.Id) ||
            await db.PurchasePriceLists.AsNoTracking()
                .AnyAsync(x => x.CurrencyId == currency.Id) ||
            await db.PartnerBankAccounts.AsNoTracking()
                .AnyAsync(x => x.CurrencyId == currency.Id);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        CancellationToken cancellationToken)
    {
        var result = await currencyService.SoftDeleteAsync(
            User,
            Input.Id,
            Input.Version,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }

        TempData["Success"] = $"Currency {result.Code} berhasil dihapus.";
        return RedirectToPage("/MasterData/Index", new { type = "currency" });
    }

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Currency,
            PermissionActions.Edit);

    private void Bind(Currency currency)
    {
        Code = currency.Code;
        Input = new CurrencyInput
        {
            Id = currency.Id,
            Version = currency.Version,
            ReferenceCode = currency.ReferenceCode,
            CurrencyCode = currency.CurrencyCode,
            IsoCode = currency.IsoCode,
            IsoNumericCode = currency.IsoNumericCode,
            Name = currency.Name,
            Symbol = currency.Symbol,
            MinorUnitDigits = currency.MinorUnitDigits,
            RoundingIncrement = currency.RoundingIncrement,
            SymbolPosition = currency.SymbolPosition,
            IsIsoCurrency = currency.IsIsoCurrency,
            IsSalesEnabled = currency.IsSalesEnabled,
            IsPurchaseEnabled = currency.IsPurchaseEnabled,
            IsActive = currency.IsActive,
            InternalNote = currency.InternalNote
        };
    }

    public sealed class CurrencyInput
    {
        public Guid Id { get; set; }
        public long Version { get; set; }

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required]
        [StringLength(10, MinimumLength = 1)]
        public string CurrencyCode { get; set; } = string.Empty;

        [StringLength(3, MinimumLength = 3)]
        public string? IsoCode { get; set; }

        [RegularExpression("^[0-9]{3}$")]
        public string? IsoNumericCode { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(20)]
        public string Symbol { get; set; } = string.Empty;

        [Range(0, 9)]
        public int MinorUnitDigits { get; set; }

        [Range(typeof(decimal), "0.000000001", "9999999999")]
        public decimal RoundingIncrement { get; set; }

        [Required]
        public string SymbolPosition { get; set; } =
            CurrencySymbolPositions.Before;

        public bool IsIsoCurrency { get; set; }
        public bool IsSalesEnabled { get; set; }
        public bool IsPurchaseEnabled { get; set; }
        public bool IsActive { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }
    }
}
