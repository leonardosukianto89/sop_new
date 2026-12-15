using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;

namespace SOP.Pages.Returns;

[Authorize]
public sealed class IndexModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "Sales";
    public IReadOnlyList<TradeReturn> Items { get; private set; } = [];
    public bool CanCreate { get; private set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (Direction is not "Sales" and not "Purchase") return BadRequest();
        var resource = TradeReturnService.Resource(Direction);
        if (!await permissions.HasPermissionAsync(User, resource, PermissionActions.View)) return Forbid();
        CanCreate = await permissions.HasPermissionAsync(User, resource, PermissionActions.Create);
        Items = await db.TradeReturns.AsNoTracking().Where(x => x.Direction == Direction).OrderByDescending(x => x.CreatedAt).Take(500).ToListAsync();
        return Page();
    }
}
