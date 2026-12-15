using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PriceLists;

[Authorize]
public sealed class CreateItemModel(
    ApplicationDbContext db,
    IPriceListService priceListService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty(SupportsGet = true)] public Guid VersionId { get; set; }
    [BindProperty] public ItemInput Input { get; set; } = new();
    public Guid PriceListId { get; private set; }
    public string PriceListCode { get; private set; } = string.Empty;
    public int VersionNo { get; private set; }
    public IReadOnlyList<ProductUomOption> ProductUoms { get; private set; } = [];
    public IReadOnlyList<SupplierProductOption> SupplierProducts { get; private set; } = [];
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    private string Resource => Kind == PriceListKinds.Sales
        ? PermissionResources.SalesPriceList
        : PermissionResources.PurchasePriceList;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadAsync()) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadAsync()) return NotFound();
        Guid? productId = null;
        Guid? productSupplierId = null;
        Guid unitId = Guid.Empty;
        if (Kind == PriceListKinds.Sales)
        {
            var option = ProductUoms.SingleOrDefault(
                x => x.ProductUomId == Input.ProductUomId);
            if (option is null)
            {
                ModelState.AddModelError(
                    "Input.ProductUomId",
                    "Sales Product UOM wajib dipilih.");
            }
            else
            {
                productId = option.ProductId;
                unitId = option.UnitOfMeasureId;
            }
        }
        else
        {
            var supplier = SupplierProducts.SingleOrDefault(
                x => x.ProductSupplierId == Input.ProductSupplierId);
            var option = ProductUoms.SingleOrDefault(
                x => x.ProductUomId == Input.ProductUomId);
            if (supplier is null)
            {
                ModelState.AddModelError(
                    "Input.ProductSupplierId",
                    "Supplier-Product wajib dipilih.");
            }
            if (option is null || supplier is not null &&
                option.ProductId != supplier.ProductId)
            {
                ModelState.AddModelError(
                    "Input.ProductUomId",
                    "Purchase Product UOM wajib sesuai Product.");
            }
            if (supplier is not null && option is not null)
            {
                productSupplierId = supplier.ProductSupplierId;
                unitId = option.UnitOfMeasureId;
            }
        }
        if (Input.UnitPrice == 0 && !Input.ConfirmZeroPrice)
        {
            ModelState.AddModelError(
                "Input.ConfirmZeroPrice",
                "Harga nol memerlukan konfirmasi.");
        }
        if (!ModelState.IsValid) return Page();

        var result = await priceListService.CreateItemAsync(
            User,
            new CreatePriceListItemCommand(
                Kind,
                VersionId,
                productId,
                productSupplierId,
                unitId,
                Input.MinimumQuantity,
                Input.UnitPrice,
                Input.InternalNote,
                Input.ConfirmZeroPrice),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] = "Item Draft berhasil ditambahkan.";
        return RedirectToPage(
            "/PriceLists/Version",
            new { kind = Kind, id = VersionId });
    }

    private async Task<bool> CanEditAsync()
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        return Kind.Length > 0 &&
            await permissionChecker.HasPermissionAsync(
                User,
                Resource,
                PermissionActions.Edit);
    }

    private async Task<bool> LoadAsync()
    {
        if (Kind == PriceListKinds.Sales)
        {
            var version = await (
                from item in db.SalesPriceListVersions.AsNoTracking()
                join header in db.SalesPriceLists.AsNoTracking()
                    on item.SalesPriceListId equals header.Id
                where item.Id == VersionId &&
                    item.Status == PriceListVersionStatuses.Draft &&
                    header.IsActive &&
                    !header.IsDeleted
                select new
                {
                    Version = item,
                    Header = header
                })
                .SingleOrDefaultAsync();
            if (version is null) return false;
            PriceListId = version.Header.Id;
            PriceListCode = version.Header.Code;
            VersionNo = version.Version.VersionNo;
        }
        else
        {
            var version = await (
                from item in db.PurchasePriceListVersions.AsNoTracking()
                join header in db.PurchasePriceLists.AsNoTracking()
                    on item.PurchasePriceListId equals header.Id
                where item.Id == VersionId &&
                    item.Status == PriceListVersionStatuses.Draft &&
                    header.IsActive &&
                    !header.IsDeleted
                select new
                {
                    Version = item,
                    Header = header
                })
                .SingleOrDefaultAsync();
            if (version is null) return false;
            PriceListId = version.Header.Id;
            PriceListCode = version.Header.Code;
            VersionNo = version.Version.VersionNo;
        }

        ProductUoms = await (
            from productUom in db.ProductUoms.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on productUom.ProductId equals product.Id
            join unit in db.UnitsOfMeasure.AsNoTracking()
                on productUom.UnitOfMeasureId equals unit.Id
            where productUom.IsCurrent &&
                productUom.IsActive &&
                product.IsActive &&
                unit.IsActive &&
                (Kind == PriceListKinds.Sales
                    ? productUom.IsSalesUom && product.IsSellable
                    : productUom.IsPurchaseUom && product.IsPurchasable)
            orderby product.Code, unit.Code
            select new ProductUomOption(
                productUom.Id,
                product.Id,
                unit.Id,
                product.Code,
                product.Name,
                unit.Code,
                unit.Name))
            .ToListAsync();
        if (Kind == PriceListKinds.Purchase)
        {
            SupplierProducts = await (
                from relation in db.ProductSuppliers.AsNoTracking()
                join product in db.Products.AsNoTracking()
                    on relation.ProductId equals product.Id
                join supplier in db.BusinessPartners.AsNoTracking()
                    on relation.BusinessPartnerId equals supplier.Id
                where relation.IsActive &&
                    product.IsActive &&
                    product.IsPurchasable &&
                    supplier.IsActive &&
                    (supplier.PartnerType == "Supplier" ||
                     supplier.PartnerType == "Both")
                orderby supplier.Code, product.Code
                select new SupplierProductOption(
                    relation.Id,
                    product.Id,
                    supplier.Id,
                    supplier.Code,
                    supplier.Name,
                    product.Code,
                    product.Name,
                    relation.SupplierProductCode))
                .ToListAsync();
        }
        return true;
    }

    public sealed class ItemInput
    {
        public Guid? ProductSupplierId { get; set; }
        public Guid? ProductUomId { get; set; }

        [Range(typeof(decimal), "0", "9999999999999")]
        public decimal MinimumQuantity { get; set; }

        [Range(typeof(decimal), "0", "9999999999999")]
        public decimal UnitPrice { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }

        public bool ConfirmZeroPrice { get; set; }
    }

    public sealed record ProductUomOption(
        Guid ProductUomId,
        Guid ProductId,
        Guid UnitOfMeasureId,
        string ProductCode,
        string ProductName,
        string UomCode,
        string UomName);

    public sealed record SupplierProductOption(
        Guid ProductSupplierId,
        Guid ProductId,
        Guid SupplierId,
        string SupplierCode,
        string SupplierName,
        string ProductCode,
        string ProductName,
        string? SupplierProductCode);
}
