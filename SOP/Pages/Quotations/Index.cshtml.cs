using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Quotations;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "number";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<QuotationRow> Items { get; private set; } = [];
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
                PermissionResources.Quotation,
                PermissionActions.View))
        {
            return Forbid();
        }

        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        IQueryable<QuotationRow> items = (
            from quotation in db.Quotations.AsNoTracking()
            join opportunity in db.Opportunities.AsNoTracking()
                on quotation.OpportunityId equals opportunity.Id into opportunities
            from opportunity in opportunities.DefaultIfEmpty()
            join customer in db.BusinessPartners.AsNoTracking()
                on quotation.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on quotation.CurrencyId equals currency.Id
            where !quotation.IsDeleted
            select new QuotationRow
            {
                Id = quotation.Id,
                Number = quotation.Number,
                Status = quotation.Status,
                OpportunityId = opportunity == null ? Guid.Empty : opportunity.Id,
                OpportunityNumber = opportunity == null ? "" : opportunity.Number,
                OpportunityTitle = opportunity == null ? "" : opportunity.Title,
                Customer = customer.Code + " · " + customer.Name,
                CurrencyCode = currency.CurrencyCode,
                QuotationDate = quotation.QuotationDate,
                ValidUntil = quotation.ValidUntil,
                GrandTotal = quotation.GrandTotal,
                RequiresApproval = quotation.RequiresApproval,
                Version = quotation.Version,
            });

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Number.ToLower().Contains(term.ToLower()) ||
                x.Status.ToLower().Contains(term.ToLower()) ||
                x.OpportunityNumber.ToLower().Contains(term.ToLower()) ||
                x.OpportunityTitle.ToLower().Contains(term.ToLower()) ||
                x.Customer.ToLower().Contains(term.ToLower()) ||
                x.CurrencyCode.ToLower().Contains(term.ToLower()));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
        items = items.OrderByProperty(Sort switch { "status" => "Status", "opportunity" => "OpportunityNumber", "customer" => "Customer", "date" => "QuotationDate", "valid" => "ValidUntil", "total" => "GrandTotal", _ => "Number" }, Direction == "desc");
        TotalCount = await items.CountAsync();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = await items
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
        return Page();
    }

    public string NextDirection(string column) =>
        Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column) =>
        Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<QuotationRow> ApplySort(
        IEnumerable<QuotationRow> items,
        string sort,
        bool descending)
    {
        Func<QuotationRow, object> selector = sort switch
        {
            "status" => x => x.Status,
            "opportunity" => x => x.OpportunityNumber,
            "customer" => x => x.Customer,
            "date" => x => x.QuotationDate,
            "valid" => x => x.ValidUntil,
            "total" => x => x.GrandTotal,
            _ => x => x.Number
        };
        return descending
            ? items.OrderByDescending(selector)
            : items.OrderBy(selector);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "status" => "status",
            "opportunity" => "opportunity",
            "customer" => "customer",
            "date" => "date",
            "valid" => "valid",
            "total" => "total",
            _ => "number"
        };

    public sealed record QuotationRow
    {
        public Guid Id { get; init; }
        public string Number { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public Guid OpportunityId { get; init; }
        public string OpportunityNumber { get; init; } = string.Empty;
        public string OpportunityTitle { get; init; } = string.Empty;
        public string Customer { get; init; } = string.Empty;
        public string CurrencyCode { get; init; } = string.Empty;
        public DateTime QuotationDate { get; init; }
        public DateTime ValidUntil { get; init; }
        public decimal GrandTotal { get; init; }
        public bool RequiresApproval { get; init; }
        public long Version { get; init; }
    }
}
