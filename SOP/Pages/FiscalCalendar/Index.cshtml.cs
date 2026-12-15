using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.FiscalCalendar;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "start";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<YearRow> Items { get; private set; } = [];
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
                User, PermissionResources.FiscalPeriod,
                PermissionActions.View))
        {
            return Forbid();
        }

        CanCreate = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.FiscalPeriod,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();
        IEnumerable<YearRow> rows = await db.FiscalYears.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Select(x => new YearRow(
                x.Id,
                x.Code,
                x.ReferenceCode,
                x.Name,
                x.CalendarType,
                x.StartDate,
                x.EndDate,
                x.Status,
                x.Version,
                db.FiscalPeriods.Count(period =>
                    period.FiscalYearId == x.Id),
                db.FiscalPeriodModuleLocks.Count(item =>
                    db.FiscalPeriods.Any(period =>
                        period.FiscalYearId == x.Id &&
                        period.Id == item.FiscalPeriodId &&
                        item.Status == FiscalPeriodStatuses.HardClosed))))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            rows = rows.Where(x =>
                x.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (x.ReferenceCode?.Contains(
                    term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase));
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
        Items = rows.Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
        return Page();
    }

    public string NextDirection(string column) =>
        Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column) =>
        Sort != column ? string.Empty : Direction == "asc" ? "up" : "down";

    private static IEnumerable<YearRow> ApplySort(
        IEnumerable<YearRow> rows,
        string sort,
        bool descending)
    {
        Func<YearRow, object> selector = sort switch
        {
            "code" => x => x.Code,
            "name" => x => x.Name,
            "status" => x => x.Status,
            "period" => x => x.PeriodCount,
            _ => x => x.StartDate
        };
        return descending
            ? rows.OrderByDescending(selector).ThenByDescending(x => x.Code)
            : rows.OrderBy(selector).ThenBy(x => x.Code);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "code" => "code",
            "name" => "name",
            "status" => "status",
            "period" => "period",
            _ => "start"
        };

    public sealed record YearRow(
        Guid Id,
        string Code,
        string? ReferenceCode,
        string Name,
        string CalendarType,
        DateOnly StartDate,
        DateOnly EndDate,
        string Status,
        long Version,
        int PeriodCount,
        int HardClosedLockCount);
}
