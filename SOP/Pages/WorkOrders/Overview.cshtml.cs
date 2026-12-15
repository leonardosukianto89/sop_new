using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.WorkOrders;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IWorkOrderService workOrderService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }

    [BindProperty] public Guid EditBranchId { get; set; }
    [BindProperty] public Guid EditOwnerUserId { get; set; }
    [BindProperty] public string EditSubject { get; set; } = string.Empty;
    [BindProperty] public string EditDescription { get; set; } = string.Empty;
    [BindProperty] public string EditWorkType { get; set; } = WorkOrderTypes.Repair;
    [BindProperty] public string EditPriority { get; set; } = ServiceCasePriorities.Medium;
    [BindProperty] public string EditServiceAddress { get; set; } = string.Empty;
    [BindProperty] public DateTime? EditScheduledStart { get; set; }
    [BindProperty] public DateTime? EditScheduledEnd { get; set; }
    [BindProperty] public string NewStatus { get; set; } = WorkOrderStatuses.Scheduled;
    [BindProperty] public string? StatusNote { get; set; }

    [TempData] public string? Flash { get; set; }

    public WorkOrderDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<SelectListItem> BranchOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> WorkTypeOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PriorityOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> StatusOptions { get; private set; } = [];
    public IReadOnlyList<AssignmentRow> Assignments { get; private set; } = [];
    public IReadOnlyList<LineItemRow> LineItems { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanViewAssignment { get; private set; }
    public bool CanCreateAssignment { get; private set; }
    public bool CanViewLineItem { get; private set; }
    public bool CanCreateLineItem { get; private set; }
    public int PageSize { get; private set; }
    public decimal PlannedCostTotal => LineItems.Sum(x => x.PlannedCost);
    public decimal ActualCostTotal => LineItems.Sum(x => x.ActualCost);

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "-") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "yyyy-MM-dd HH:mm", empty);

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await workOrderService.UpdateAsync(
            new UpdateWorkOrderCommand(
                id,
                EditBranchId,
                EditOwnerUserId,
                EditSubject,
                EditDescription,
                EditWorkType,
                EditPriority,
                EditServiceAddress,
                EditScheduledStart,
                EditScheduledEnd,
                version),
            User);
        Flash = Message(result, "Detail Work Order berhasil diperbarui.");
        return RedirectToPage("/WorkOrders/Overview", new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(Guid id, long version)
    {
        var result = await workOrderService.ChangeStatusAsync(
            new ChangeWorkOrderStatusCommand(id, NewStatus, StatusNote, version),
            User);
        Flash = Message(result, $"Status Work Order berhasil diubah ke {NewStatus}.");
        return RedirectToPage("/WorkOrders/Overview", new { id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.WorkOrder,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrder,
            PermissionActions.Edit);
        CanViewAssignment = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.ServiceAssignment,
            PermissionActions.View);
        CanCreateAssignment = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.ServiceAssignment,
            PermissionActions.Create);
        CanViewLineItem = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrderLineItem,
            PermissionActions.View);
        CanCreateLineItem = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrderLineItem,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        Item = await (
            from workOrder in db.WorkOrders.AsNoTracking()
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            join partner in db.BusinessPartners.AsNoTracking()
                on serviceCase.BusinessPartnerId equals partner.Id
            join branch in db.Branches.AsNoTracking()
                on workOrder.BranchId equals branch.Id
            join owner in db.Users.AsNoTracking()
                on workOrder.OwnerUserId equals owner.Id
            where workOrder.Id == Id && !workOrder.IsDeleted
            select new WorkOrderDetails(
                workOrder.Id,
                workOrder.Number,
                workOrder.ServiceCaseId,
                serviceCase.Number,
                serviceCase.Subject,
                partner.Code,
                partner.Name,
                workOrder.BranchId,
                branch.Code,
                branch.Name,
                workOrder.OwnerUserId,
                owner.FullName,
                workOrder.Subject,
                workOrder.Description,
                workOrder.WorkType,
                workOrder.Status,
                workOrder.Priority,
                workOrder.ServiceAddress,
                workOrder.ScheduledStart,
                workOrder.ScheduledEnd,
                workOrder.ActualStart,
                workOrder.CompletedAt,
                workOrder.CancelledAt,
                workOrder.CompletionNote,
                workOrder.CancellationReason,
                workOrder.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);

        await LoadOptionsAsync(Item.Status);
        EditBranchId = Item.BranchId;
        EditOwnerUserId = Item.OwnerUserId;
        EditSubject = Item.Subject;
        EditDescription = Item.Description;
        EditWorkType = Item.WorkType;
        EditPriority = Item.Priority;
        EditServiceAddress = Item.ServiceAddress;
        EditScheduledStart = Item.ScheduledStart;
        EditScheduledEnd = Item.ScheduledEnd;
        NewStatus = StatusOptions.FirstOrDefault()?.Value ?? Item.Status;

        Fields =
        [
            new("Case", $"{Item.CaseNumber} · {Item.CaseSubject}", "/Cases/Overview", null, Item.ServiceCaseId),
            new("Customer", $"{Item.CustomerCode} · {Item.CustomerName}", null, null, null),
            new("Branch", $"{Item.BranchCode} · {Item.BranchName}", "/MasterData/Overview", "branch", Item.BranchId),
            new("Owner / Coordinator", Item.OwnerName, "/Users/Edit", null, Item.OwnerUserId),
            new("Work Type", Item.WorkType, null, null, null),
            new("Status", Item.Status, null, null, null),
            new("Priority", Item.Priority, null, null, null),
            new("Scheduled Start", FormatTime(Item.ScheduledStart), null, null, null),
            new("Scheduled End", FormatTime(Item.ScheduledEnd), null, null, null),
            new("Actual Start", FormatTime(Item.ActualStart), null, null, null),
            new("Completed At", FormatTime(Item.CompletedAt), null, null, null),
            new("Cancelled At", FormatTime(Item.CancelledAt), null, null, null),
            new("Completion Note", Item.CompletionNote ?? "-", null, null, null),
            new("Cancellation Reason", Item.CancellationReason ?? "-", null, null, null),
            new("Service Address", Item.ServiceAddress, null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];
        if (CanViewAssignment)
        {
            Assignments = await (
                from assignment in db.ServiceAssignments.AsNoTracking()
                join technician in db.Users.AsNoTracking()
                    on assignment.TechnicianUserId equals technician.Id
                where assignment.WorkOrderId == Item.Id && !assignment.IsDeleted
                orderby assignment.SequenceNumber
                select new AssignmentRow(
                    assignment.Id,
                    assignment.SequenceNumber,
                    technician.FullName,
                    assignment.Role,
                    assignment.Status,
                    assignment.ScheduledStart,
                    assignment.ScheduledEnd,
                    assignment.ActualStart,
                    assignment.ActualEnd))
                .ToListAsync();
        }
        if (CanViewLineItem)
        {
            LineItems = await (
                from line in db.WorkOrderLineItems.AsNoTracking()
                join product in db.Products.AsNoTracking()
                    on line.ProductId equals product.Id into productJoin
                from product in productJoin.DefaultIfEmpty()
                where line.WorkOrderId == Item.Id && !line.IsDeleted
                orderby line.LineNumber
                select new LineItemRow(
                    line.Id,
                    line.LineNumber,
                    line.ItemType,
                    line.Status,
                    product == null ? null : product.Code + " · " + product.Name,
                    line.Description,
                    line.Uom,
                    line.PlannedQuantity,
                    line.ActualQuantity,
                    line.UnitCost,
                    line.PlannedCost,
                    line.ActualCost))
                .ToListAsync();
        }
        return Page();
    }

    private async Task LoadOptionsAsync(string currentStatus)
    {
        BranchOptions = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        OwnerOptions = await db.Users.AsNoTracking()
            .Where(x => x.Status == UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToListAsync();
        WorkTypeOptions = WorkOrderTypes.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        PriorityOptions = ServiceCasePriorities.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        StatusOptions = AllowedNextStatuses(currentStatus)
            .Select(x => new SelectListItem(x, x))
            .ToList();
    }

    private static IReadOnlyList<string> AllowedNextStatuses(string status) =>
        status switch
        {
            WorkOrderStatuses.Draft =>
            [WorkOrderStatuses.Scheduled, WorkOrderStatuses.Cancelled],
            WorkOrderStatuses.Scheduled =>
            [WorkOrderStatuses.InProgress, WorkOrderStatuses.OnHold, WorkOrderStatuses.Cancelled],
            WorkOrderStatuses.InProgress =>
            [WorkOrderStatuses.OnHold, WorkOrderStatuses.Completed, WorkOrderStatuses.Cancelled],
            WorkOrderStatuses.OnHold =>
            [WorkOrderStatuses.Scheduled, WorkOrderStatuses.InProgress, WorkOrderStatuses.Cancelled],
            _ => []
        };

    private static string Message(WorkOrderResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record WorkOrderDetails(
        Guid Id,
        string Number,
        Guid ServiceCaseId,
        string CaseNumber,
        string CaseSubject,
        string CustomerCode,
        string CustomerName,
        Guid BranchId,
        string BranchCode,
        string BranchName,
        Guid OwnerUserId,
        string OwnerName,
        string Subject,
        string Description,
        string WorkType,
        string Status,
        string Priority,
        string ServiceAddress,
        DateTime? ScheduledStart,
        DateTime? ScheduledEnd,
        DateTime? ActualStart,
        DateTime? CompletedAt,
        DateTime? CancelledAt,
        string? CompletionNote,
        string? CancellationReason,
        long Version);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);

    public sealed record AssignmentRow(
        Guid Id,
        int SequenceNumber,
        string Technician,
        string Role,
        string Status,
        DateTime ScheduledStart,
        DateTime ScheduledEnd,
        DateTime? ActualStart,
        DateTime? ActualEnd);

    public sealed record LineItemRow(
        Guid Id,
        int LineNumber,
        string ItemType,
        string Status,
        string? Product,
        string Description,
        string Uom,
        decimal PlannedQuantity,
        decimal ActualQuantity,
        decimal UnitCost,
        decimal PlannedCost,
        decimal ActualCost);
}
