using System.Text;
using System.Text.Json;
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
[RequestFormLimits(MultipartBodyLengthLimit = 10 * 1024 * 1024)]
public sealed class ImportModel(
    ApplicationDbContext db,
    IPriceListService priceListService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty(SupportsGet = true)] public Guid VersionId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? BatchId { get; set; }
    [BindProperty(SupportsGet = true)] public string? PreviewSearch { get; set; }
    [BindProperty(SupportsGet = true)] public string PreviewSort { get; set; } = "row";
    [BindProperty(SupportsGet = true)] public string PreviewDirection { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int PreviewPage { get; set; } = 1;
    [BindProperty] public IFormFile? Upload { get; set; }

    public Guid PriceListId { get; private set; }
    public string PriceListCode { get; private set; } = string.Empty;
    public int VersionNo { get; private set; }
    public BatchView? Batch { get; private set; }
    public IReadOnlyList<PriceListImportRowResult> Rows { get; private set; } = [];
    public int PageSize { get; private set; }
    public int TotalRows { get; private set; }
    public int TotalPages { get; private set; }
    public int FirstRowNumber => TotalRows == 0
        ? 0
        : ((PreviewPage - 1) * PageSize) + 1;
    public int LastRowNumber =>
        Math.Min(PreviewPage * PageSize, TotalRows);
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    private string Resource => Kind == PriceListKinds.Sales
        ? PermissionResources.SalesPriceList
        : PermissionResources.PurchasePriceList;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadVersionAsync()) return NotFound();
        await LoadBatchAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostPreviewAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadVersionAsync()) return NotFound();
        if (Upload is null || Upload.Length == 0)
        {
            ModelState.AddModelError(
                nameof(Upload),
                "File CSV atau XLSX wajib dipilih.");
            return Page();
        }
        await using var stream = Upload.OpenReadStream();
        var result = await priceListService.PreviewImportAsync(
            User,
            Kind,
            VersionId,
            Upload.FileName,
            stream,
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] =
            $"Preview selesai: {result.RowCount} row, " +
            $"{result.ErrorCount} error, {result.WarningCount} warning.";
        return RedirectToPage(new
        {
            kind = Kind,
            versionId = VersionId,
            batchId = result.BatchId
        });
    }

    public async Task<IActionResult> OnPostCommitAsync(
        Guid batchId,
        long expectedVersion,
        bool confirmZeroPrices,
        CancellationToken cancellationToken)
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadVersionAsync()) return NotFound();
        var result = await priceListService.CommitImportAsync(
            User,
            batchId,
            expectedVersion,
            confirmZeroPrices,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new
            {
                kind = Kind,
                versionId = VersionId,
                batchId
            });
        }
        TempData["Success"] =
            $"{result.Code} berhasil dicommit atomik ke Draft.";
        return RedirectToPage(
            "/PriceLists/Version",
            new { kind = Kind, id = VersionId });
    }

    public async Task<IActionResult> OnGetTemplateAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        var headers = Kind == PriceListKinds.Sales
            ? "ProductCode,UomCode,MinimumQuantity,UnitPrice,InternalNote\r\n"
            : "SupplierCode,ProductCode,UomCode,MinimumQuantity,UnitPrice,InternalNote\r\n";
        var sample = Kind == PriceListKinds.Sales
            ? "PR0001,PCS,0,100000,Base price\r\n"
            : "BP0001,PR0001,PCS,0,80000,Reference price\r\n";
        return File(
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
                .GetBytes(headers + sample),
            "text/csv",
            Kind == PriceListKinds.Sales
                ? "sales-price-list-template.csv"
                : "purchase-price-list-template.csv");
    }

    public string NextDirection(string column) =>
        PreviewSort == column && PreviewDirection == "asc"
            ? "desc"
            : "asc";

    public string SortIndicator(string column) =>
        PreviewSort != column
            ? string.Empty
            : PreviewDirection == "asc" ? "↑" : "↓";

    private async Task<bool> CanEditAsync()
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        return Kind.Length > 0 &&
            await permissionChecker.HasPermissionAsync(
                User,
                Resource,
                PermissionActions.Edit);
    }

    private async Task<bool> LoadVersionAsync()
    {
        PageSize = await preferences.GetListPageSizeAsync();
        if (Kind == PriceListKinds.Sales)
        {
            var data = await (
                from version in db.SalesPriceListVersions.AsNoTracking()
                join header in db.SalesPriceLists.AsNoTracking()
                    on version.SalesPriceListId equals header.Id
                where version.Id == VersionId &&
                    version.Status == PriceListVersionStatuses.Draft &&
                    header.IsActive &&
                    !header.IsDeleted
                select new
                {
                    HeaderId = header.Id,
                    header.Code,
                    version.VersionNo
                })
                .SingleOrDefaultAsync();
            if (data is null) return false;
            PriceListId = data.HeaderId;
            PriceListCode = data.Code;
            VersionNo = data.VersionNo;
        }
        else
        {
            var data = await (
                from version in db.PurchasePriceListVersions.AsNoTracking()
                join header in db.PurchasePriceLists.AsNoTracking()
                    on version.PurchasePriceListId equals header.Id
                where version.Id == VersionId &&
                    version.Status == PriceListVersionStatuses.Draft &&
                    header.IsActive &&
                    !header.IsDeleted
                select new
                {
                    HeaderId = header.Id,
                    header.Code,
                    version.VersionNo
                })
                .SingleOrDefaultAsync();
            if (data is null) return false;
            PriceListId = data.HeaderId;
            PriceListCode = data.Code;
            VersionNo = data.VersionNo;
        }
        return true;
    }

    private async Task LoadBatchAsync()
    {
        if (!BatchId.HasValue) return;
        var actorValue = User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(actorValue, out var actorId)) return;
        var batch = await db.PriceListImportBatches.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == BatchId.Value &&
                x.Kind == Kind &&
                x.PriceListVersionId == VersionId &&
                x.CreatedBy == actorId);
        if (batch is null) return;
        Batch = new BatchView(
            batch.Id,
            batch.Version,
            batch.FileName,
            batch.ContentHash,
            batch.RowCount,
            batch.ErrorCount,
            batch.WarningCount,
            batch.Status,
            batch.CreatedAt,
            batch.ExpiresAt);
        IEnumerable<PriceListImportRowResult> rows =
            JsonSerializer.Deserialize<List<PriceListImportRowResult>>(
                batch.RowsJson,
                JsonOptions) ?? [];
        if (!string.IsNullOrWhiteSpace(PreviewSearch))
        {
            var term = PreviewSearch.Trim();
            rows = rows.Where(x =>
                x.ProductCode.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase) ||
                x.UomCode.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase) ||
                (x.SupplierCode?.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase) ?? false) ||
                x.Errors.Any(error => error.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase)) ||
                x.Warnings.Any(warning => warning.Contains(
                    term,
                    StringComparison.OrdinalIgnoreCase)));
        }
        PreviewSort = NormalizeSort(PreviewSort);
        PreviewDirection = PreviewDirection.Equals(
            "desc",
            StringComparison.OrdinalIgnoreCase) ? "desc" : "asc";
        rows = ApplySort(
            rows,
            PreviewSort,
            PreviewDirection == "desc");
        TotalRows = rows.Count();
        TotalPages = Math.Max(
            1,
            (int)Math.Ceiling(TotalRows / (double)PageSize));
        PreviewPage = Math.Clamp(PreviewPage, 1, TotalPages);
        Rows = rows.Skip((PreviewPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
    }

    private static IEnumerable<PriceListImportRowResult> ApplySort(
        IEnumerable<PriceListImportRowResult> rows,
        string sort,
        bool descending)
    {
        Func<PriceListImportRowResult, object?> selector = sort switch
        {
            "supplier" => x => x.SupplierCode,
            "product" => x => x.ProductCode,
            "uom" => x => x.UomCode,
            "quantity" => x => x.MinimumQuantity,
            "price" => x => x.UnitPrice,
            "status" => x => x.IsValid,
            _ => x => x.RowNumber
        };
        return descending
            ? rows.OrderByDescending(selector).ThenByDescending(x => x.RowNumber)
            : rows.OrderBy(selector).ThenBy(x => x.RowNumber);
    }

    private static string NormalizeSort(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "supplier" => "supplier",
            "product" => "product",
            "uom" => "uom",
            "quantity" => "quantity",
            "price" => "price",
            "status" => "status",
            _ => "row"
        };

    public sealed record BatchView(
        Guid Id,
        long Version,
        string FileName,
        string ContentHash,
        int RowCount,
        int ErrorCount,
        int WarningCount,
        string Status,
        DateTime CreatedAt,
        DateTime ExpiresAt);
}
