using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Purchasing.Rfqs;

public sealed class BidModel(ApplicationDbContext db, IPermissionChecker permissions, IPurchaseRfqService service, AuditService audit)
    : OverviewModel(db, permissions, service, audit)
{
    [BindProperty(SupportsGet = true)] public Guid SupplierBidId { get; set; }
    public BidRow Bid { get; private set; } = default!;
    public override async Task<IActionResult> OnGetAsync()
    {
        var result = await base.OnGetAsync();
        if (result is not PageResult) return result;
        if (!Commercial) return Forbid();
        var bid = Responses.SingleOrDefault(x => x.Id == SupplierBidId);
        if (bid is null) return NotFound();
        Bid = bid;
        return Page();
    }
}
