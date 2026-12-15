using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Sales;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.Lookups;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DirectSaleModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string resource, string kind, string? term, Guid? currencyId,
        Guid? priceListId, DateOnly? date, decimal quantity = 1)
    {
        if (resource is not ("SALES_ORDER" or "SALES_INVOICE")) return BadRequest();
        if (!await permissions.HasPermissionAsync(User, resource, PermissionActions.Create)) return Forbid();
        using var entry = db.BeginTransactionEntry();
        var search = term?.Trim().ToLowerInvariant() ?? "";
        if (search.Length > 100) return BadRequest();
        if (search.Length < 3) return new JsonResult(Array.Empty<Option>());
        IQueryable<Option> query;
        switch (kind)
        {
            case "customers":
                query = db.BusinessPartners.AsNoTracking().Where(x => x.IsActive && (x.PartnerType == "Customer" || x.PartnerType == "Both") &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search))).OrderBy(x => x.Code)
                    .Select(x => new Option(x.Id, x.Code + " · " + x.Name)); break;
            case "price-lists":
                query = db.SalesPriceLists.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.CurrencyId == currencyId &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search))).OrderBy(x => x.Code)
                    .Select(x => new Option(x.Id, x.Code + " · " + x.Name)); break;
            case "payment-terms":
                query = db.PaymentTerms.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && (x.AppliesTo == "Sales" || x.AppliesTo == "Both") &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search))).OrderBy(x => x.Code)
                    .Select(x => new Option(x.Id, x.Code + " · " + x.Name)); break;
            case "products":
                var products = db.Products.AsNoTracking().Where(x => x.IsActive && x.IsSellable && x.UnitPrice >= 0 &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)));
                if (priceListId.HasValue)
                {
                    if (!await db.SalesPriceLists.AnyAsync(x => x.Id == priceListId && x.CurrencyId == currencyId && x.IsActive && !x.IsDeleted))
                        return new JsonResult(Array.Empty<Option>());
                    var prices = await QuotationPriceCatalog.QueryAsync(db, new Quotation { CurrencyId = currencyId ?? Guid.Empty,
                        SalesPriceListId = priceListId, QuotationDate = (date ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) }, quantity);
                    products = products.Where(x => prices.Any(p => p.ProductId == x.Id && db.ProductUoms.Any(u =>
                        u.ProductId == x.Id && u.UnitOfMeasureId == p.UnitOfMeasureId && u.IsActive && u.IsCurrent &&
                        u.IsSalesUom && u.ConversionFactorToBase == 1)));
                }
                query = products.OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name + " · " + x.DefaultUom)); break;
            default: return BadRequest();
        }
        return new JsonResult(await query.Take(100).ToListAsync(HttpContext.RequestAborted));
    }
    public sealed record Option(Guid Id, string Text);
}
