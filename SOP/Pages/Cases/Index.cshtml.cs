using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Cases;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "reported";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<CaseRow> Items { get; private set; } = [];
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public bool CanCreate { get; private set; }
    public int FirstItemNumber => TotalCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "-") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "yyyy-MM-dd HH:mm", empty);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Case,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Case,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);

        IEnumerable<CaseRow> items = await (
            from serviceCase in db.ServiceCases.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on serviceCase.BusinessPartnerId equals partner.Id
            join owner in db.Users.AsNoTracking()
                on serviceCase.OwnerUserId equals owner.Id
            where !serviceCase.IsDeleted
            select new CaseRow(
                serviceCase.Id,
                serviceCase.Number,
                serviceCase.Subject,
                partner.Code + " · " + partner.Name,
                owner.FullName,
                serviceCase.Status,
                serviceCase.Priority,
                serviceCase.Origin,
                serviceCase.ReportedAt,
                serviceCase.TargetResolutionAt))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Number.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Subject.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.BusinessPartner.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Owner.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Priority.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Origin.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
        items = ApplySort(items, Sort, Direction == "desc");
        TotalCount = items.Count();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = items
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
        return Page();
    }

    public string NextDirection(string column) =>
        Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column) =>
        Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<CaseRow> ApplySort(
        IEnumerable<CaseRow> items,
        string sort,
        bool descending)
    {
        Func<CaseRow, object> selector = sort switch
        {
            "number" => x => x.Number,
            "subject" => x => x.Subject,
            "partner" => x => x.BusinessPartner,
            "owner" => x => x.Owner,
            "status" => x => x.Status,
            "priority" => x => x.Priority,
            "target" => x => x.TargetResolutionAt ?? DateTime.MaxValue,
            _ => x => x.ReportedAt
        };
        return descending
            ? items.OrderByDescending(selector)
            : items.OrderBy(selector);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "number" => "number",
            "subject" => "subject",
            "partner" => "partner",
            "owner" => "owner",
            "status" => "status",
            "priority" => "priority",
            "target" => "target",
            _ => "reported"
        };

    public sealed record CaseRow(
        Guid Id,
        string Number,
        string Subject,
        string BusinessPartner,
        string Owner,
        string Status,
        string Priority,
        string Origin,
        DateTime ReportedAt,
        DateTime? TargetResolutionAt);
}
