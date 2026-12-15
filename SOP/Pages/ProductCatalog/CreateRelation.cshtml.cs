using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.ProductCatalog;

public sealed class CreateRelationModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid ProductId { get; set; }
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "uom";
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty] public RelationInput Input { get; set; } = new();
    public string ProductCode { get; private set; } = string.Empty;
    public string ProductName { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public IReadOnlyList<Option> Units { get; private set; } = [];
    public IReadOnlyList<Option> ProductUoms { get; private set; } = [];
    public IReadOnlyList<Option> Suppliers { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (ParentId.HasValue) ProductId = ParentId.Value;
        if (!string.IsNullOrWhiteSpace(ParentType)) Type = ParentType;
        return await LoadAsync() ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadAsync()) return NotFound();

        var value = Input.Value?.Trim() ?? string.Empty;
        switch (Type)
        {
            case "identifier":
                if (ProductUoms.All(x => x.Id != Input.RelatedId))
                    ModelState.AddModelError("Input.RelatedId", "Product UOM tidak valid.");
                if (value.Length == 0)
                    ModelState.AddModelError("Input.Value", "Nilai identifier wajib diisi.");
                if (await db.ProductIdentifiers.AnyAsync(x => x.Value == value))
                    ModelState.AddModelError("Input.Value", "Identifier sudah digunakan.");
                break;
            case "supplier":
                if (Suppliers.All(x => x.Id != Input.RelatedId))
                    ModelState.AddModelError("Input.RelatedId", "Supplier tidak valid.");
                if (ProductUoms.All(x => x.Id != Input.ProductUomId))
                    ModelState.AddModelError("Input.ProductUomId", "Purchase UOM tidak valid.");
                if (await db.ProductSuppliers.AnyAsync(x =>
                        x.ProductId == ProductId &&
                        x.BusinessPartnerId == Input.RelatedId))
                    ModelState.AddModelError("Input.RelatedId", "Supplier sudah terhubung.");
                break;
            default:
                if (Units.All(x => x.Id != Input.RelatedId))
                    ModelState.AddModelError("Input.RelatedId", "UOM tidak valid.");
                if (await db.ProductUoms.AnyAsync(x =>
                        x.ProductId == ProductId &&
                        x.UnitOfMeasureId == Input.RelatedId &&
                        x.IsCurrent))
                    ModelState.AddModelError("Input.RelatedId", "UOM aktif sudah terhubung.");
                break;
        }
        if (!ModelState.IsValid) return Page();

        Guid entityId;
        string tab;
        if (Type == "identifier")
        {
            var identifier = new ProductIdentifier
            {
                ProductId = ProductId,
                ProductUomId = Input.RelatedId,
                IdentifierType = Input.IdentifierType,
                Value = value,
                IsPrimary = Input.IsPrimary
            };
            db.ProductIdentifiers.Add(identifier);
            entityId = identifier.Id; tab = "relation-identifier";
        }
        else if (Type == "supplier")
        {
            var supplier = new ProductSupplier
            {
                ProductId = ProductId,
                BusinessPartnerId = Input.RelatedId,
                ProductUomId = Input.ProductUomId,
                SupplierProductCode = Clean(value),
                LeadTimeDays = Input.LeadTimeDays,
                MinimumOrderQuantity = Input.Quantity,
                Priority = Input.Priority,
                IsPreferred = Input.IsPrimary
            };
            db.ProductSuppliers.Add(supplier);
            entityId = supplier.Id; tab = "relation-supplier";
        }
        else
        {
            var productUom = new ProductUom
            {
                ProductId = ProductId,
                UnitOfMeasureId = Input.RelatedId,
                ConversionFactorToBase = Input.Factor,
                IsSalesUom = Input.IsSales,
                IsPurchaseUom = Input.IsPurchase,
                IsInventoryUom = Input.IsInventory
            };
            db.ProductUoms.Add(productUom);
            entityId = productUom.Id; tab = "relation-uom";
        }
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync() : null;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException exception) when (Type == "identifier" && DatabaseFailure.IsUniqueViolation(exception))
        {
            if (transaction is not null) await transaction.RollbackAsync();
            foreach (var entry in db.ChangeTracker.Entries<ProductIdentifier>().Where(x => x.Entity.Id == entityId))
                entry.State = EntityState.Detached;
            ModelState.AddModelError("Input.Value", "Identifier sudah digunakan.");
            return Page();
        }
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Product, entityId.ToString(),
            $"menambah {Title} pada product {ProductCode}.");
        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = SOP.Localization.UiText.Get("{0} added.", SOP.Localization.UiText.Get(Title));
        return RedirectToPage(
            "/MasterData/Overview", null,
            new { type = "product", id = ProductId }, tab);
    }

    private async Task<bool> LoadAsync()
    {
        Type = Type.Trim().ToLowerInvariant() switch
        {
            "identifier" => "identifier", "supplier" => "supplier", _ => "uom"
        };
        Title = Type switch
        {
            "identifier" => "Product Identifier",
            "supplier" => "Product Supplier",
            _ => "UOM & Konversi"
        };
        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == ProductId && x.IsActive);
        if (product is null) return false;
        ProductCode = product.Code; ProductName = product.Name;
        Units = await db.UnitsOfMeasure.AsNoTracking()
            .Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        ProductUoms = await (
            from productUom in db.ProductUoms.AsNoTracking()
            join unit in db.UnitsOfMeasure.AsNoTracking()
                on productUom.UnitOfMeasureId equals unit.Id
            where productUom.ProductId == ProductId &&
                  productUom.IsCurrent && productUom.IsActive
            orderby unit.Code
            select new Option(productUom.Id, unit.Code, unit.Name))
            .ToListAsync();
        Suppliers = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive &&
                        (x.PartnerType == "Supplier" || x.PartnerType == "Both"))
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name)).ToListAsync();
        return true;
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.Create);

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed class RelationInput
    {
        public Guid RelatedId { get; set; }
        public Guid ProductUomId { get; set; }
        [MaxLength(100)] public string? Value { get; set; }
        [Required] public string IdentifierType { get; set; } = "Barcode";
        [Range(typeof(decimal), "0.000000000001", "999999999999")]
        public decimal Factor { get; set; } = 1;
        [Range(typeof(decimal), "0", "999999999999")]
        public decimal Quantity { get; set; }
        [Range(0, 3650)] public int LeadTimeDays { get; set; }
        [Range(1, 9999)] public int Priority { get; set; } = 1;
        public bool IsPrimary { get; set; }
        public bool IsSales { get; set; } = true;
        public bool IsPurchase { get; set; } = true;
        public bool IsInventory { get; set; } = true;
    }

    public sealed record Option(Guid Id, string Code, string Name);
}
