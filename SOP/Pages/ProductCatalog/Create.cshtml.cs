using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPAPPLICATION.MasterData;

namespace SOP.Pages.ProductCatalog;

public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit,
    IOperationalMasterService operationalMasterService) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "category";
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty] public CatalogInput Input { get; set; } = new();
    public string Title { get; private set; } = string.Empty;
    public IReadOnlyList<Option> ParentCategories { get; private set; } = [];
    public IReadOnlyList<Option> UomCategories { get; private set; } = [];
    public bool IsEdit => Id.HasValue;
    public long ExpectedVersion { get; private set; }
    public string RealtimeResource => Type switch
    {
        "brand" => RealtimeExtendedMutationService.ProductBrandResource,
        "product-type" => RealtimeExtendedMutationService.ProductTypeResource,
        "uom-category" => RealtimeExtendedMutationService.UomCategoryResource,
        "uom" => RealtimeExtendedMutationService.UnitOfMeasureResource,
        _ => RealtimeExtendedMutationService.ProductCategoryResource
    };

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanWriteAsync()) return Forbid();
        await LoadAsync();
        if (Id.HasValue)
        {
            if (!await LoadItemAsync(Id.Value)) return NotFound();
        }
        else
        {
            Input.Code = await PeekCodeAsync();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanWriteAsync()) return Forbid();
        await LoadAsync();
        if (Id.HasValue)
        {
            if (!ModelState.IsValid)
            {
                Input.Code = await LoadCodeAsync(Id.Value) ?? string.Empty;
                return Page();
            }
            var result = await operationalMasterService.UpdateProductCatalogAsync(
                new UpdateProductCatalogCommand(
                    Type, Id.Value, Input.Name, Input.RelatedId, Input.Description,
                    Input.ItemKind, Input.IsSellable, Input.IsPurchasable,
                    Input.IsInventoryItem, Input.Symbol, Input.DecimalPrecision,
                    Input.AllowFraction, Input.IsReference, Input.Factor,
                    Input.IsActive), User);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors ?? []) ModelState.AddModelError(string.Empty, error);
                Input.Code = await LoadCodeAsync(Id.Value) ?? string.Empty;
                return Page();
            }
            TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} updated.", SOP.Localization.UiText.Get(Title), result.Code);
            return RedirectToPage("/ProductCatalog/Overview", new { type = Type, id = Id });
        }

        Input.Code = await PeekCodeAsync();
        if (Type == "uom" &&
            UomCategories.All(x => x.Id != Input.RelatedId))
        {
            ModelState.AddModelError("Input.RelatedId", "UOM Category tidak valid.");
        }
        if (!ModelState.IsValid) return Page();

        Input.Code = await NextCodeAsync();
        Guid id;
        switch (Type)
        {
            case "brand":
                var brand = new ProductBrand
                {
                    Code = Input.Code,
                    Name = Input.Name.Trim(),
                    Description = Clean(Input.Description),
                    IsActive = Input.IsActive
                };
                db.ProductBrands.Add(brand);
                id = brand.Id;
                break;
            case "product-type":
                var productType = new ProductTypeMaster
                {
                    Code = Input.Code,
                    Name = Input.Name.Trim(),
                    AllowedItemKind = Input.ItemKind,
                    DefaultSellable = Input.IsSellable,
                    DefaultPurchasable = Input.IsPurchasable,
                    DefaultInventoryItem = Input.IsInventoryItem,
                    IsActive = Input.IsActive
                };
                db.ProductTypes.Add(productType);
                id = productType.Id;
                break;
            case "uom-category":
                var category = new UomCategory
                {
                    Code = Input.Code,
                    Name = Input.Name.Trim(),
                    IsActive = Input.IsActive
                };
                db.UomCategories.Add(category);
                id = category.Id;
                break;
            case "uom":
                var unit = new UnitOfMeasure
                {
                    UomCategoryId = Input.RelatedId!.Value,
                    Code = Input.Code,
                    Name = Input.Name.Trim(),
                    Symbol = Input.Symbol.Trim(),
                    DecimalPrecision = Input.DecimalPrecision,
                    AllowFraction = Input.AllowFraction,
                    IsReferenceUom = Input.IsReference,
                    FactorToReference = Input.IsReference ? 1 : Input.Factor,
                    IsActive = Input.IsActive
                };
                db.UnitsOfMeasure.Add(unit);
                id = unit.Id;
                break;
            default:
                var productCategory = new ProductCategory
                {
                    ParentId = Input.RelatedId,
                    Code = Input.Code,
                    Name = Input.Name.Trim(),
                    Description = Clean(Input.Description),
                    IsActive = Input.IsActive
                };
                db.ProductCategories.Add(productCategory);
                id = productCategory.Id;
                break;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Product, id.ToString(),
            $"membuat {Title} {Input.Code}.");
        TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} added.", SOP.Localization.UiText.Get(Title), Input.Code);
        return RedirectToPage("/ProductCatalog/Index", new { type = Type });
    }

    private async Task LoadAsync()
    {
        Type = Normalize(Type);
        Title = Type switch
        {
            "brand" => "Brand",
            "product-type" => "Product Type",
            "uom-category" => "UOM Category",
            "uom" => "Unit of Measure",
            _ => "Product Category"
        };
        ParentCategories = await db.ProductCategories.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        UomCategories = await db.UomCategories.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Create);

    private Task<bool> CanWriteAsync() => Id.HasValue
        ? permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Edit)
        : CanCreateAsync();

    private async Task<bool> LoadItemAsync(Guid id)
    {
        switch (Type)
        {
            case "brand":
                var brand = await db.ProductBrands.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
                if (brand is null) return false;
                ExpectedVersion = brand.Version;
                Input = new CatalogInput { Code = brand.Code, Name = brand.Name, Description = brand.Description, IsActive = brand.IsActive };
                return true;
            case "product-type":
                var productType = await db.ProductTypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
                if (productType is null) return false;
                ExpectedVersion = productType.Version;
                Input = new CatalogInput { Code = productType.Code, Name = productType.Name, ItemKind = productType.AllowedItemKind ?? "Stock", IsSellable = productType.DefaultSellable, IsPurchasable = productType.DefaultPurchasable, IsInventoryItem = productType.DefaultInventoryItem, IsActive = productType.IsActive };
                return true;
            case "uom-category":
                var uomCategory = await db.UomCategories.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
                if (uomCategory is null) return false;
                ExpectedVersion = uomCategory.Version;
                Input = new CatalogInput { Code = uomCategory.Code, Name = uomCategory.Name, IsActive = uomCategory.IsActive };
                return true;
            case "uom":
                var unit = await db.UnitsOfMeasure.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
                if (unit is null) return false;
                ExpectedVersion = unit.Version;
                Input = new CatalogInput { Code = unit.Code, Name = unit.Name, RelatedId = unit.UomCategoryId, Symbol = unit.Symbol, DecimalPrecision = unit.DecimalPrecision, AllowFraction = unit.AllowFraction, IsReference = unit.IsReferenceUom, Factor = unit.FactorToReference, IsActive = unit.IsActive };
                return true;
            default:
                var category = await db.ProductCategories.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
                if (category is null) return false;
                ExpectedVersion = category.Version;
                Input = new CatalogInput { Code = category.Code, Name = category.Name, RelatedId = category.ParentId, Description = category.Description, IsActive = category.IsActive };
                return true;
        }
    }

    private async Task<string?> LoadCodeAsync(Guid id) => Type switch
    {
        "brand" => await db.ProductBrands.Where(x => x.Id == id).Select(x => x.Code).SingleOrDefaultAsync(),
        "product-type" => await db.ProductTypes.Where(x => x.Id == id).Select(x => x.Code).SingleOrDefaultAsync(),
        "uom-category" => await db.UomCategories.Where(x => x.Id == id).Select(x => x.Code).SingleOrDefaultAsync(),
        "uom" => await db.UnitsOfMeasure.Where(x => x.Id == id).Select(x => x.Code).SingleOrDefaultAsync(),
        _ => await db.ProductCategories.Where(x => x.Id == id).Select(x => x.Code).SingleOrDefaultAsync()
    };

    private Task<string> PeekCodeAsync()
    {
        var definition = CodeDefinition();
        return codeService.PeekCodeAsync(definition.Type, definition.Prefix, definition.Length);
    }

    private Task<string> NextCodeAsync()
    {
        var definition = CodeDefinition();
        return codeService.NextCodeAsync(definition.Type, definition.Prefix, definition.Length);
    }

    private (string Type, string Prefix, int Length) CodeDefinition() => Type switch
    {
        "brand" => ("PRODUCT_BRAND", "PB", 4),
        "product-type" => ("PRODUCT_TYPE", "PT", 4),
        "uom-category" => ("UOM_CATEGORY", "UC", 4),
        "uom" => ("UOM", "UOM", 3),
        _ => ("PRODUCT_CATEGORY", "PC", 4)
    };

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "brand" => "brand", "product-type" => "product-type",
        "uom-category" => "uom-category", "uom" => "uom", _ => "category"
    };

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed class CatalogInput
    {
        public string Code { get; set; } = string.Empty;
        [Required(ErrorMessage = "Nama wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        public Guid? RelatedId { get; set; }
        [MaxLength(1000)]
        public string? Description { get; set; }
        [Required] public string ItemKind { get; set; } = "Stock";
        public bool IsSellable { get; set; } = true;
        public bool IsPurchasable { get; set; } = true;
        public bool IsInventoryItem { get; set; } = true;
        [MaxLength(20)]
        public string Symbol { get; set; } = string.Empty;
        [Range(0, 9)] public int DecimalPrecision { get; set; }
        public bool AllowFraction { get; set; }
        public bool IsReference { get; set; }
        public bool IsActive { get; set; } = true;
        [Range(typeof(decimal), "0.000000000001", "999999999999")]
        public decimal? Factor { get; set; } = 1;
    }

    public sealed record Option(Guid Id, string Code, string Name);
}
