using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Sales;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class PriceListServiceTests
{
    [Fact]
    public async Task Quotation_catalog_excludes_unpriced_products_invalid_dates_and_unavailable_quantity_tiers()
    {
        await using var db = CreateDatabase(); var seed = await SeedBaseAsync(db);
        var service = Service(db); var user = Principal(seed.User);
        var versionId = await CreateDraftAsync(service, user, PriceListKinds.Sales, seed.Currency.Id);
        Assert.True((await service.CreateItemAsync(user, new CreatePriceListItemCommand(PriceListKinds.Sales,
            versionId, seed.Product.Id, null, seed.Unit.Id, 5, 100, null, false))).Succeeded);
        var version = await db.SalesPriceListVersions.SingleAsync();
        Assert.True((await service.PublishVersionAsync(user, new PublishPriceListVersionCommand(
            PriceListKinds.Sales, versionId, version.Version, false))).Succeeded);
        var unpriced = new Product { Code = "UNPRICED", Name = "No listed price", UnitPrice = 150, IsActive = true, IsSellable = true };
        db.Products.Add(unpriced); db.ProductUoms.Add(new ProductUom { ProductId = unpriced.Id, UnitOfMeasureId = seed.Unit.Id,
            IsActive = true, IsCurrent = true, IsSalesUom = true }); await db.SaveChangesAsync();
        var quotation = new Quotation { SalesPriceListId = version.SalesPriceListId, QuotationDate = new DateTime(2026, 11, 5) };
        Assert.Empty(await (await QuotationPriceCatalog.QueryAsync(db, quotation, 1)).ToListAsync());
        var priced = Assert.Single(await (await QuotationPriceCatalog.QueryAsync(db, quotation, 5)).ToListAsync());
        Assert.Equal(seed.Product.Id, priced.ProductId); Assert.Equal(seed.Unit.Id, priced.UnitOfMeasureId);
        quotation.QuotationDate = new DateTime(2025, 12, 31);
        Assert.Empty(await (await QuotationPriceCatalog.QueryAsync(db, quotation, 5)).ToListAsync());
        quotation.QuotationDate = new DateTime(2026, 11, 5); seed.Unit.IsActive = false; await db.SaveChangesAsync();
        Assert.Empty(await (await QuotationPriceCatalog.QueryAsync(db, quotation, 5)).ToListAsync());
    }
}
