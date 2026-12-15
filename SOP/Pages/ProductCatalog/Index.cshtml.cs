using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.ProductCatalog;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "category";
    public string Title { get; private set; } = string.Empty;
    public string CreateLabel { get; private set; } = string.Empty;
    public int PageSize { get; private set; }
    public IReadOnlyList<CatalogRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Product, PermissionActions.View))
        {
            return Forbid();
        }

        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        (Title, CreateLabel) = Type switch
        {
            "brand" => ("Brand", "Tambah Brand"),
            "product-type" => ("Product Type", "Tambah Product Type"),
            "uom-category" => ("UOM Category", "Tambah UOM Category"),
            "uom" => ("Unit of Measure", "Tambah UOM"),
            _ => ("Product Category", "Tambah Product Category")
        };

        Items = Type switch
        {
            "brand" => await db.ProductBrands.AsNoTracking()
                .OrderBy(x => x.Code)
                .Select(x => new CatalogRow(
                    x.Id, x.Code, x.Name, "Brand", x.Description ?? "-", x.IsActive))
                .ToListAsync(),
            "product-type" => await db.ProductTypes.AsNoTracking()
                .OrderBy(x => x.Code)
                .Select(x => new CatalogRow(
                    x.Id, x.Code, x.Name, x.AllowedItemKind ?? "Semua",
                    (x.DefaultInventoryItem ? "Inventory" : "Non-inventory") +
                    (x.DefaultSellable ? " · Sellable" : ""), x.IsActive))
                .ToListAsync(),
            "uom-category" => await db.UomCategories.AsNoTracking()
                .OrderBy(x => x.Code)
                .Select(x => new CatalogRow(
                    x.Id, x.Code, x.Name, "UOM Category", "-", x.IsActive))
                .ToListAsync(),
            "uom" => await (
                from unit in db.UnitsOfMeasure.AsNoTracking()
                join category in db.UomCategories.AsNoTracking()
                    on unit.UomCategoryId equals category.Id
                orderby unit.Code
                select new CatalogRow(
                    unit.Id, unit.Code, unit.Name, category.Name,
                    unit.Symbol + " · " + unit.DecimalPrecision + " digit", unit.IsActive))
                .ToListAsync(),
            _ => await db.ProductCategories.AsNoTracking()
                .OrderBy(x => x.Code)
                .Select(x => new CatalogRow(
                    x.Id, x.Code, x.Name, "Product Category",
                    x.Description ?? "-", x.IsActive))
                .ToListAsync()
        };
        return Page();
    }

    public async Task<bool> CanCreateAsync()
        => await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Create);

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "brand" => "brand",
        "product-type" => "product-type",
        "uom-category" => "uom-category",
        "uom" => "uom",
        _ => "category"
    };

    public sealed record CatalogRow(
        Guid Id, string Code, string Name, string Category, string Summary,
        bool IsActive);
}
