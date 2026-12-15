using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Sales;

internal sealed record DirectSalesDraftLine(Product Product, Guid? UomId, decimal Quantity,
    decimal Price, decimal DiscountPercent, decimal Discount, decimal TaxPercent, decimal Tax, decimal Total,
    IReadOnlyList<Guid> SerialUnitIds, Guid? LotId);

internal static class DirectSalesDraft
{
    internal static async Task<List<DirectSalesDraftLine>> BuildAsync(ApplicationDbContext db, IPermissionChecker permissions,
        AuditService audit, ClaimsPrincipal principal, string resource, Guid customerId, Guid currencyId,
        Guid? priceListId, Guid? termId, Guid? warehouseId, Guid? branchId, DateOnly date, decimal rate,
        IReadOnlyList<DirectSalesLineCommand> inputs, CancellationToken token)
    {
        if (date == default || rate <= 0 || inputs is null || inputs.Count is < 1 or > 100)
            throw new InvalidOperationException("Check the date, exchange rate and order lines (one to one hundred).");
        var customer = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId && x.IsActive &&
            (x.PartnerType == "Customer" || x.PartnerType == "Both"), token);
        if (customer is null) throw new InvalidOperationException("Select an active customer within your access scope.");
        var currency = await db.Currencies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == currencyId && x.IsActive &&
            !x.IsDeleted && x.IsSalesEnabled, token);
        if (currency is null) throw new InvalidOperationException("Select an active sales currency.");
        if (priceListId.HasValue && !await db.SalesPriceLists.AnyAsync(x => x.Id == priceListId && x.CurrencyId == currencyId &&
                x.IsActive && !x.IsDeleted, token)) throw new InvalidOperationException("Sales Price List wajib aktif dan memakai currency Sales Order.");
        if (termId.HasValue && !await db.PaymentTerms.AnyAsync(x => x.Id == termId && x.IsActive && !x.IsDeleted &&
                (x.AppliesTo == "Sales" || x.AppliesTo == "Both"), token)) throw new InvalidOperationException("Payment Term wajib aktif dan berlaku untuk Sales.");
        if (warehouseId.HasValue)
        {
            var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == warehouseId && x.IsActive, token)
                ?? throw new InvalidOperationException("Select an active warehouse within your access scope.");
            if (branchId.HasValue && warehouse.BranchId != branchId) throw new InvalidOperationException("The warehouse must belong to the selected branch.");
            branchId = warehouse.BranchId;
        }
        if (branchId.HasValue && !await db.Branches.AnyAsync(x => x.Id == branchId && x.IsActive, token))
            throw new InvalidOperationException("Select an active branch.");
        if (!await RecordScopeGuard.AllowsAsync(db, principal, resource, PermissionActions.Create, branchId,
                warehouseId, Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!), token))
            throw new InvalidOperationException("The branch or warehouse is outside your permitted scope.");
        var results = new List<DirectSalesDraftLine>();
        var seenUnits = new HashSet<Guid>();
        foreach (var input in inputs)
        {
            if (input.Quantity <= 0 || input.Quantity > 100000000 || decimal.Round(input.Quantity, 4) != input.Quantity ||
                input.DiscountPercent is < 0 or > 100 || input.TaxPercent is < 0 or > 100)
                throw new InvalidOperationException("Check line quantity, discount and tax (0 to 100%). Quantity supports four decimal places.");
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.ProductId && x.IsActive && x.IsSellable, token)
                ?? throw new InvalidOperationException("Product wajib aktif dan sellable.");
            if (product.IsInventoryItem && product.TrackingType == "Serial" && input.Quantity != decimal.Truncate(input.Quantity))
                throw new InvalidOperationException("Serial products require a whole-unit quantity.");
            if (product.IsInventoryItem && !warehouseId.HasValue) throw new InvalidOperationException("Select a warehouse for stock products.");
            if (input.UnitOfMeasureId.HasValue && !await db.ProductUoms.AnyAsync(x => x.ProductId == product.Id &&
                    x.UnitOfMeasureId == input.UnitOfMeasureId && x.IsActive && x.IsCurrent && x.IsSalesUom &&
                    x.ConversionFactorToBase == 1 && db.UnitsOfMeasure.Any(u => u.Id == x.UnitOfMeasureId && u.IsActive), token))
                throw new InvalidOperationException("Select an active sales unit with conversion factor one for direct sales.");
            var price = product.UnitPrice;
            if (priceListId.HasValue)
            {
                if (!input.UnitOfMeasureId.HasValue) throw new InvalidOperationException("Select a unit of measure for the sales price list.");
                var resolution = await new PriceListService(db, permissions, new MasterCodeService(db), audit)
                    .ResolveSalesPriceAsync(priceListId.Value, product.Id, input.UnitOfMeasureId.Value, input.Quantity, date, token);
                if (!resolution.Succeeded) throw new InvalidOperationException(resolution.Error ?? "No valid selling price.");
                price = resolution.TaxInclusive ? resolution.UnitPrice / (1 + input.TaxPercent / 100) : resolution.UnitPrice;
            }
            if (price < 0) throw new InvalidOperationException("Base price product tidak valid.");
            var units = input.SerialUnitIds ?? [];
            if (resource == PermissionResources.SalesInvoice && product.IsInventoryItem &&
                (product.TrackingType == "Serial" && units.Count != input.Quantity ||
                 product.TrackingType == "Lot" && !input.StockLotSerialId.HasValue))
                throw new InvalidOperationException("Select serial units or a lot for the tracked product before creating the invoice.");
            if (units.Count > 1000 || units.Any(x => !seenUnits.Add(x))) throw new InvalidOperationException("Select each serial unit only once.");
            if (product.TrackingType != "Serial" && units.Count != 0 || product.TrackingType != "Lot" && input.StockLotSerialId.HasValue)
                throw new InvalidOperationException("Serial or lot selections do not match the product tracking type.");
            decimal Round(decimal value) => decimal.Round(value, currency.MinorUnitDigits, MidpointRounding.AwayFromZero);
            price = Round(price);
            var gross = Round(input.Quantity * price);
            var discount = Round(gross * input.DiscountPercent / 100);
            var tax = Round((gross - discount) * input.TaxPercent / 100);
            results.Add(new(product, input.UnitOfMeasureId, input.Quantity, price, input.DiscountPercent, discount,
                input.TaxPercent, tax, gross - discount + tax, units, input.StockLotSerialId));
        }
        return results;
    }
}
