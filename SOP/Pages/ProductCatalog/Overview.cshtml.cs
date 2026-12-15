using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.ProductCatalog;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "category";
    public Guid Id { get; private set; }
    public string TypeLabel { get; private set; } = string.Empty;
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public int PageSize { get; private set; }
    public IReadOnlyList<Field> Fields { get; private set; } = [];
    public IReadOnlyList<RelatedRow> Related { get; private set; } = [];
    public string RelationLabel { get; private set; } = "Product";
    public bool CanEdit { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Product, PermissionActions.View))
        {
            return Forbid();
        }
        Id = id;
        Type = Normalize(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Edit);
        var found = Type switch
        {
            "brand" => await LoadBrandAsync(id),
            "product-type" => await LoadProductTypeAsync(id),
            "uom-category" => await LoadUomCategoryAsync(id),
            "uom" => await LoadUomAsync(id),
            _ => await LoadCategoryAsync(id)
        };
        return found ? Page() : NotFound();
    }

    private async Task<bool> LoadCategoryAsync(Guid id)
    {
        var item = await db.ProductCategories.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        TypeLabel = "Product Category"; Code = item.Code; Title = item.Name; IsActive = item.IsActive;
        var parent = item.ParentId.HasValue
            ? await db.ProductCategories.AsNoTracking()
                .Where(x => x.Id == item.ParentId)
                .Select(x => new { x.Id, x.Code, x.Name }).FirstOrDefaultAsync()
            : null;
        Fields =
        [
            parent is null
                ? F("Parent", "Root")
                : RF("Parent", parent.Code + " · " + parent.Name,
                    "/ProductCatalog/Overview", "category", parent.Id),
            F("Deskripsi", item.Description)
        ];
        Related = await db.Products.AsNoTracking()
            .Where(x => x.CategoryId == id && x.IsActive).OrderBy(x => x.Code)
            .Select(x => new RelatedRow(x.Id, x.Code, x.Name, x.ProductType, x.TrackingType))
            .ToListAsync();
        return true;
    }

    private async Task<bool> LoadBrandAsync(Guid id)
    {
        var item = await db.ProductBrands.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        TypeLabel = "Brand"; Code = item.Code; Title = item.Name; IsActive = item.IsActive;
        Fields = [F("Deskripsi", item.Description)];
        Related = await db.Products.AsNoTracking()
            .Where(x => x.BrandId == id && x.IsActive).OrderBy(x => x.Code)
            .Select(x => new RelatedRow(x.Id, x.Code, x.Name, x.ProductType, x.TrackingType))
            .ToListAsync();
        return true;
    }

    private async Task<bool> LoadProductTypeAsync(Guid id)
    {
        var item = await db.ProductTypes.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        TypeLabel = "Product Type"; Code = item.Code; Title = item.Name; IsActive = item.IsActive;
        Fields =
        [
            F("Item Kind", item.AllowedItemKind ?? "Semua"),
            F("Sellable", item.DefaultSellable ? "Ya" : "Tidak"),
            F("Purchasable", item.DefaultPurchasable ? "Ya" : "Tidak"),
            F("Inventory Item", item.DefaultInventoryItem ? "Ya" : "Tidak")
        ];
        Related = await db.Products.AsNoTracking()
            .Where(x => x.ProductTypeMasterId == id && x.IsActive).OrderBy(x => x.Code)
            .Select(x => new RelatedRow(x.Id, x.Code, x.Name, x.ProductType, x.TrackingType))
            .ToListAsync();
        return true;
    }

    private async Task<bool> LoadUomCategoryAsync(Guid id)
    {
        var item = await db.UomCategories.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        TypeLabel = "UOM Category"; Code = item.Code; Title = item.Name; IsActive = item.IsActive;
        Fields = [F("Status", item.IsActive ? "Aktif" : "Tidak Aktif")];
        RelationLabel = "Unit of Measure";
        Related = await db.UnitsOfMeasure.AsNoTracking()
            .Where(x => x.UomCategoryId == id && x.IsActive).OrderBy(x => x.Code)
            .Select(x => new RelatedRow(
                x.Id, x.Code, x.Name, x.Symbol,
                x.DecimalPrecision + " digit"))
            .ToListAsync();
        return true;
    }

    private async Task<bool> LoadUomAsync(Guid id)
    {
        var item = await db.UnitsOfMeasure.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id);
        if (item is null) return false;
        var category = await db.UomCategories.AsNoTracking()
            .Where(x => x.Id == item.UomCategoryId)
            .Select(x => new { x.Id, x.Code, x.Name }).SingleAsync();
        TypeLabel = "Unit of Measure"; Code = item.Code; Title = item.Name; IsActive = item.IsActive;
        Fields =
        [
            RF("Category", category.Code + " · " + category.Name,
                "/ProductCatalog/Overview", "uom-category", category.Id),
            F("Simbol", item.Symbol),
            F("Digit Decimal", item.DecimalPrecision.ToString()),
            F("Izinkan Pecahan", item.AllowFraction ? "Ya" : "Tidak"),
            F("Reference UOM", item.IsReferenceUom ? "Ya" : "Tidak"),
            F("Factor", item.FactorToReference?.ToString("0.############") ?? "Product-specific")
        ];
        RelationLabel = "Product";
        Related = await (
            from productUom in db.ProductUoms.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on productUom.ProductId equals product.Id
            where productUom.UnitOfMeasureId == id && productUom.IsCurrent
            orderby product.Code
            select new RelatedRow(
                product.Id, product.Code, product.Name,
                productUom.IsBaseUom ? "Base UOM" : "Conversion",
                productUom.ConversionFactorToBase.ToString("0.############")))
            .ToListAsync();
        return true;
    }

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "brand" => "brand", "product-type" => "product-type",
        "uom-category" => "uom-category", "uom" => "uom", _ => "category"
    };

    private static Field F(string label, object? value)
        => new(label, value?.ToString() ?? "-");

    private static Field RF(
        string label,
        object? value,
        string targetPage,
        string targetType,
        Guid targetId)
        => new(label, value?.ToString() ?? "-", targetPage, targetType, targetId);

    public sealed record Field(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null);
    public sealed record RelatedRow(
        Guid Id, string Code, string Name, string Category, string Summary);
}
