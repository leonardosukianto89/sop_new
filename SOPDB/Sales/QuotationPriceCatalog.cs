using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Sales;

/// <summary>Uses the same dated version and quantity tiers as quotation pricing.</summary>
public static class QuotationPriceCatalog
{
    public static async Task<IQueryable<PricedSalesUom>> QueryAsync(ApplicationDbContext db,
        Quotation quotation, decimal quantity, CancellationToken token = default)
    {
        var date = DateOnly.FromDateTime(quotation.QuotationDate);
        var versionId = quotation.SalesPriceListId.HasValue
            ? await db.SalesPriceListVersions.AsNoTracking().Where(x =>
                x.SalesPriceListId == quotation.SalesPriceListId && x.Status == PriceListVersionStatuses.Published &&
                x.ValidFrom <= date && x.ValidTo >= date).OrderByDescending(x => x.VersionNo)
                .Select(x => (Guid?)x.Id).FirstOrDefaultAsync(token) : null;
        var usesList = quotation.SalesPriceListId.HasValue;
        return from productUom in db.ProductUoms.AsNoTracking()
               join product in db.Products.AsNoTracking() on productUom.ProductId equals product.Id
               join uom in db.UnitsOfMeasure.AsNoTracking() on productUom.UnitOfMeasureId equals uom.Id
               where product.IsActive && product.IsSellable &&
                   productUom.IsActive && productUom.IsCurrent && productUom.IsSalesUom &&
                   uom.IsActive &&
                   (!usesList && product.UnitPrice >= 0 || usesList && versionId.HasValue &&
                       db.SalesPriceListItems.Any(price => price.SalesPriceListVersionId == versionId &&
                           price.ProductId == product.Id && price.UnitOfMeasureId == uom.Id &&
                           price.MinimumQuantity <= quantity && price.UnitPrice >= 0))
               select new PricedSalesUom { ProductId = product.Id, ProductCode = product.Code,
                   ProductName = product.Name, UnitOfMeasureId = uom.Id, UnitCode = uom.Code };
    }
}

public sealed class PricedSalesUom
{
    public Guid ProductId { get; init; }
    public string ProductCode { get; init; } = "";
    public string ProductName { get; init; } = "";
    public Guid UnitOfMeasureId { get; init; }
    public string UnitCode { get; init; } = "";
}
