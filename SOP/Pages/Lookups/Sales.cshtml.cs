using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Sales;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Lookups;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SalesModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string resource, string kind, string? term,
        Guid? entityId, Guid? opportunityId, Guid? productId, decimal quantity = 1)
    {
        if (resource is not ("LEAD" or "OPPORTUNITY" or "QUOTATION")) return BadRequest();
        if (!await permissions.HasPermissionAsync(User, resource,
                entityId.HasValue ? PermissionActions.Edit : PermissionActions.Create)) return Forbid();
        var fieldKey = kind switch { "partners" => "businessPartnerId", "owners" => "ownerUserId", "currencies" => "currencyId",
            "price-lists" => "salesPriceListId", "payment-terms" => "paymentTermId", "opportunities" => "opportunityId", _ => null };
        if (fieldKey is not null && await db.FieldDefinitions.AnyAsync(x => x.Resource == resource && x.FieldKey == fieldKey) &&
            !await new FieldAccessService(db).CanEditAsync(User, resource, fieldKey)) return Forbid();
        if (entityId.HasValue)
        {
            var exists = resource switch
            {
                "LEAD" => await db.Leads.AnyAsync(x => x.Id == entityId && !x.IsDeleted),
                "OPPORTUNITY" => await db.Opportunities.AnyAsync(x => x.Id == entityId && !x.IsDeleted),
                _ => await db.Quotations.AnyAsync(x => x.Id == entityId && !x.IsDeleted)
            };
            if (!exists) return NotFound();
        }
        var search = term?.Trim().ToLowerInvariant() ?? "";
        if (search.Length > 100) return BadRequest();
        if (kind != "uoms" && search.Length < 3) return new JsonResult(Array.Empty<LookupOption>());
        IQueryable<LookupOption> query;
        switch (kind)
        {
            case "partners" when resource is "LEAD" or "OPPORTUNITY":
                query = db.BusinessPartners.AsNoTracking().Where(x => x.IsActive &&
                    (x.PartnerType == "Customer" || x.PartnerType == "Both" || x.PartnerType == "Prospect") &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.Code).Select(x => new LookupOption(x.Id, x.Code + " · " + x.Name));
                break;
            case "owners" when resource is "LEAD" or "OPPORTUNITY":
                query = db.Users.AsNoTracking().Where(x => x.Status == UserStatuses.Active && !x.IsDeleted &&
                    (x.FullName.ToLower().Contains(search) || x.UserName!.ToLower().Contains(search)))
                    .OrderBy(x => x.FullName).ThenBy(x => x.Id)
                    .Select(x => new LookupOption(x.Id, x.FullName + " · " + x.UserName));
                break;
            case "currencies" when resource is "LEAD" or "OPPORTUNITY":
                query = db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted &&
                    (x.CurrencyCode.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.CurrencyCode).Select(x => new LookupOption(x.Id, x.CurrencyCode + " · " + x.Name));
                break;
            case "opportunities" when resource == "QUOTATION":
                query = from opportunity in db.Opportunities.AsNoTracking()
                        join partner in db.BusinessPartners.AsNoTracking() on opportunity.BusinessPartnerId equals partner.Id
                        where !opportunity.IsDeleted && opportunity.Status == OpportunityStatuses.Open &&
                            opportunity.Stage != OpportunityStages.New && partner.IsActive &&
                            (partner.PartnerType == "Customer" || partner.PartnerType == "Both") &&
                            (opportunity.Number.ToLower().Contains(search) || opportunity.Title.ToLower().Contains(search) ||
                             partner.Code.ToLower().Contains(search))
                        orderby opportunity.Number descending
                        select new LookupOption(opportunity.Id, opportunity.Number + " · " + opportunity.Title + " · " + partner.Code);
                break;
            case "price-lists" when resource == "QUOTATION":
                var currencyId = entityId.HasValue
                    ? await db.Quotations.Where(x => x.Id == entityId).Select(x => (Guid?)x.CurrencyId).SingleOrDefaultAsync()
                    : await db.Opportunities.Where(x => x.Id == opportunityId).Select(x => (Guid?)x.CurrencyId).SingleOrDefaultAsync();
                if (!currencyId.HasValue) return new JsonResult(Array.Empty<LookupOption>());
                query = db.SalesPriceLists.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.CurrencyId == currencyId &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.Code).Select(x => new LookupOption(x.Id, x.Code + " · " + x.Name));
                break;
            case "payment-terms" when resource == "QUOTATION":
                query = db.PaymentTerms.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted &&
                    (x.AppliesTo == PaymentTermAppliesTo.Sales || x.AppliesTo == PaymentTermAppliesTo.Both) &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.Code).Select(x => new LookupOption(x.Id, x.Code + " · " + x.Name));
                break;
            case "products" or "uoms" when resource == "QUOTATION" && entityId.HasValue:
                var quotation = await db.Quotations.AsNoTracking().SingleAsync(x => x.Id == entityId);
                if (kind == "products" && !quotation.SalesPriceListId.HasValue)
                {
                    query = db.Products.AsNoTracking().Where(x => x.IsActive && x.IsSellable && x.UnitPrice >= 0 &&
                        (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                        .OrderBy(x => x.Code).Select(x => new LookupOption(x.Id, x.Code + " · " + x.Name));
                    break;
                }
                var prices = await QuotationPriceCatalog.QueryAsync(db, quotation, quantity);
                if (kind == "uoms" && !quotation.SalesPriceListId.HasValue)
                {
                    var product = await db.Products.AsNoTracking().Where(x => x.Id == productId && x.IsActive && x.IsSellable && x.UnitPrice >= 0)
                        .Select(x => new { x.DefaultUom }).SingleOrDefaultAsync();
                    if (product is null) return new JsonResult(Array.Empty<LookupOption>());
                    var units = await prices.Where(x => x.ProductId == productId).OrderBy(x => x.UnitCode)
                        .Select(x => new LookupOption(x.UnitOfMeasureId, x.UnitCode)).Take(99).ToListAsync();
                    return new JsonResult(new[] { new { id = "", text = product.DefaultUom + " · " + SOP.Localization.UiText.Get("Default product price") } }
                        .Concat(units.Select(x => new { id = x.Id.ToString(), text = x.Text })));
                }
                query = kind == "uoms"
                    ? prices.Where(x => x.ProductId == productId).OrderBy(x => x.UnitCode)
                        .Select(x => new LookupOption(x.UnitOfMeasureId, x.UnitCode))
                    : prices.Where(x => x.ProductCode.ToLower().Contains(search) || x.ProductName.ToLower().Contains(search))
                        .Select(x => new { x.ProductId, x.ProductCode, x.ProductName }).Distinct().OrderBy(x => x.ProductCode)
                        .Select(x => new LookupOption(x.ProductId, x.ProductCode + " · " + x.ProductName));
                break;
            default: return BadRequest();
        }
        return new JsonResult(await query.Take(100).ToListAsync(HttpContext.RequestAborted));
    }

    public sealed record LookupOption(Guid Id, string Text);
}
