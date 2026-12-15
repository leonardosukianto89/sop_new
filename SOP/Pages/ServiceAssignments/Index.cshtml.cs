using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.ServiceAssignments;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "schedule";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<AssignmentRow> Items { get; private set; } = [];
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public bool CanViewWorkOrder { get; private set; }
    public bool CanViewCase { get; private set; }
    public int FirstItemNumber => TotalCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "-") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "yyyy-MM-dd HH:mm", empty);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.ServiceAssignment,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanViewWorkOrder = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.WorkOrder,
            PermissionActions.View);
        CanViewCase = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Case,
            PermissionActions.View);
        PageSize = await preferences.GetListPageSizeAsync();
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);

        IEnumerable<AssignmentRow> items = await (
            from assignment in db.ServiceAssignments.AsNoTracking()
            join workOrder in db.WorkOrders.AsNoTracking()
                on assignment.WorkOrderId equals workOrder.Id
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            join technician in db.Users.AsNoTracking()
                on assignment.TechnicianUserId equals technician.Id
            where !assignment.IsDeleted && !workOrder.IsDeleted && !serviceCase.IsDeleted
            select new AssignmentRow(
                assignment.Id,
                assignment.WorkOrderId,
                assignment.SequenceNumber,
                workOrder.Number,
                workOrder.Subject,
                serviceCase.Id,
                serviceCase.Number,
                technician.FullName,
                assignment.Role,
                assignment.Status,
                assignment.Instructions,
                assignment.ScheduledStart,
                assignment.ScheduledEnd,
                assignment.ActualStart,
                assignment.ActualEnd))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.WorkOrderNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.WorkOrderSubject.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.CaseNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Technician.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Role.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Instructions.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("desc", StringComparison.OrdinalIgnoreCase)
            ? "desc"
            : "asc";
        items = ApplySort(items, Sort, Direction == "desc");
        TotalCount = items.Count();
        TotalPages = Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
        CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
        Items = items
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
        return Page();
    }

    public string NextDirection(string column) =>
        Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column) =>
        Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<AssignmentRow> ApplySort(
        IEnumerable<AssignmentRow> items,
        string sort,
        bool descending)
    {
        Func<AssignmentRow, object> selector = sort switch
        {
            "work-order" => x => x.WorkOrderNumber,
            "case" => x => x.CaseNumber,
            "technician" => x => x.Technician,
            "role" => x => x.Role,
            "status" => x => x.Status,
            "actual" => x => x.ActualStart ?? DateTime.MaxValue,
            _ => x => x.ScheduledStart
        };
        return descending
            ? items.OrderByDescending(selector)
            : items.OrderBy(selector);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "work-order" => "work-order",
            "case" => "case",
            "technician" => "technician",
            "role" => "role",
            "status" => "status",
            "actual" => "actual",
            _ => "schedule"
        };

    public sealed record AssignmentRow(
        Guid Id,
        Guid WorkOrderId,
        int SequenceNumber,
        string WorkOrderNumber,
        string WorkOrderSubject,
        Guid CaseId,
        string CaseNumber,
        string Technician,
        string Role,
        string Status,
        string Instructions,
        DateTime ScheduledStart,
        DateTime ScheduledEnd,
        DateTime? ActualStart,
        DateTime? ActualEnd);
}
