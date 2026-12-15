using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.FinanceReferences;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Pair { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public bool IsCurrent { get; private set; }
    public bool CanCorrect { get; private set; }
    public int PageSize { get; private set; }
    public IReadOnlyList<Field> Fields { get; private set; } = [];
    public IReadOnlyList<VersionRow> Versions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.ExchangeRate,
                PermissionActions.View))
        {
            return Forbid();
        }
        var item = await (
            from rate in db.ExchangeRates.AsNoTracking()
            join currency in db.Currencies.AsNoTracking()
                on rate.CurrencyId equals currency.Id
            join baseCurrency in db.Currencies.AsNoTracking()
                on rate.BaseCurrencyId equals baseCurrency.Id
            where rate.Id == id
            select new { Rate = rate, Currency = currency, Base = baseCurrency })
            .SingleOrDefaultAsync();
        if (item is null) return NotFound();

        Id = id;
        IsCurrent = item.Rate.IsCurrent;
        Code = $"{item.Rate.RateDate:yyyyMMdd}-V{item.Rate.VersionNo}";
        Pair = $"{item.Currency.CurrencyCode}/{item.Base.CurrencyCode}";
        Status = item.Rate.IsCurrent ? "Current" : "Superseded";
        PageSize = await preferences.GetListPageSizeAsync();
        CanCorrect = item.Rate.IsCurrent &&
            await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.ExchangeRate,
                PermissionActions.Edit);
        Fields =
        [
            RelatedField(
                "Currency",
                $"{item.Currency.Code} · {item.Currency.CurrencyCode} · {item.Currency.Name}",
                item.Currency.Id),
            RelatedField(
                "Base Currency",
                $"{item.Base.Code} · {item.Base.CurrencyCode} · {item.Base.Name}",
                item.Base.Id),
            FieldValue("Tanggal rate", item.Rate.RateDate.ToString("dd/MM/yyyy")),
            FieldValue("Rate", item.Rate.Rate.ToString("0.############")),
            FieldValue("Source", item.Rate.SourceType),
            FieldValue("Version", $"v{item.Rate.VersionNo}"),
            FieldValue("Effective at", item.Rate.EffectiveAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss")),
            FieldValue("Catatan internal", item.Rate.InternalNote),
            FieldValue("Concurrency version", item.Rate.Version)
        ];
        Versions = await db.ExchangeRates.AsNoTracking()
            .Where(x =>
                x.CurrencyId == item.Rate.CurrencyId &&
                x.BaseCurrencyId == item.Rate.BaseCurrencyId &&
                x.RateDate == item.Rate.RateDate)
            .OrderByDescending(x => x.VersionNo)
            .Select(x => new VersionRow(
                x.Id,
                x.VersionNo,
                x.Rate,
                x.IsCurrent,
                x.EffectiveAt,
                x.SupersedesRateId))
            .ToListAsync();
        return Page();
    }

    private static Field FieldValue(string label, object? value) =>
        new(label, value?.ToString() ?? "-");

    private static Field RelatedField(
        string label,
        string value,
        Guid id) =>
        new(label, value, "/MasterData/Overview", "currency", id);

    public sealed record Field(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null);

    public sealed record VersionRow(
        Guid Id,
        int VersionNo,
        decimal Rate,
        bool IsCurrent,
        DateTime EffectiveAt,
        Guid? SupersedesRateId);
}
