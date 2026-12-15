using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.WorkOrderLineItems;

public sealed class CreateModel(
    ApplicationDbContext db,
    IWorkOrderLineItemService lineItemService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid WorkOrderId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();

    public WorkOrderSummary? Parent { get; private set; }
    public IReadOnlyList<SelectListItem> ProductOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ItemTypeOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        return await LoadAsync() ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!await LoadAsync())
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await lineItemService.CreateAsync(
            new CreateWorkOrderLineItemCommand(
                WorkOrderId,
                Input.ProductId,
                Input.ItemType,
                Input.Description,
                Input.Uom,
                Input.PlannedQuantity,
                Input.UnitCost),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        return RedirectToPage(
            "/WorkOrderLineItems/Overview",
            new { id = result.Id });
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrderLineItem,
            PermissionActions.Create);

    private async Task<bool> LoadAsync()
    {
        Parent = await (
            from workOrder in db.WorkOrders.AsNoTracking()
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            where workOrder.Id == WorkOrderId &&
                  !workOrder.IsDeleted &&
                  (workOrder.Status == WorkOrderStatuses.Draft ||
                   workOrder.Status == WorkOrderStatuses.Scheduled)
            select new WorkOrderSummary(
                workOrder.Id,
                workOrder.Number,
                workOrder.Subject,
                serviceCase.Number))
            .SingleOrDefaultAsync();
        if (Parent is null)
        {
            return false;
        }

        var products = await db.Products.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name + " · " + x.ProductType,
                x.Id.ToString()))
            .ToListAsync();
        ProductOptions =
        [
            new SelectListItem("— Tidak menggunakan Product —", string.Empty),
            .. products
        ];
        ItemTypeOptions = WorkOrderLineItemTypes.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        return true;
    }

    public sealed class InputModel
    {
        public Guid? ProductId { get; set; }
        public string ItemType { get; set; } = WorkOrderLineItemTypes.Service;
        public string Description { get; set; } = string.Empty;
        public string Uom { get; set; } = "EA";
        public decimal PlannedQuantity { get; set; } = 1m;
        public decimal UnitCost { get; set; }
    }

    public sealed record WorkOrderSummary(
        Guid Id,
        string Number,
        string Subject,
        string CaseNumber);
}
