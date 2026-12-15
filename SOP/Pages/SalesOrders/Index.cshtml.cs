using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.SalesOrders;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "number";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<SalesOrderRow> Items { get; private set; } = [];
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
                PermissionResources.SalesOrder,
                PermissionActions.View))
        {
            return Forbid();
        }

        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        IQueryable<SalesOrderRow> items = (
            from order in db.SalesOrders.AsNoTracking()
            join quotation in db.Quotations.AsNoTracking()
                on order.QuotationId equals quotation.Id into quotations
            from quotation in quotations.DefaultIfEmpty()
            join customer in db.BusinessPartners.AsNoTracking()
                on order.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on order.CurrencyId equals currency.Id
            where !order.IsDeleted
            select new SalesOrderRow
            {
                Id = order.Id,
                Number = order.Number,
                Status = order.Status,
                QuotationId = order.QuotationId,
                QuotationNumber = quotation == null ? "Direct sale" : quotation.Number,
                CustomerId = customer.Id,
                Customer = customer.Code + " \u00B7 " + customer.Name,
                CurrencyCode = currency.CurrencyCode,
                OrderDate = order.OrderDate,
                GrandTotal = order.GrandTotal,
                RequiresApproval = order.RequiresApproval,
                Version = order.Version,
            });

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Number.ToLower().Contains(term.ToLower()) ||
                x.Status.ToLower().Contains(term.ToLower()) ||
                x.QuotationNumber.ToLower().Contains(term.ToLower()) ||
                x.Customer.ToLower().Contains(term.ToLower()) ||
                x.CurrencyCode.ToLower().Contains(term.ToLower()));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
        items = items.OrderByProperty(Sort switch { "status" => "Status", "quotation" => "QuotationNumber", "customer" => "Customer", "date" => "OrderDate", "total" => "GrandTotal", _ => "Number" }, Direction == "desc");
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
        Sort != column ? string.Empty : Direction == "asc" ? "\u2191" : "\u2193";

    private static IEnumerable<SalesOrderRow> ApplySort(
        IEnumerable<SalesOrderRow> items,
        string sort,
        bool descending)
    {
        Func<SalesOrderRow, object> selector = sort switch
        {
            "status" => x => x.Status,
            "quotation" => x => x.QuotationNumber,
            "customer" => x => x.Customer,
            "date" => x => x.OrderDate,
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
            "quotation" => "quotation",
            "customer" => "customer",
            "date" => "date",
            "total" => "total",
            _ => "number"
        };

    public sealed record SalesOrderRow
    {
        public Guid Id { get; init; }
        public string Number { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public Guid? QuotationId { get; init; }
        public string QuotationNumber { get; init; } = string.Empty;
        public Guid CustomerId { get; init; }
        public string Customer { get; init; } = string.Empty;
        public string CurrencyCode { get; init; } = string.Empty;
        public DateTime OrderDate { get; init; }
        public decimal GrandTotal { get; init; }
        public bool RequiresApproval { get; init; }
        public long Version { get; init; }
    }
}
