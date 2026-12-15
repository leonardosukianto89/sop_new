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

namespace SOP.Pages.ServiceAssignments;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IServiceAssignmentService assignmentService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }

    [BindProperty] public Guid EditTechnicianUserId { get; set; }
    [BindProperty] public string EditRole { get; set; } = ServiceAssignmentRoles.Technician;
    [BindProperty] public string EditInstructions { get; set; } = string.Empty;
    [BindProperty] public DateTime EditScheduledStart { get; set; }
    [BindProperty] public DateTime EditScheduledEnd { get; set; }
    [BindProperty] public string NewStatus { get; set; } = ServiceAssignmentStatuses.Accepted;
    [BindProperty] public string? OutcomeNote { get; set; }

    [TempData] public string? Flash { get; set; }

    public AssignmentDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<SelectListItem> TechnicianOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> RoleOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> StatusOptions { get; private set; } = [];
    public bool CanEdit { get; private set; }

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "-") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "yyyy-MM-dd HH:mm", empty);

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await assignmentService.UpdateAsync(
            new UpdateServiceAssignmentCommand(
                id,
                EditTechnicianUserId,
                EditRole,
                EditInstructions,
                EditScheduledStart,
                EditScheduledEnd,
                version),
            User);
        Flash = Message(result, "Service Assignment berhasil diperbarui.");
        return RedirectToPage("/ServiceAssignments/Overview", new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(Guid id, long version)
    {
        var result = await assignmentService.ChangeStatusAsync(
            new ChangeServiceAssignmentStatusCommand(
                id,
                NewStatus,
                OutcomeNote,
                version),
            User);
        Flash = Message(result, $"Status Service Assignment berhasil diubah ke {NewStatus}.");
        return RedirectToPage("/ServiceAssignments/Overview", new { id });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.ServiceAssignment,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.ServiceAssignment,
            PermissionActions.Edit);

        Item = await (
            from assignment in db.ServiceAssignments.AsNoTracking()
            join workOrder in db.WorkOrders.AsNoTracking()
                on assignment.WorkOrderId equals workOrder.Id
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            join technician in db.Users.AsNoTracking()
                on assignment.TechnicianUserId equals technician.Id
            where assignment.Id == Id && !assignment.IsDeleted
            select new AssignmentDetails(
                assignment.Id,
                assignment.WorkOrderId,
                workOrder.Number,
                workOrder.Subject,
                serviceCase.Number,
                assignment.TechnicianUserId,
                technician.FullName,
                assignment.SequenceNumber,
                assignment.Role,
                assignment.Status,
                assignment.Instructions,
                assignment.ScheduledStart,
                assignment.ScheduledEnd,
                assignment.ActualStart,
                assignment.ActualEnd,
                assignment.OutcomeNote,
                assignment.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);

        TechnicianOptions = await db.Users.AsNoTracking()
            .Where(x => x.Status == UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToListAsync();
        RoleOptions = ServiceAssignmentRoles.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        StatusOptions = AllowedNextStatuses(Item.Status)
            .Select(x => new SelectListItem(x, x))
            .ToList();

        EditTechnicianUserId = Item.TechnicianUserId;
        EditRole = Item.Role;
        EditInstructions = Item.Instructions;
        EditScheduledStart = Item.ScheduledStart;
        EditScheduledEnd = Item.ScheduledEnd;
        NewStatus = StatusOptions.FirstOrDefault()?.Value ?? Item.Status;
        Fields =
        [
            new("Work Order", $"{Item.WorkOrderNumber} · {Item.WorkOrderSubject}", "/WorkOrders/Overview", Item.WorkOrderId),
            new("Technician", Item.TechnicianName, "/Users/Edit", Item.TechnicianUserId),
            new("Sequence", $"#{Item.SequenceNumber}", null, null),
            new("Role", Item.Role, null, null),
            new("Status", Item.Status, null, null),
            new("Scheduled Start", FormatTime(Item.ScheduledStart), null, null),
            new("Scheduled End", FormatTime(Item.ScheduledEnd), null, null),
            new("Actual Start", FormatTime(Item.ActualStart), null, null),
            new("Actual End", FormatTime(Item.ActualEnd), null, null),
            new("Outcome Note", Item.OutcomeNote ?? "-", null, null),
            new("Version", Item.Version.ToString(), null, null)
        ];
        return Page();
    }

    private static IReadOnlyList<string> AllowedNextStatuses(string status) =>
        status switch
        {
            ServiceAssignmentStatuses.Assigned =>
            [
                ServiceAssignmentStatuses.Accepted,
                ServiceAssignmentStatuses.Declined,
                ServiceAssignmentStatuses.Cancelled
            ],
            ServiceAssignmentStatuses.Accepted =>
            [ServiceAssignmentStatuses.InProgress, ServiceAssignmentStatuses.Cancelled],
            ServiceAssignmentStatuses.InProgress =>
            [ServiceAssignmentStatuses.Completed, ServiceAssignmentStatuses.Cancelled],
            _ => []
        };

    private static string Message(ServiceAssignmentResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record AssignmentDetails(
        Guid Id,
        Guid WorkOrderId,
        string WorkOrderNumber,
        string WorkOrderSubject,
        string CaseNumber,
        Guid TechnicianUserId,
        string TechnicianName,
        int SequenceNumber,
        string Role,
        string Status,
        string Instructions,
        DateTime ScheduledStart,
        DateTime ScheduledEnd,
        DateTime? ActualStart,
        DateTime? ActualEnd,
        string? OutcomeNote,
        long Version);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        Guid? Id);
}
