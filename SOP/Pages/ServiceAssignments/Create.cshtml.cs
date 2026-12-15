using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.ServiceAssignments;

public sealed class CreateModel(
    ApplicationDbContext db,
    IServiceAssignmentService assignmentService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid WorkOrderId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();

    public WorkOrderSummary? Parent { get; private set; }
    public IReadOnlyList<SelectListItem> TechnicianOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> RoleOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        if (!await LoadAsync())
        {
            return NotFound();
        }
        var start = Parent!.ScheduledStart ?? DateTime.UtcNow.AddHours(1);
        Input.ScheduledStart = start;
        Input.ScheduledEnd = Parent.ScheduledEnd ?? start.AddHours(2);
        return Page();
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

        var result = await assignmentService.CreateAsync(
            new CreateServiceAssignmentCommand(
                WorkOrderId,
                Input.TechnicianUserId,
                Input.Role,
                Input.Instructions,
                Input.ScheduledStart,
                Input.ScheduledEnd),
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
            "/ServiceAssignments/Overview",
            new { id = result.Id });
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.ServiceAssignment,
            PermissionActions.Create);

    private async Task<bool> LoadAsync()
    {
        Parent = await (
            from workOrder in db.WorkOrders.AsNoTracking()
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            where workOrder.Id == WorkOrderId &&
                  !workOrder.IsDeleted &&
                  workOrder.Status != WorkOrderStatuses.Completed &&
                  workOrder.Status != WorkOrderStatuses.Cancelled
            select new WorkOrderSummary(
                workOrder.Id,
                workOrder.Number,
                workOrder.Subject,
                serviceCase.Number,
                workOrder.ScheduledStart,
                workOrder.ScheduledEnd))
            .SingleOrDefaultAsync();
        if (Parent is null)
        {
            return false;
        }

        TechnicianOptions = await db.Users.AsNoTracking()
            .Where(x => x.Status == UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToListAsync();
        RoleOptions = ServiceAssignmentRoles.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        if (Input.TechnicianUserId == Guid.Empty &&
            Guid.TryParse(TechnicianOptions.FirstOrDefault()?.Value, out var technicianId))
        {
            Input.TechnicianUserId = technicianId;
        }
        return true;
    }

    public sealed class InputModel
    {
        public Guid TechnicianUserId { get; set; }
        public string Role { get; set; } = ServiceAssignmentRoles.Technician;
        public string Instructions { get; set; } = string.Empty;
        public DateTime ScheduledStart { get; set; }
        public DateTime ScheduledEnd { get; set; }
    }

    public sealed record WorkOrderSummary(
        Guid Id,
        string Number,
        string Subject,
        string CaseNumber,
        DateTime? ScheduledStart,
        DateTime? ScheduledEnd);
}
