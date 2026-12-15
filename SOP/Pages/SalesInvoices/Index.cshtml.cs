using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.SalesInvoices;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "number";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<SalesInvoiceRow> Items { get; private set; } = [];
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
                PermissionResources.SalesInvoice,
                PermissionActions.View))
        {
            return Forbid();
        }

        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesInvoice,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        IQueryable<SalesInvoiceRow> items = (
            from invoice in db.SalesInvoices.AsNoTracking()
            join branch in db.Branches.AsNoTracking()
                on invoice.BranchId equals branch.Id
            join customer in db.BusinessPartners.AsNoTracking()
                on invoice.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on invoice.CurrencyId equals currency.Id
            join openItem in db.OpenItems.AsNoTracking()
                on invoice.OpenItemId equals openItem.Id into openItems
            from openItem in openItems.DefaultIfEmpty()
            select new SalesInvoiceRow
            {
                Id = invoice.Id,
                Number = invoice.Number,
                Status = invoice.Status,
                BranchId = branch.Id,
                Branch = branch.Code + " · " + branch.Name,
                CustomerId = customer.Id,
                Customer = customer.Code + " · " + customer.Name,
                CurrencyCode = currency.CurrencyCode,
                InvoiceDate = invoice.InvoiceDate,
                DueDate = invoice.DueDate,
                TotalAmount = invoice.TotalAmount,
                OpenItemId = openItem == null ? null : openItem.Id,
                OpenItemNumber = openItem == null ? null : openItem.Number,
                Version = invoice.Version,
            });

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Number.ToLower().Contains(term.ToLower()) ||
                x.Status.ToLower().Contains(term.ToLower()) ||
                x.Branch.ToLower().Contains(term.ToLower()) ||
                x.Customer.ToLower().Contains(term.ToLower()) ||
                x.CurrencyCode.ToLower().Contains(term.ToLower()) ||
                (x.OpenItemNumber != null && x.OpenItemNumber.ToLower().Contains(term.ToLower())));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
        items = items.OrderByProperty(Sort switch { "status" => "Status", "customer" => "Customer", "date" => "InvoiceDate", "due" => "DueDate", "total" => "TotalAmount", _ => "Number" }, Direction == "desc");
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

    private static IEnumerable<SalesInvoiceRow> ApplySort(
        IEnumerable<SalesInvoiceRow> items,
        string sort,
        bool descending)
    {
        Func<SalesInvoiceRow, object> selector = sort switch
        {
            "status" => x => x.Status,
            "branch" => x => x.Branch,
            "customer" => x => x.Customer,
            "invoice-date" => x => x.InvoiceDate,
            "due-date" => x => x.DueDate,
            "total" => x => x.TotalAmount,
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
            "branch" => "branch",
            "customer" => "customer",
            "invoice-date" => "invoice-date",
            "due-date" => "due-date",
            "total" => "total",
            _ => "number"
        };

    public sealed record SalesInvoiceRow
    {
        public Guid Id { get; init; }
        public string Number { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public Guid BranchId { get; init; }
        public string Branch { get; init; } = string.Empty;
        public Guid CustomerId { get; init; }
        public string Customer { get; init; } = string.Empty;
        public string CurrencyCode { get; init; } = string.Empty;
        public DateOnly InvoiceDate { get; init; }
        public DateOnly DueDate { get; init; }
        public decimal TotalAmount { get; init; }
        public Guid? OpenItemId { get; init; }
        public string? OpenItemNumber { get; init; }
        public long Version { get; init; }
    }
}
