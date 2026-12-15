using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Purchasing.Rfqs;

public sealed class CreateModel(ApplicationDbContext db, IPermissionChecker permissions, IPurchaseRfqService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? PurchaseRequestId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<Option> Suppliers { get; private set; } = [];
    public IReadOnlyList<RequestOption> Requests { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanAsync()) return Forbid();
        Input.RequestDate = await BusinessDateClock.CompanyTodayAsync(db);Input.ResponseDeadline = Input.RequestDate.AddDays(7);
        await LoadAsync();return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanAsync()) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(new(Input.Title, Input.RequestDate, Input.ResponseDeadline,
                Input.Lines.Where(x => x.Selected).Select(x => new RfqSourceQuantity(x.SourceId, x.Quantity, x.Version)).ToArray(),
                Input.SupplierIds, Input.Note, Input.IdempotencyKey), User, HttpContext.RequestAborted);
            if (result.Succeeded) return RedirectToPage("Overview", new { id = result.Id });
            foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
        }
        await LoadAsync(false);return Page();
    }
    private Task<bool> CanAsync() => PurchaseRfqAccess.CanAsync(db, permissions, User, "CREATE", editing: true, token: HttpContext.RequestAborted);
    private async Task LoadAsync(bool initialize = true)
    {
        var query = from request in db.PurchaseRequests.AsNoTracking() join line in db.PurchaseRequestLines.AsNoTracking() on request.Id equals line.PurchaseRequestId
            where (request.Status == "Approved" || request.Status == "PartiallySourced") && line.RequestedQuantity > line.SourcedQuantity
            select new { Request = request, Line = line };
        Requests = await db.PurchaseRequests.AsNoTracking().Where(x => (x.Status == "Approved" || x.Status == "PartiallySourced") &&
                db.PurchaseRequestLines.Any(l => l.PurchaseRequestId == x.Id && l.RequestedQuantity > l.SourcedQuantity))
            .OrderByDescending(x => x.RequestDate).ThenBy(x => x.Number).Select(x => new RequestOption(x.Id, x.Number, x.BranchId, x.DepartmentId, x.WarehouseId)).Take(100).ToListAsync();
        var anchor = PurchaseRequestId.HasValue ? await query.FirstOrDefaultAsync(x => x.Request.Id == PurchaseRequestId) :
            await query.OrderByDescending(x => x.Request.RequestDate).ThenBy(x => x.Request.Number).FirstOrDefaultAsync();
        if (initialize && anchor is not null)
        {
            var sources = await query.Where(x => x.Request.BranchId == anchor.Request.BranchId && x.Request.DepartmentId == anchor.Request.DepartmentId && x.Request.WarehouseId == anchor.Request.WarehouseId)
                .OrderByDescending(x => x.Request.Id == anchor.Request.Id).ThenBy(x => x.Request.Number).ThenBy(x => x.Line.LineNumber).Take(100).ToListAsync();
            var productIds = sources.Select(x => x.Line.ProductId).Distinct().ToArray();
            var productCodes = await permissions.HasPermissionAsync(User, PermissionResources.Product, "VIEW")
                ? await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code) : [];
            Input.Title = "Supplier sourcing · " + anchor.Request.Number;
            Input.Lines = sources
                .Select(x => new SourceInput { SourceId = x.Line.Id, Version = x.Line.Version, Label = x.Request.Number + " · " + productCodes.GetValueOrDefault(x.Line.ProductId, "Restricted product") + " · line " + x.Line.LineNumber + " · " + x.Line.Uom,
                    Quantity = x.Line.RequestedQuantity - x.Line.SourcedQuantity, Selected = x.Request.Id == anchor.Request.Id }).ToList();
        }
        // Supplier codes are references; supplier master names remain governed by their own field access.
        if (await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, "VIEW"))
            Suppliers = await db.BusinessPartners.AsNoTracking().Where(x => x.IsActive && !x.IsBlacklisted && (x.PartnerType == "Supplier" || x.PartnerType == "Both"))
                .OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code)).Take(100).ToListAsync();
    }
    public sealed class InputModel
    {
        public string Title { get; set; } = "";
        public DateOnly RequestDate { get; set; }
        public DateOnly ResponseDeadline { get; set; }
        public string? Note { get; set; }
        public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public List<SourceInput> Lines { get; set; } = [];
        public List<Guid> SupplierIds { get; set; } = [];
    }
    public sealed class SourceInput
    {
        public Guid SourceId { get; set; }
        public long Version { get; set; }
        public string Label { get; set; } = "";
        public decimal Quantity { get; set; }
        public bool Selected { get; set; }
    }
    public sealed record Option(Guid Id, string Label);
    public sealed record RequestOption(Guid Id, string Number, Guid BranchId, Guid DepartmentId, Guid? WarehouseId);
}
