using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PriceLists;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "code";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<PriceListRow> Items { get; private set; } = [];
    public bool CanCreate { get; private set; }
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    public int FirstItemNumber => TotalCount == 0
        ? 0
        : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber =>
        Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync()
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        if (Kind.Length == 0) return NotFound();
        var resource = Kind == PriceListKinds.Sales
            ? PermissionResources.SalesPriceList
            : PermissionResources.PurchasePriceList;
        if (!await permissionChecker.HasPermissionAsync(
                User,
                resource,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            resource,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        IEnumerable<PriceListRow> rows = Kind == PriceListKinds.Sales
            ? await LoadSalesAsync()
            : await LoadPurchaseAsync();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            rows = rows.Where(x =>
                x.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.CurrencyCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (x.BranchCode?.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase) ?? false));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals(
            "desc",
            StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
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
        Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private async Task<IReadOnlyList<PriceListRow>> LoadSalesAsync() =>
        await (
            from priceList in db.SalesPriceLists.AsNoTracking()
            join currency in db.Currencies.AsNoTracking()
                on priceList.CurrencyId equals currency.Id
            join branchOptional in db.Branches.AsNoTracking()
                on priceList.BranchId equals branchOptional.Id
                into branchJoin
            from branch in branchJoin.DefaultIfEmpty()
            where !priceList.IsDeleted
            select new PriceListRow(
                priceList.Id,
                priceList.Code,
                priceList.ReferenceCode,
                priceList.Name,
                currency.Id,
                currency.CurrencyCode,
                branch == null ? null : branch.Id,
                branch == null ? null : branch.Code,
                branch == null ? null : branch.Name,
                priceList.TaxInclusive,
                priceList.IsActive,
                db.SalesPriceListVersions.Count(x =>
                    x.SalesPriceListId == priceList.Id),
                db.SalesPriceListVersions.Count(x =>
                    x.SalesPriceListId == priceList.Id &&
                    x.Status == PriceListVersionStatuses.Draft),
                db.SalesPriceListVersions.Count(x =>
                    x.SalesPriceListId == priceList.Id &&
                    x.Status == PriceListVersionStatuses.Published),
                priceList.UpdatedAt))
            .ToListAsync();

    private async Task<IReadOnlyList<PriceListRow>> LoadPurchaseAsync() =>
        await (
            from priceList in db.PurchasePriceLists.AsNoTracking()
            join currency in db.Currencies.AsNoTracking()
                on priceList.CurrencyId equals currency.Id
            join branchOptional in db.Branches.AsNoTracking()
                on priceList.BranchId equals branchOptional.Id
                into branchJoin
            from branch in branchJoin.DefaultIfEmpty()
            where !priceList.IsDeleted
            select new PriceListRow(
                priceList.Id,
                priceList.Code,
                priceList.ReferenceCode,
                priceList.Name,
                currency.Id,
                currency.CurrencyCode,
                branch == null ? null : branch.Id,
                branch == null ? null : branch.Code,
                branch == null ? null : branch.Name,
                priceList.TaxInclusive,
                priceList.IsActive,
                db.PurchasePriceListVersions.Count(x =>
                    x.PurchasePriceListId == priceList.Id),
                db.PurchasePriceListVersions.Count(x =>
                    x.PurchasePriceListId == priceList.Id &&
                    x.Status == PriceListVersionStatuses.Draft),
                db.PurchasePriceListVersions.Count(x =>
                    x.PurchasePriceListId == priceList.Id &&
                    x.Status == PriceListVersionStatuses.Published),
                priceList.UpdatedAt))
            .ToListAsync();

    private static IEnumerable<PriceListRow> ApplySort(
        IEnumerable<PriceListRow> rows,
        string sort,
        bool descending)
    {
        Func<PriceListRow, object?> selector = sort switch
        {
            "name" => x => x.Name,
            "currency" => x => x.CurrencyCode,
            "scope" => x => x.BranchCode ?? string.Empty,
            "tax" => x => x.TaxInclusive,
            "status" => x => x.IsActive,
            "updated" => x => x.UpdatedAt,
            _ => x => x.Code
        };
        return descending
            ? rows.OrderByDescending(selector).ThenByDescending(x => x.Code)
            : rows.OrderBy(selector).ThenBy(x => x.Code);
    }

    private static string NormalizeSort(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "name" => "name",
            "currency" => "currency",
            "scope" => "scope",
            "tax" => "tax",
            "status" => "status",
            "updated" => "updated",
            _ => "code"
        };

    public sealed record PriceListRow(
        Guid Id,
        string Code,
        string? ReferenceCode,
        string Name,
        Guid CurrencyId,
        string CurrencyCode,
        Guid? BranchId,
        string? BranchCode,
        string? BranchName,
        bool TaxInclusive,
        bool IsActive,
        int VersionCount,
        int DraftCount,
        int PublishedCount,
        DateTime UpdatedAt);
}
