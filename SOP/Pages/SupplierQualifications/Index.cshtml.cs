using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;

namespace SOP.Pages.SupplierQualifications;

public sealed class IndexModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNumber { get; set; } = 1;
    public int Total { get; private set; }
    public IReadOnlyList<Row> Items { get; private set; } = [];
    public bool CanPrepareDemo { get; private set; }
    [TempData] public string? Message { get; set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.SupplierQualification, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, PermissionActions.View)) return Forbid();
        var query = db.BusinessPartners.AsNoTracking().Where(x => x.PartnerType == "Supplier" || x.PartnerType == "Both");
        if (!string.IsNullOrWhiteSpace(Search)) { var term = Search.Trim().ToLower();query = query.Where(x => x.Code.ToLower().Contains(term)); }
        Total = await query.CountAsync();PageNumber = Math.Clamp(PageNumber, 1, Math.Max(1, (Total + 19) / 20));
        var suppliers = await query.OrderBy(x => x.Code).Skip((PageNumber - 1) * 20).Take(20).Select(x => new { x.Id, x.Code }).ToListAsync();
        var rows = new List<Row>();
        foreach (var supplier in suppliers) rows.Add(new(supplier.Id, supplier.Code, await new SupplierEligibilityService(db).CheckAsync(supplier.Id)));
        Items = rows;
        var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        CanPrepareDemo = (config.GetValue("DemoData:Enabled", false) || config.GetValue("SupplierQualification:DemoPreparationEnabled", false)) &&
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) && await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active");
        return Page();
    }
    public async Task<IActionResult> OnPostPrepareDemoAsync()
    {
        var result = await HttpContext.RequestServices.GetRequiredService<SupplierQualificationDemoPreparation>().PrepareAsync(User, HttpContext.RequestAborted);
        Message = result.Succeeded ? "Demo qualification reviews prepared: " + result.Number : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage();
    }
    public sealed record Row(Guid Id, string Code, SOPAPPLICATION.Purchasing.SupplierEligibility Eligibility);
}
