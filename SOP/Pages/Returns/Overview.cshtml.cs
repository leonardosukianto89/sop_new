using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;

namespace SOP.Pages.Returns;

[Authorize]
public sealed class OverviewModel(ApplicationDbContext db, ITradeReturnService service, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public long Version { get; set; }
    [BindProperty] public Guid TargetOpenItemId { get; set; }
    [BindProperty] public DateOnly OffsetDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public decimal Amount { get; set; }
    [BindProperty] public string? Note { get; set; }
    public TradeReturn Document { get; private set; } = null!;
    public IReadOnlyList<Line> Lines { get; private set; } = [];
    public IReadOnlyList<ReturnOffset> Offsets { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Targets { get; private set; } = [];
    public decimal Remaining { get; private set; }
    public bool CanPost { get; private set; }
    public bool CanOffset { get; private set; }
    public bool CanCancelOffset { get; private set; }
    public bool CanConfigureLocations { get; private set; }
    public IReadOnlyList<LocationRequirement> MissingLocations { get; private set; } = [];
    public string Resource => TradeReturnService.Resource(Document.Direction);
    public async Task<IActionResult> OnGetAsync() => await LoadAsync() ? Page() : NotFound();
    public async Task<IActionResult> OnPostPostAsync() => await FinishAsync(await service.PostAsync(Id, Version, User));
    public async Task<IActionResult> OnPostOffsetAsync()
    {
        if (!ModelState.IsValid) return await LoadAsync() ? Page() : NotFound();
        return await FinishAsync(await service.OffsetAsync(Id, Version, TargetOpenItemId, OffsetDate, Amount, Note, User));
    }
    public async Task<IActionResult> OnPostCancelOffsetAsync(Guid offsetId, long offsetVersion, string reason)
    {
        if (!await db.ReturnOffsets.AnyAsync(x => x.Id == offsetId && x.TradeReturnId == Id)) return NotFound();
        return await FinishAsync(await service.CancelOffsetAsync(offsetId, offsetVersion, reason, User));
    }
    private async Task<IActionResult> FinishAsync(PaymentResult result)
    {
        if (result.Succeeded) return RedirectToPage(new { id = result.Id });
        ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? [])); return await LoadAsync() ? Page() : NotFound();
    }
    private async Task<bool> LoadAsync()
    {
        Document = (await db.TradeReturns.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id))!;
        if (Document is null || !await permissions.HasPermissionAsync(User, Resource, PermissionActions.View)) return false;
        CanPost = Document.Status == "Draft" && await permissions.HasPermissionAsync(User, Resource, PermissionActions.Post) && await permissions.HasPermissionAsync(User, PermissionResources.Inventory, PermissionActions.Post);
        CanOffset = Document.Status == "Posted" && await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Post);
        CanCancelOffset = await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Cancel);
        Lines = await (from line in db.TradeReturnLines.AsNoTracking() join product in db.Products.AsNoTracking() on line.ProductId equals product.Id where line.TradeReturnId == Id select new Line(product.Code + " · " + product.Name, line.Quantity, line.UnitPrice, line.TaxAmount, line.TotalAmount)).ToListAsync();
        if (Document.Status == "Draft")
        {
            CanConfigureLocations = await permissions.HasPermissionAsync(User, PermissionResources.Warehouse, PermissionActions.Edit) &&
                await permissions.HasPermissionAsync(User, PermissionResources.Product, PermissionActions.View);
            var needsReceipt = Document.Direction == "Sales";
            MissingLocations = await (from line in db.TradeReturnLines.AsNoTracking()
                join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
                where line.TradeReturnId == Id && product.IsInventoryItem &&
                    !db.WarehouseProductLocations.Any(x => x.ProductId == line.ProductId && x.WarehouseId == Document.WarehouseId &&
                        x.IsActive && (needsReceipt ? x.IsDefaultReceipt : x.IsDefaultIssue))
                select new LocationRequirement(product.Id, product.Code + " · " + product.Name)).Distinct().ToListAsync();
        }
        if (Document.CreditOpenItemId.HasValue && await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.View))
        {
            var credit = await db.OpenItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Document.CreditOpenItemId);
            Remaining = credit?.OutstandingAmount ?? 0;
            var expectedType = Document.Direction == "Sales" ? "Receivable" : "Payable";
            Targets = await db.OpenItems.AsNoTracking().Where(x => x.BusinessPartnerId == Document.BusinessPartnerId && x.BranchId == Document.BranchId && x.CurrencyId == Document.CurrencyId && x.ItemType == expectedType && (x.Status == "Open" || x.Status == "PartiallySettled") && x.OriginalAmount > x.SettledAmount).OrderBy(x => x.DueDate).Select(x => new SelectListItem(x.SourceNumber + " · " + (x.OriginalAmount - x.SettledAmount), x.Id.ToString())).ToListAsync();
            Offsets = await db.ReturnOffsets.AsNoTracking().Where(x => x.TradeReturnId == Id).OrderBy(x => x.CreatedAt).ToListAsync();
        }
        return true;
    }
    public sealed record Line(string Product, decimal Quantity, decimal Price, decimal Tax, decimal Total);
    public sealed record LocationRequirement(Guid ProductId, string Product);
}
