using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.FinanceReferences;

[Authorize]
public sealed class CreateExchangeRateModel(
    ApplicationDbContext db,
    IExchangeRateService exchangeRateService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public RateInput Input { get; set; } = new();
    public IReadOnlyList<CurrencyOption> Currencies { get; private set; } = [];
    public string BaseCurrencyLabel { get; private set; } = "-";
    public bool IsCorrection => Input.SupersedesRateId.HasValue;
    public string Heading => IsCorrection
        ? "Koreksi Exchange Rate"
        : "Tambah Exchange Rate";

    public async Task<IActionResult> OnGetAsync(
        Guid? parentId,
        string? parentType,
        Guid? supersedesId)
    {
        if (supersedesId.HasValue)
        {
            if (!await HasPermissionAsync(PermissionActions.Edit)) return Forbid();
            var previous = await db.ExchangeRates.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == supersedesId);
            if (previous is null) return NotFound();
            if (!previous.IsCurrent)
            {
                TempData["Error"] =
                    "Hanya current Exchange Rate yang dapat dikoreksi.";
                return RedirectToPage(
                    "/FinanceReferences/Overview",
                    new { id = supersedesId });
            }
            Input = new RateInput
            {
                CurrencyId = previous.CurrencyId,
                RateDate = previous.RateDate,
                Rate = previous.Rate,
                SupersedesRateId = previous.Id,
                ExpectedVersion = previous.Version,
                InternalNote = previous.InternalNote
            };
        }
        else
        {
            if (!await HasPermissionAsync(PermissionActions.Create)) return Forbid();
            Input.RateDate = DateOnly.FromDateTime(DateTime.UtcNow);
            if (parentType?.Equals(
                    "currency",
                    StringComparison.OrdinalIgnoreCase) == true &&
                parentId.HasValue)
            {
                Input.CurrencyId = parentId.Value;
            }
        }

        await LoadReferencesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        await LoadReferencesAsync();
        if (!ModelState.IsValid) return Page();

        MasterMutationResult result;
        if (IsCorrection)
        {
            result = await exchangeRateService.CorrectAsync(
                User,
                new CorrectExchangeRateCommand(
                    Input.SupersedesRateId!.Value,
                    Input.ExpectedVersion,
                    Input.Rate,
                    Input.InternalNote),
                cancellationToken);
        }
        else
        {
            result = await exchangeRateService.CreateAsync(
                User,
                new CreateExchangeRateCommand(
                    Input.CurrencyId,
                    Input.RateDate,
                    Input.Rate,
                    Input.InternalNote),
                cancellationToken);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }

        TempData["Success"] = IsCorrection
            ? "Koreksi Exchange Rate berhasil dibuat sebagai version baru."
            : "Exchange Rate berhasil ditambahkan.";
        return RedirectToPage(
            "/FinanceReferences/Overview",
            new { id = result.EntityId });
    }

    private async Task LoadReferencesAsync()
    {
        var baseCurrencyIds = await db.Companies.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Select(x => x.BaseCurrencyId).Distinct().Take(2).ToListAsync();
        var baseCurrencyId = baseCurrencyIds.Count == 1 ? baseCurrencyIds[0] : (Guid?)null;
        if (baseCurrencyIds.Count > 1)
            ModelState.AddModelError(string.Empty,
                "Choose an active company in account preferences before maintaining exchange rates for different base currencies.");
        var baseCurrency = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == baseCurrencyId &&
                x.IsActive &&
                !x.IsDeleted);
        BaseCurrencyLabel = baseCurrency is null
            ? "Belum dikonfigurasi"
            : $"{baseCurrency.CurrencyCode} · {baseCurrency.Name}";
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                x.Id != (baseCurrency == null ? Guid.Empty : baseCurrency.Id))
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new CurrencyOption(
                x.Id,
                x.CurrencyCode,
                x.Name))
            .ToListAsync();
    }

    private Task<bool> HasPermissionAsync(string action) =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.ExchangeRate,
            action);

    public sealed class RateInput
    {
        [Required]
        public Guid CurrencyId { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateOnly RateDate { get; set; }

        [Range(typeof(decimal), "0.000000000001", "9999999999999999")]
        public decimal Rate { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }

        public Guid? SupersedesRateId { get; set; }
        public long ExpectedVersion { get; set; }
    }

    public sealed record CurrencyOption(Guid Id, string Code, string Name);
}
