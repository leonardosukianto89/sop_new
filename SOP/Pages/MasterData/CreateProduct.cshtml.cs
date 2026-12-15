using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class CreateProductModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit,
    IFieldAccessService fieldAccess,
    RuntimeFormFields? runtimeFields = null) : PageModel
{
    [BindProperty] public ProductInput Input { get; set; } = new();
    [BindProperty] public Dictionary<string, string[]> CustomFields { get; set; } = new();
    public RuntimeFieldPanel ProductFields { get; private set; } = new("Create", null, []);
    private RuntimeFormFields Runtime => runtimeFields ?? RuntimeFormFields.CreateDefault(db, permissionChecker, fieldAccess);
    public IReadOnlyList<Option> Categories { get; private set; } = [];
    public IReadOnlyList<Option> Brands { get; private set; } = [];
    public IReadOnlyList<ProductTypeOption> ProductTypes { get; private set; } = [];
    public IReadOnlyList<UomOption> Units { get; private set; } = [];
    public IReadOnlyList<Option> Colors { get; private set; } = [];
    public IReadOnlyList<Option> DistributionGroups { get; private set; } = [];
    public FieldAccessPolicy Policy { get; private set; } = new(new Dictionary<string, FieldAccessRule>());

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        Input.Code = await codeService.PeekCodeAsync("PRODUCT", "PR", 4);
        await LoadCustomFieldsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        Input.Code = await codeService.PeekCodeAsync("PRODUCT", "PR", 4);
        if (Categories.All(x => x.Id != Input.CategoryId))
            ModelState.AddModelError("Input.CategoryId", "Product Category tidak valid.");
        if (Brands.All(x => x.Id != Input.BrandId))
            ModelState.AddModelError("Input.BrandId", "Brand tidak valid.");
        if (ProductTypes.All(x => x.Id != Input.ProductTypeMasterId))
            ModelState.AddModelError("Input.ProductTypeMasterId", "Product Type tidak valid.");
        if (Input.ColorId.HasValue &&
            (!Policy.CanEdit("colorId") || Colors.All(x => x.Id != Input.ColorId)))
            ModelState.AddModelError("Input.ColorId", "Referensi tidak valid: Warna");
        if (Input.DistributionGroupId.HasValue &&
            (!Policy.CanEdit("distributionGroupId") || DistributionGroups.All(x => x.Id != Input.DistributionGroupId)))
            ModelState.AddModelError("Input.DistributionGroupId", "Referensi tidak valid: Kelompok Barang");
        var selectedUnit = Units.SingleOrDefault(x => x.Id == Input.BaseUomId);
        if (selectedUnit is null)
            ModelState.AddModelError("Input.BaseUomId", "Base UOM tidak valid.");
        if (Input.ProductType != "Stock" && Input.TrackingType != "None")
        {
            ModelState.AddModelError(
                "Input.TrackingType",
                "Product NonStock atau Service harus menggunakan tracking None.");
        }
        var bound = await Runtime.BindAsync(User, PermissionResources.Product, CustomFields);
        foreach (var error in bound.Errors) ModelState.AddModelError("", error);
        if (!ModelState.IsValid)
        {
            await LoadCustomFieldsAsync();
            return Page();
        }

        var product = new Product
        {
            Code = Input.Code,
            Name = Input.Name.Trim(),
            CategoryId = Input.CategoryId,
            BrandId = Input.BrandId,
            ProductTypeMasterId = Input.ProductTypeMasterId,
            ColorId = Input.ColorId,
            DistributionGroupId = Input.DistributionGroupId,
            ProductType = Input.ProductType,
            DefaultUom = selectedUnit!.Code,
            TrackingType = Input.TrackingType,
            ValuationMethod = Input.IsInventoryItem ? Input.ValuationMethod : "None",
            PickingStrategy = Input.IsInventoryItem ? Input.PickingStrategy : "None",
            Description = Input.Description?.Trim(),
            UnitPrice = Input.UnitPrice,
            IsSellable = Input.IsSellable,
            IsPurchasable = Input.IsPurchasable,
            IsInventoryItem = Input.IsInventoryItem,
            IsActive = Input.IsActive
        };
        IReadOnlyList<string> customErrors = [];
        await using (var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable) : null)
        {
            var custom = await new CustomFieldRuntimeService(db, fieldAccess, permissionChecker)
                .PrepareMutationAsync(User, PermissionResources.Product, product.Id, bound.Json, "{}",
                    product.IsActive, PermissionActions.Create);
            if (!custom.Succeeded) customErrors = custom.Errors;
            else
            {
                Input.Code = product.Code = await codeService.NextCodeAsync("PRODUCT", "PR", 4);
                product.CustomData = custom.NormalizedJson;
                db.Products.Add(product);
                db.ProductUoms.Add(new ProductUom
                {
                    ProductId = product.Id,
                    UnitOfMeasureId = selectedUnit.Id,
                    ConversionFactorToBase = 1,
                    IsBaseUom = true,
                    IsSalesUom = Input.IsSellable,
                    IsPurchaseUom = Input.IsPurchasable,
                    IsInventoryUom = Input.IsInventoryItem
                });
                await audit.WriteAsync(User, "CREATE", PermissionResources.Product, product.Id.ToString(),
                    $"membuat product {product.Code}.", after: new { product.Id, product.Code, product.Version,
                        CustomFields = JsonNode.Parse(product.CustomData) }, retainFullPayload: true);
                if (transaction is not null) await transaction.CommitAsync();
            }
        }
        if (customErrors.Count > 0)
        {
            db.ChangeTracker.Clear();
            foreach (var error in customErrors) ModelState.AddModelError("", error);
            await LoadCustomFieldsAsync();
            return Page();
        }
        TempData["Success"] = $"Product {product.Code} berhasil ditambahkan.";
        return RedirectToPage("/MasterData/Index", new { type = "product" });
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Create);

    private async Task LoadCustomFieldsAsync() => ProductFields = await Runtime.BuildCustomAsync(User,
        PermissionResources.Product, "Create", "{}", Guid.Empty,
        JsonSerializer.SerializeToNode(Input, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject(), CustomFields);

    private async Task LoadOptionsAsync()
    {
        Policy = await fieldAccess.GetPolicyAsync(User, PermissionResources.Product);
        if (Policy.CanEdit("colorId"))
            Colors = await db.DistributionReferences.AsNoTracking()
                .Where(x => x.Kind == "Color" && x.IsActive).OrderBy(x => x.Code)
                .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        if (Policy.CanEdit("distributionGroupId"))
            DistributionGroups = await db.DistributionReferences.AsNoTracking()
                .Where(x => x.Kind == "ProductGroup" && x.IsActive).OrderBy(x => x.Code)
                .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        Categories = await db.ProductCategories.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        Brands = await db.ProductBrands.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        ProductTypes = await db.ProductTypes.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new ProductTypeOption(
                x.Id, x.Code, x.Name, x.AllowedItemKind,
                x.DefaultSellable, x.DefaultPurchasable, x.DefaultInventoryItem))
            .ToListAsync();
        Units = await db.UnitsOfMeasure.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new UomOption(x.Id, x.Code, x.Name, x.Symbol))
            .ToListAsync();
    }

    public sealed class ProductInput
    {
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama product wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        public Guid CategoryId { get; set; }
        public Guid BrandId { get; set; }
        public Guid ProductTypeMasterId { get; set; }
        public Guid? ColorId { get; set; }
        public Guid? DistributionGroupId { get; set; }
        public Guid BaseUomId { get; set; }

        [Required]
        [RegularExpression(
            "^(Stock|NonStock|Service)$",
            ErrorMessage = "Tipe product tidak valid.")]
        public string ProductType { get; set; } = "Stock";

        [Required]
        [RegularExpression(
            "^(None|Lot|Serial)$",
            ErrorMessage = "Tipe tracking tidak valid.")]
        public string TrackingType { get; set; } = "None";

        [Required] public string ValuationMethod { get; set; } = "FIFO";
        [Required] public string PickingStrategy { get; set; } = "FIFO";
        [MaxLength(1000)] public string? Description { get; set; }
        public bool IsSellable { get; set; } = true;
        public bool IsPurchasable { get; set; } = true;
        public bool IsInventoryItem { get; set; } = true;
        public bool IsActive { get; set; } = true;

        [Range(
            typeof(decimal),
            "0",
            "9999999999999999",
            ErrorMessage = "Harga tidak boleh negatif.")]
        public decimal UnitPrice { get; set; }
    }

    public sealed record Option(Guid Id, string Code, string Name);
    public sealed record ProductTypeOption(
        Guid Id, string Code, string Name, string? ItemKind,
        bool Sellable, bool Purchasable, bool InventoryItem);
    public sealed record UomOption(Guid Id, string Code, string Name, string Symbol);
}
