using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing;

public sealed class AddRequestLineModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPurchasingService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PurchaseRequestId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public string PurchaseRequestNumber { get; private set; } = string.Empty;
    public SelectList Products { get; private set; } = default!;
    public SelectList Suppliers { get; private set; } = default!;
    public SelectList NeedTypes { get; } = new(PurchaseNeedTypes.All);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadHeaderAsync()) return NotFound();
        Input.PurchaseRequestId = PurchaseRequestId;
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!ModelState.IsValid)
        {
            await LoadHeaderAsync();
            await LoadOptionsAsync();
            return Page();
        }
        var result = await service.AddPurchaseRequestLineAsync(
            new AddPurchaseRequestLineCommand(
                Input.PurchaseRequestId,
                Input.ProductId,
                Input.NeedType,
                Input.Uom,
                Input.RequestedQuantity,
                Input.RequiredDate,
                Input.SuggestedSupplierId,
                Input.EstimatedUnitPrice,
                Input.Note),
            User);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? []));
            await LoadHeaderAsync();
            await LoadOptionsAsync();
            return Page();
        }
        return RedirectToPage(
            "/Purchasing/Overview",
            null,
            new { id = result.Id, type = "request" },
            "relation-line");
    }

    private async Task<bool> LoadHeaderAsync()
    {
        var header = await db.PurchaseRequests.AsNoTracking()
            .Where(x =>
                x.Id == PurchaseRequestId &&
                x.Status == PurchaseRequestStatuses.Draft)
            .Select(x => new { x.Id, x.Number, x.RequiredDate })
            .SingleOrDefaultAsync();
        if (header is null) return false;
        PurchaseRequestNumber = header.Number;
        Input.RequiredDate = header.RequiredDate;
        return true;
    }

    private async Task LoadOptionsAsync()
    {
        Products = new SelectList(
            await db.Products.AsNoTracking()
                .Where(x => x.IsActive && x.IsPurchasable)
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name, x.DefaultUom })
                .ToListAsync(),
            "Id",
            "Label");
        Suppliers = new SelectList(
            await db.BusinessPartners.AsNoTracking()
                .Where(x =>
                    x.IsActive &&
                    (x.PartnerType == "Supplier" || x.PartnerType == "Both"))
                .OrderBy(x => x.Code)
                .Select(x => new { x.Id, Label = x.Code + " - " + x.Name })
                .ToListAsync(),
            "Id",
            "Label");
    }

    private async Task<bool> CanEditAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            PermissionActions.Edit);

    public sealed class InputModel
    {
        public Guid PurchaseRequestId { get; set; }
        public Guid ProductId { get; set; }
        public string NeedType { get; set; } = PurchaseNeedTypes.Stock;
        public string Uom { get; set; } = "PCS";
        public decimal RequestedQuantity { get; set; } = 1m;
        public DateOnly? RequiredDate { get; set; }
        public Guid? SuggestedSupplierId { get; set; }
        public decimal EstimatedUnitPrice { get; set; }
        public string? Note { get; set; }
    }
}
