using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.FinanceReferences;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "date";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;
    public IReadOnlyList<RateRow> Items { get; private set; } = [];
    public bool CanCreate { get; private set; }
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public int FirstItemNumber => TotalCount == 0
        ? 0
        : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.ExchangeRate,
                PermissionActions.View))
        {
            return Forbid();
        }

        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.ExchangeRate,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();
        IEnumerable<RateRow> rows = await (
            from rate in db.ExchangeRates.AsNoTracking()
            join currency in db.Currencies.AsNoTracking()
                on rate.CurrencyId equals currency.Id
            join baseCurrency in db.Currencies.AsNoTracking()
                on rate.BaseCurrencyId equals baseCurrency.Id
            select new RateRow(
                rate.Id,
                rate.RateDate,
                rate.VersionNo,
                rate.Rate,
                rate.IsCurrent,
                rate.EffectiveAt,
                currency.Id,
                currency.Code,
                currency.CurrencyCode,
                baseCurrency.Id,
                baseCurrency.Code,
                baseCurrency.CurrencyCode))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            rows = rows.Where(x =>
                x.RecordCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.CurrencyCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.BaseCurrencyCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Rate.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
        rows = ApplySort(rows, Sort, Direction == "desc");
        TotalCount = rows.Count();
        TotalPages = Math.Max(
            1,
            (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = rows
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
        return Page();
    }

    public string NextDirection(string column) =>
        Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column) =>
        Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<RateRow> ApplySort(
        IEnumerable<RateRow> rows,
        string sort,
        bool descending)
    {
        Func<RateRow, object> selector = sort switch
        {
            "currency" => x => x.CurrencyCode,
            "rate" => x => x.Rate,
            "version" => x => x.VersionNo,
            "status" => x => x.IsCurrent,
            _ => x => x.RateDate
        };
        return descending
            ? rows.OrderByDescending(selector).ThenByDescending(x => x.VersionNo)
            : rows.OrderBy(selector).ThenBy(x => x.VersionNo);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "currency" => "currency",
            "rate" => "rate",
            "version" => "version",
            "status" => "status",
            _ => "date"
        };

    public sealed record RateRow(
        Guid Id,
        DateOnly RateDate,
        int VersionNo,
        decimal Rate,
        bool IsCurrent,
        DateTime EffectiveAt,
        Guid CurrencyId,
        string CurrencyInternalCode,
        string CurrencyCode,
        Guid BaseCurrencyId,
        string BaseCurrencyInternalCode,
        string BaseCurrencyCode)
    {
        public string RecordCode => $"{RateDate:yyyyMMdd}-V{VersionNo}";
    }
}
