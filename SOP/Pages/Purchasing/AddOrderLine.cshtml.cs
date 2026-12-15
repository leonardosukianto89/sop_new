using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing;

public sealed class AddOrderLineModel(ApplicationDbContext db, IPermissionChecker permissions, IPurchasingService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PurchaseOrderId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public string Number { get; private set; } = "";
    public string? ProductLabel { get; private set; }
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadAsync()) return NotFound();
        return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadAsync(false)) return NotFound();
        if (Input.Quantity <= 0)
            ModelState.AddModelError("Input.Quantity", "Kuantitas harus lebih dari nol.");
        if (ModelState.IsValid)
        {
            var result = await service.AddDirectPurchaseOrderLineAsync(new(PurchaseOrderId, Input.ExpectedVersion,
                new(Input.ProductId, Input.Quantity, Input.UnitPrice, Input.DiscountAmount, Input.TaxAmount, Input.Note)), User, HttpContext.RequestAborted);
            if (result.Succeeded) return RedirectToPage("/Purchasing/Overview", null, new { id = PurchaseOrderId, type = "order" }, "relation-line");
            ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        }
        return Page();
    }
    private Task<bool> CanEditAsync() => permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Edit);
    private async Task<bool> LoadAsync(bool initialize = true)
    {
        var order = await db.PurchaseOrders.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == PurchaseOrderId && x.Status == PurchaseOrderStatuses.Draft, HttpContext.RequestAborted);
        if (order is null || !order.CustomData.Contains("\"directCreateHash\"") ||
            !await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.Purchasing, PermissionActions.Edit,
                order.BranchId, order.WarehouseId, order.CreatedBy, HttpContext.RequestAborted) ||
            await db.PurchaseRequestPurchaseOrders.AnyAsync(x => x.PurchaseOrderId == PurchaseOrderId) ||
            await db.RfqPurchaseOrderLinks.AnyAsync(x => x.PurchaseOrderId == PurchaseOrderId)) return false;
        Number = order.Number;
        if (initialize) Input.ExpectedVersion = order.Version;
        ProductLabel = await db.Products.AsNoTracking().Where(x => x.Id == Input.ProductId && x.IsActive && x.IsPurchasable)
            .Select(x => x.Code + " - " + x.Name + " - " + x.DefaultUom).SingleOrDefaultAsync();
        return true;
    }
    public sealed class InputModel
    {
        public long ExpectedVersion { get; set; }
        public Guid ProductId { get; set; }
        public decimal Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        [MaxLength(500)] public string? Note { get; set; }
    }
}
