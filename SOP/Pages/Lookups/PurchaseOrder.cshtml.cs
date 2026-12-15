using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Lookups;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PurchaseOrderModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string kind, string? term)
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Create) &&
            !(kind == "products" && await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Edit)))
            return Forbid();
        using var entry = db.BeginTransactionEntry();
        var search = term?.Trim().ToLowerInvariant() ?? "";
        if (search.Length > 100) return BadRequest();
        if (search.Length < 3) return new JsonResult(Array.Empty<Option>());
        IQueryable<Option> query;
        switch (kind)
        {
            case "suppliers":
                query = db.BusinessPartners.AsNoTracking().Where(x => x.IsActive && !x.IsBlacklisted &&
                    (x.PartnerType == "Supplier" || x.PartnerType == "Both") &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name));
                break;
            case "products":
                query = db.Products.AsNoTracking().Where(x => x.IsActive && x.IsPurchasable &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name + " · " + x.DefaultUom));
                break;
            case "payment-terms":
                query = db.PaymentTerms.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted &&
                    (x.AppliesTo == "Purchase" || x.AppliesTo == "Both") &&
                    (x.Code.ToLower().Contains(search) || x.Name.ToLower().Contains(search)))
                    .OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name));
                break;
            default: return BadRequest();
        }
        return new JsonResult(await query.Take(100).ToListAsync(HttpContext.RequestAborted));
    }
    public sealed record Option(Guid Id, string Text);
}
