using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Opportunities;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "number";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<OpportunityRow> Items { get; private set; } = [];
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public bool CanCreate { get; private set; }
    public int FirstItemNumber => TotalCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Opportunity,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Opportunity,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        IEnumerable<OpportunityRow> items = await (
            from opportunity in db.Opportunities.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on opportunity.BusinessPartnerId equals partner.Id
            join owner in db.Users.AsNoTracking()
                on opportunity.OwnerUserId equals owner.Id
            join currency in db.Currencies.AsNoTracking()
                on opportunity.CurrencyId equals currency.Id
            where !opportunity.IsDeleted
            select new OpportunityRow(
                opportunity.Id,
                opportunity.Number,
                opportunity.Title,
                partner.Code + " · " + partner.Name,
                owner.FullName,
                currency.CurrencyCode,
                opportunity.Stage,
                opportunity.Status,
                opportunity.Probability,
                opportunity.EstimatedValue,
                opportunity.ExpectedCloseDate,
                opportunity.Source))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Number.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.BusinessPartner.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Owner.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Stage.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Source.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("desc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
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

    public string NextDirection(string column)
        => Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column)
        => Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<OpportunityRow> ApplySort(
        IEnumerable<OpportunityRow> items,
        string sort,
        bool descending)
    {
        Func<OpportunityRow, object> selector = sort switch
        {
            "title" => x => x.Title,
            "partner" => x => x.BusinessPartner,
            "owner" => x => x.Owner,
            "stage" => x => x.Stage,
            "status" => x => x.Status,
            "value" => x => x.EstimatedValue,
            "close" => x => x.ExpectedCloseDate,
            _ => x => x.Number
        };
        return descending
            ? items.OrderByDescending(selector)
            : items.OrderBy(selector);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "title" => "title",
            "partner" => "partner",
            "owner" => "owner",
            "stage" => "stage",
            "status" => "status",
            "value" => "value",
            "close" => "close",
            _ => "number"
        };

    public sealed record OpportunityRow(
        Guid Id,
        string Number,
        string Title,
        string BusinessPartner,
        string Owner,
        string CurrencyCode,
        string Stage,
        string Status,
        int Probability,
        decimal EstimatedValue,
        DateTime ExpectedCloseDate,
        string Source);
}
