using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PriceLists;

[Authorize]
public sealed class VersionModel(
    ApplicationDbContext db,
    IPriceListService priceListService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "product";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public Guid Id { get; private set; }
    public Guid PriceListId { get; private set; }
    public string PriceListCode { get; private set; } = string.Empty;
    public string PriceListName { get; private set; } = string.Empty;
    public int VersionNo { get; private set; }
    public long Version { get; private set; }
    public DateOnly ValidFrom { get; private set; }
    public DateOnly ValidTo { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public Guid? SupersedesVersionId { get; private set; }
    public int? SupersedesVersionNo { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public string? PublishedBy { get; private set; }
    public Guid CurrencyId { get; private set; }
    public string CurrencyLabel { get; private set; } = string.Empty;
    public bool TaxInclusive { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanPublish { get; private set; }
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public IReadOnlyList<ItemRow> Items { get; private set; } = [];
    public IReadOnlyList<ImportRow> Imports { get; private set; } = [];
    public bool IsDraft => Status == PriceListVersionStatuses.Draft;
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    public string Resource => Kind == PriceListKinds.Sales
        ? PermissionResources.SalesPriceList
        : PermissionResources.PurchasePriceList;
    public int FirstItemNumber => TotalCount == 0
        ? 0
        : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber =>
        Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostPublishAsync(
        Guid id,
        long expectedVersion,
        bool confirmZeroPrices,
        CancellationToken cancellationToken)
    {
        if (!await CanViewAsync()) return Forbid();
        var result = await priceListService.PublishVersionAsync(
            User,
            new PublishPriceListVersionCommand(
                Kind,
                id,
                expectedVersion,
                confirmZeroPrices),
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
        }
        else
        {
            TempData["Success"] =
                SOP.Localization.UiText.Get("{0} version published.", SOP.Localization.UiText.Get(Title));
        }
        return RedirectToPage(new { kind = Kind, id });
    }

    public async Task<IActionResult> OnPostDeleteItemAsync(
        Guid id,
        Guid itemId,
        long itemVersion,
        CancellationToken cancellationToken)
    {
        if (!await CanViewAsync()) return Forbid();
        var result = await priceListService.DeleteItemAsync(
            User,
            Kind,
            itemId,
            itemVersion,
            cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded
                ? "Item Draft berhasil dihapus."
                : result.Error;
        return RedirectToPage(
            new { kind = Kind, id, Search, Sort, Direction, CurrentPage });
    }

    public async Task<IActionResult> OnPostSetZeroAsync(
        Guid id,
        Guid itemId,
        long itemVersion,
        bool confirmZero,
        CancellationToken cancellationToken)
    {
        if (!await CanViewAsync()) return Forbid();
        if (!confirmZero)
        {
            TempData["Error"] =
                "Harga nol memerlukan konfirmasi eksplisit.";
            return RedirectToPage(new { kind = Kind, id });
        }
        decimal minimumQuantity;
        string? note;
        if (Kind == PriceListKinds.Sales)
        {
            var item = await db.SalesPriceListItems.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == itemId, cancellationToken);
            if (item is null) return NotFound();
            minimumQuantity = item.MinimumQuantity;
            note = item.InternalNote;
        }
        else
        {
            var item = await db.PurchasePriceListItems.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == itemId, cancellationToken);
            if (item is null) return NotFound();
            minimumQuantity = item.MinimumQuantity;
            note = item.InternalNote;
        }
        var result = await priceListService.UpdateItemAsync(
            User,
            new UpdatePriceListItemCommand(
                Kind,
                itemId,
                itemVersion,
                minimumQuantity,
                0,
                note,
                true),
            cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded
                ? "Harga item diubah menjadi nol dan tercatat di audit."
                : result.Error;
        return RedirectToPage(new { kind = Kind, id });
    }

    public string NextDirection(string column) =>
        Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column) =>
        Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private async Task<bool> LoadAsync(Guid id)
    {
        if (!await CanViewAsync()) return false;
        Id = id;
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            Resource,
            PermissionActions.Edit);
        CanPublish = await permissionChecker.HasPermissionAsync(
            User,
            Resource,
            PermissionActions.Publish);

        IEnumerable<ItemRow> rows;
        if (Kind == PriceListKinds.Sales)
        {
            var data = await (
                from version in db.SalesPriceListVersions.AsNoTracking()
                join header in db.SalesPriceLists.AsNoTracking()
                    on version.SalesPriceListId equals header.Id
                join currency in db.Currencies.AsNoTracking()
                    on header.CurrencyId equals currency.Id
                join publisherOptional in db.Users.AsNoTracking()
                    on version.PublishedBy equals publisherOptional.Id
                    into publisherJoin
                from publisher in publisherJoin.DefaultIfEmpty()
                where version.Id == id && !header.IsDeleted
                select new
                {
                    Version = version,
                    Header = header,
                    Currency = currency,
                    Publisher = publisher
                })
                .SingleOrDefaultAsync();
            if (data is null) return false;
            Bind(
                data.Version.SalesPriceListId,
                data.Header.Code,
                data.Header.Name,
                data.Version.VersionNo,
                data.Version.Version,
                data.Version.ValidFrom,
                data.Version.ValidTo,
                data.Version.Status,
                data.Version.SupersedesVersionId,
                data.Version.PublishedAt,
                data.Publisher?.FullName,
                data.Currency.Id,
                $"{data.Currency.Code} · {data.Currency.CurrencyCode} · {data.Currency.Name}",
                data.Header.TaxInclusive);
            if (SupersedesVersionId.HasValue)
            {
                SupersedesVersionNo = await db.SalesPriceListVersions
                    .AsNoTracking()
                    .Where(x => x.Id == SupersedesVersionId.Value)
                    .Select(x => (int?)x.VersionNo)
                    .SingleOrDefaultAsync();
            }
            rows = await (
                from item in db.SalesPriceListItems.AsNoTracking()
                join product in db.Products.AsNoTracking()
                    on item.ProductId equals product.Id
                join unit in db.UnitsOfMeasure.AsNoTracking()
                    on item.UnitOfMeasureId equals unit.Id
                where item.SalesPriceListVersionId == id
                select new ItemRow(
                    item.Id,
                    item.Version,
                    product.Id,
                    product.Code,
                    product.Name,
                    null,
                    null,
                    null,
                    unit.Id,
                    unit.Code,
                    unit.Name,
                    item.MinimumQuantity,
                    item.UnitPrice,
                    item.InternalNote,
                    item.UpdatedAt))
                .ToListAsync();
        }
        else
        {
            var data = await (
                from version in db.PurchasePriceListVersions.AsNoTracking()
                join header in db.PurchasePriceLists.AsNoTracking()
                    on version.PurchasePriceListId equals header.Id
                join currency in db.Currencies.AsNoTracking()
                    on header.CurrencyId equals currency.Id
                join publisherOptional in db.Users.AsNoTracking()
                    on version.PublishedBy equals publisherOptional.Id
                    into publisherJoin
                from publisher in publisherJoin.DefaultIfEmpty()
                where version.Id == id && !header.IsDeleted
                select new
                {
                    Version = version,
                    Header = header,
                    Currency = currency,
                    Publisher = publisher
                })
                .SingleOrDefaultAsync();
            if (data is null) return false;
            Bind(
                data.Version.PurchasePriceListId,
                data.Header.Code,
                data.Header.Name,
                data.Version.VersionNo,
                data.Version.Version,
                data.Version.ValidFrom,
                data.Version.ValidTo,
                data.Version.Status,
                data.Version.SupersedesVersionId,
                data.Version.PublishedAt,
                data.Publisher?.FullName,
                data.Currency.Id,
                $"{data.Currency.Code} · {data.Currency.CurrencyCode} · {data.Currency.Name}",
                data.Header.TaxInclusive);
            if (SupersedesVersionId.HasValue)
            {
                SupersedesVersionNo = await db.PurchasePriceListVersions
                    .AsNoTracking()
                    .Where(x => x.Id == SupersedesVersionId.Value)
                    .Select(x => (int?)x.VersionNo)
                    .SingleOrDefaultAsync();
            }
            rows = await (
                from item in db.PurchasePriceListItems.AsNoTracking()
                join relation in db.ProductSuppliers.AsNoTracking()
                    on item.ProductSupplierId equals relation.Id
                join product in db.Products.AsNoTracking()
                    on relation.ProductId equals product.Id
                join supplier in db.BusinessPartners.AsNoTracking()
                    on relation.BusinessPartnerId equals supplier.Id
                join unit in db.UnitsOfMeasure.AsNoTracking()
                    on item.UnitOfMeasureId equals unit.Id
                where item.PurchasePriceListVersionId == id
                select new ItemRow(
                    item.Id,
                    item.Version,
                    product.Id,
                    product.Code,
                    product.Name,
                    supplier.Id,
                    supplier.Code,
                    supplier.Name,
                    unit.Id,
                    unit.Code,
                    unit.Name,
                    item.MinimumQuantity,
                    item.UnitPrice,
                    item.InternalNote,
                    item.UpdatedAt))
                .ToListAsync();
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            rows = rows.Where(x =>
                x.ProductCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.UomCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (x.SupplierCode?.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.SupplierName?.Contains(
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
        Imports = await db.PriceListImportBatches.AsNoTracking()
            .Where(x => x.Kind == Kind && x.PriceListVersionId == id)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new ImportRow(
                x.Id,
                x.FileName,
                x.ContentHash,
                x.RowCount,
                x.ErrorCount,
                x.WarningCount,
                x.Status,
                x.CreatedAt,
                x.CommittedAt))
            .ToListAsync();
        return true;
    }

    private async Task<bool> CanViewAsync()
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        return Kind.Length > 0 &&
            await permissionChecker.HasPermissionAsync(
                User,
                Resource,
                PermissionActions.View);
    }

    private void Bind(
        Guid priceListId,
        string priceListCode,
        string priceListName,
        int versionNo,
        long version,
        DateOnly validFrom,
        DateOnly validTo,
        string status,
        Guid? supersedesVersionId,
        DateTime? publishedAt,
        string? publishedBy,
        Guid currencyId,
        string currencyLabel,
        bool taxInclusive)
    {
        PriceListId = priceListId;
        PriceListCode = priceListCode;
        PriceListName = priceListName;
        VersionNo = versionNo;
        Version = version;
        ValidFrom = validFrom;
        ValidTo = validTo;
        Status = status;
        SupersedesVersionId = supersedesVersionId;
        PublishedAt = publishedAt;
        PublishedBy = publishedBy;
        CurrencyId = currencyId;
        CurrencyLabel = currencyLabel;
        TaxInclusive = taxInclusive;
    }

    private static IEnumerable<ItemRow> ApplySort(
        IEnumerable<ItemRow> rows,
        string sort,
        bool descending)
    {
        Func<ItemRow, object?> selector = sort switch
        {
            "supplier" => x => x.SupplierCode ?? string.Empty,
            "uom" => x => x.UomCode,
            "quantity" => x => x.MinimumQuantity,
            "price" => x => x.UnitPrice,
            "updated" => x => x.UpdatedAt,
            _ => x => x.ProductCode
        };
        return descending
            ? rows.OrderByDescending(selector)
                .ThenByDescending(x => x.MinimumQuantity)
            : rows.OrderBy(selector)
                .ThenBy(x => x.MinimumQuantity);
    }

    private static string NormalizeSort(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "supplier" => "supplier",
            "uom" => "uom",
            "quantity" => "quantity",
            "price" => "price",
            "updated" => "updated",
            _ => "product"
        };

    public sealed record ItemRow(
        Guid Id,
        long Version,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        Guid? SupplierId,
        string? SupplierCode,
        string? SupplierName,
        Guid UomId,
        string UomCode,
        string UomName,
        decimal MinimumQuantity,
        decimal UnitPrice,
        string? InternalNote,
        DateTime UpdatedAt);

    public sealed record ImportRow(
        Guid Id,
        string FileName,
        string ContentHash,
        int RowCount,
        int ErrorCount,
        int WarningCount,
        string Status,
        DateTime CreatedAt,
        DateTime? CommittedAt);
}
