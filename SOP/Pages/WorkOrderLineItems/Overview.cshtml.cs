using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.WorkOrderLineItems;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IWorkOrderLineItemService lineItemService,
    IPermissionChecker permissionChecker,
    IFieldAccessService fieldAccess) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }

    [BindProperty] public Guid? EditProductId { get; set; }
    [BindProperty] public string EditItemType { get; set; } = WorkOrderLineItemTypes.Service;
    [BindProperty] public string EditDescription { get; set; } = string.Empty;
    [BindProperty] public string EditUom { get; set; } = "EA";
    [BindProperty] public decimal EditPlannedQuantity { get; set; }
    [BindProperty] public decimal EditUnitCost { get; set; }
    [BindProperty] public string NewStatus { get; set; } = WorkOrderLineItemStatuses.InProgress;
    [BindProperty] public decimal? ActualQuantity { get; set; }
    [BindProperty] public string? OutcomeNote { get; set; }
    [BindProperty] public Guid? MaterialWarehouseId { get; set; }
    [BindProperty] public Guid? MaterialStockLotSerialId { get; set; }
    [BindProperty] public DateOnly? MaterialPostingDate { get; set; }
    public IReadOnlyList<SelectListItem> MaterialWarehouses { get; private set; } = [];
    public IReadOnlyList<SelectListItem> MaterialUnits { get; private set; } = [];

    [TempData] public string? Flash { get; set; }

    public LineItemDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ProductOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ItemTypeOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> StatusOptions { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanEditUnitCost { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var policy = await fieldAccess.GetPolicyAsync(User, PermissionResources.WorkOrderLineItem);
        if (!CanReadCost(policy, "unitCost") || !policy.CanEdit("unitCost"))
        {
            var storedCost = await db.WorkOrderLineItems.AsNoTracking().Where(x => x.Id == id && !x.IsDeleted).Select(x => (decimal?)x.UnitCost).SingleOrDefaultAsync();
            if (!storedCost.HasValue) return NotFound();
            EditUnitCost = storedCost.Value;
        }
        var result = await lineItemService.UpdateAsync(
            new UpdateWorkOrderLineItemCommand(
                id,
                EditProductId,
                EditItemType,
                EditDescription,
                EditUom,
                EditPlannedQuantity,
                EditUnitCost,
                version),
            User);
        Flash = Message(result, "Work Order Line Item berhasil diperbarui.");
        return RedirectToPage("/WorkOrderLineItems/Overview", new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(Guid id, long version)
    {
        if (new[] { nameof(MaterialWarehouseId), nameof(MaterialStockLotSerialId), nameof(MaterialPostingDate) }
            .Any(key => ModelState.TryGetValue(key, out var value) && value.Errors.Count > 0))
        {
            Flash = "Material warehouse, lot/serial or posting date is invalid. Reload and choose valid values.";
            return RedirectToPage("/WorkOrderLineItems/Overview", new { id });
        }
        var result = await lineItemService.ChangeStatusAsync(
            new ChangeWorkOrderLineItemStatusCommand(
                id,
                NewStatus,
                ActualQuantity,
                OutcomeNote,
                version, MaterialWarehouseId, MaterialStockLotSerialId, MaterialPostingDate),
            User);
        Flash = Message(result, $"Status Line Item berhasil diubah ke {NewStatus}.");
        return RedirectToPage("/WorkOrderLineItems/Overview", new { id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.WorkOrderLineItem,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrderLineItem,
            PermissionActions.Edit);

        Item = await (
            from line in db.WorkOrderLineItems.AsNoTracking()
            join workOrder in db.WorkOrders.AsNoTracking()
                on line.WorkOrderId equals workOrder.Id
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id into productJoin
            from product in productJoin.DefaultIfEmpty()
            where line.Id == Id && !line.IsDeleted
            select new LineItemDetails(
                line.Id,
                line.WorkOrderId,
                workOrder.Number,
                workOrder.Subject,
                workOrder.Status,
                serviceCase.Number,
                line.ProductId,
                product == null ? null : product.Code,
                product == null ? null : product.Name,
                line.LineNumber,
                line.ItemType,
                line.Status,
                line.Description,
                line.Uom,
                line.PlannedQuantity,
                line.ActualQuantity,
                line.UnitCost,
                line.PlannedCost,
                line.ActualCost,
                line.ActualStart,
                line.ActualEnd,
                line.OutcomeNote,
                line.Version,
                line.ItemType == WorkOrderLineItemTypes.Material && product != null && product.IsInventoryItem,
                product == null ? "None" : product.TrackingType,
                product == null ? "" : product.DefaultUom,
                workOrder.BranchId, workOrder.OwnerUserId,
                line.MaterialWarehouseId, line.MaterialStockLotSerialId, line.MaterialShelf,
                line.MaterialLedgerId, line.MaterialPostingDate, line.MaterialActualUnitCost))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }

        MaterialPostingDate = Item.MaterialPostingDate ?? await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db);
        MaterialWarehouseId = Item.MaterialWarehouseId;
        MaterialStockLotSerialId = Item.MaterialStockLotSerialId;
        if (Item.IsStockMaterial && CanEdit && Item.Status != WorkOrderLineItemStatuses.Completed)
        {
            var options = await (from warehouse in db.Warehouses.IgnoreQueryFilters().AsNoTracking()
                join location in db.WarehouseProductLocations.AsNoTracking() on warehouse.Id equals location.WarehouseId
                where warehouse.IsActive && warehouse.BranchId == Item.BranchId && location.ProductId == Item.ProductId && location.IsActive && location.IsDefaultIssue
                orderby warehouse.Code select new { warehouse.Id, warehouse.Code, warehouse.Name, location.Shelf }).ToListAsync();
            var allowed = new List<SelectListItem>();
            foreach (var option in options)
                if (await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.WorkOrderLineItem, PermissionActions.Edit,
                        Item.BranchId, option.Id, Item.OwnerUserId))
                    allowed.Add(new(option.Code + " · " + option.Name + " · " + option.Shelf, option.Id.ToString()));
            MaterialWarehouses = allowed;
            var ids = allowed.Select(x => Guid.Parse(x.Value)).ToArray();
            MaterialUnits = await (from unit in db.StockLotSerials.IgnoreQueryFilters().AsNoTracking()
                join warehouse in db.Warehouses.IgnoreQueryFilters().AsNoTracking() on unit.WarehouseId equals warehouse.Id
                where unit.ProductId == Item.ProductId && ids.Contains(unit.WarehouseId) && unit.Status == "Available" && unit.Quantity > 0
                orderby unit.Number select new SelectListItem(unit.Number + " · " + warehouse.Code + " · " + unit.Quantity + " " + Item.InventoryUom, unit.Id.ToString())).ToListAsync();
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
        StatusOptions = AllowedNextStatuses(Item.Status, Item.WorkOrderStatus)
            .Select(x => new SelectListItem(x, x))
            .ToList();

        EditProductId = Item.ProductId;
        EditItemType = Item.ItemType;
        EditDescription = Item.Description;
        EditUom = Item.Uom;
        EditPlannedQuantity = Item.PlannedQuantity;
        var costPolicy = await fieldAccess.GetPolicyAsync(User, PermissionResources.WorkOrderLineItem);
        CanEditUnitCost = costPolicy.CanEdit("unitCost") && CanReadCost(costPolicy, "unitCost");
        EditUnitCost = CanEditUnitCost ? Item.UnitCost : 0;
        NewStatus = StatusOptions.FirstOrDefault()?.Value ?? Item.Status;
        ActualQuantity = Item.ActualQuantity > 0m
            ? Item.ActualQuantity
            : Item.PlannedQuantity;
        Fields =
        [
            new("Work Order", $"{Item.WorkOrderNumber} · {Item.WorkOrderSubject}", "/WorkOrders/Overview", null, Item.WorkOrderId),
            new("Product", Item.ProductId.HasValue ? $"{Item.ProductCode} · {Item.ProductName}" : "-", Item.ProductId.HasValue ? "/MasterData/Overview" : null, "product", Item.ProductId),
            new("Line Number", $"#{Item.LineNumber}", null, null, null),
            new("Item Type", Item.ItemType, null, null, null),
            new("Status", Item.Status, null, null, null),
            new("Planned Quantity", $"{Item.PlannedQuantity:N6} {Item.Uom}", null, null, null),
            new("Actual Quantity", $"{Item.ActualQuantity:N6} {Item.Uom}", null, null, null),
            new("Material Issue", Item.MaterialLedgerId.HasValue ? Item.WorkOrderNumber + ":L" + Item.LineNumber : "-", null, null, null),
            new("Material Posting Date", Item.MaterialPostingDate?.ToString("yyyy-MM-dd") ?? "-", null, null, null),
            new("Material Shelf", Item.MaterialShelf ?? "-", null, null, null),
            new("Actual Start", Item.ActualStart?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Actual End", Item.ActualEnd?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Outcome Note", Item.OutcomeNote ?? "-", null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];
        var protectedCosts = new List<OverviewField>();
        void Cost(string key, string label, string value)
        {
            var protectedValue = costPolicy.Protect(key, value);
            if (protectedValue is not null) protectedCosts.Add(new(label, protectedValue, null, null, null));
        }
        Cost("unitCost", "Unit Cost", Item.UnitCost.ToString("N2"));
        Cost("plannedCost", "Planned Cost", Item.PlannedCost.ToString("N2"));
        Cost("actualCost", "Actual Cost", Item.ActualCost.ToString("N2"));
        Cost("materialActualUnitCost", "Actual Material Unit Cost", Item.MaterialActualUnitCost?.ToString("N6") ?? "-");
        Fields = Fields.Concat(protectedCosts).ToArray();
        return Page();
    }

    private static bool CanReadCost(FieldAccessPolicy policy, string key) => policy.Rules.TryGetValue(key, out var rule) &&
        rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked);

    private static IReadOnlyList<string> AllowedNextStatuses(
        string status,
        string workOrderStatus) =>
        (status, workOrderStatus) switch
        {
            (WorkOrderLineItemStatuses.Planned, WorkOrderStatuses.InProgress) =>
            [
                WorkOrderLineItemStatuses.InProgress,
                WorkOrderLineItemStatuses.Completed,
                WorkOrderLineItemStatuses.Cancelled
            ],
            (WorkOrderLineItemStatuses.Planned, _) =>
            [WorkOrderLineItemStatuses.Cancelled],
            (WorkOrderLineItemStatuses.InProgress, WorkOrderStatuses.InProgress) =>
            [WorkOrderLineItemStatuses.Completed, WorkOrderLineItemStatuses.Cancelled],
            (WorkOrderLineItemStatuses.InProgress, _) =>
            [WorkOrderLineItemStatuses.Cancelled],
            _ => []
        };

    private static string Message(WorkOrderLineItemResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record LineItemDetails(
        Guid Id,
        Guid WorkOrderId,
        string WorkOrderNumber,
        string WorkOrderSubject,
        string WorkOrderStatus,
        string CaseNumber,
        Guid? ProductId,
        string? ProductCode,
        string? ProductName,
        int LineNumber,
        string ItemType,
        string Status,
        string Description,
        string Uom,
        decimal PlannedQuantity,
        decimal ActualQuantity,
        decimal UnitCost,
        decimal PlannedCost,
        decimal ActualCost,
        DateTime? ActualStart,
        DateTime? ActualEnd,
        string? OutcomeNote,
        long Version,
        bool IsStockMaterial, string TrackingType, string InventoryUom, Guid BranchId, Guid OwnerUserId,
        Guid? MaterialWarehouseId, Guid? MaterialStockLotSerialId, string? MaterialShelf,
        Guid? MaterialLedgerId, DateOnly? MaterialPostingDate, decimal? MaterialActualUnitCost);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);
}
