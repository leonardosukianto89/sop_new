using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.WorkOrders;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "updated";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "desc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<WorkOrderRow> Items { get; private set; } = [];
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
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
                PermissionResources.WorkOrder,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanViewCase = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Case,
            PermissionActions.View);
        PageSize = await preferences.GetListPageSizeAsync();
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);

        IEnumerable<WorkOrderRow> items = await (
            from workOrder in db.WorkOrders.AsNoTracking()
            join serviceCase in db.ServiceCases.AsNoTracking()
                on workOrder.ServiceCaseId equals serviceCase.Id
            join partner in db.BusinessPartners.AsNoTracking()
                on serviceCase.BusinessPartnerId equals partner.Id
            join branch in db.Branches.AsNoTracking()
                on workOrder.BranchId equals branch.Id
            join owner in db.Users.AsNoTracking()
                on workOrder.OwnerUserId equals owner.Id
            where !workOrder.IsDeleted && !serviceCase.IsDeleted
            select new WorkOrderRow(
                workOrder.Id,
                workOrder.Number,
                workOrder.Subject,
                serviceCase.Id,
                serviceCase.Number,
                partner.Code + " · " + partner.Name,
                branch.Code + " · " + branch.Name,
                owner.FullName,
                workOrder.WorkType,
                workOrder.Status,
                workOrder.Priority,
                workOrder.ScheduledStart,
                workOrder.ScheduledEnd,
                workOrder.UpdatedAt))
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Number.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Subject.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.CaseNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Customer.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Branch.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Owner.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.WorkType.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Priority.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        Sort = NormalizeSort(Sort);
        Direction = Direction.Equals("asc", StringComparison.OrdinalIgnoreCase)
            ? "asc"
            : "desc";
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

    private static IEnumerable<WorkOrderRow> ApplySort(
        IEnumerable<WorkOrderRow> items,
        string sort,
        bool descending)
    {
        Func<WorkOrderRow, object> selector = sort switch
        {
            "number" => x => x.Number,
            "case" => x => x.CaseNumber,
            "subject" => x => x.Subject,
            "customer" => x => x.Customer,
            "branch" => x => x.Branch,
            "owner" => x => x.Owner,
            "type" => x => x.WorkType,
            "priority" => x => x.Priority,
            "status" => x => x.Status,
            "schedule" => x => x.ScheduledStart ?? DateTime.MaxValue,
            _ => x => x.UpdatedAt
        };
        return descending
            ? items.OrderByDescending(selector)
            : items.OrderBy(selector);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "number" => "number",
            "case" => "case",
            "subject" => "subject",
            "customer" => "customer",
            "branch" => "branch",
            "owner" => "owner",
            "type" => "type",
            "priority" => "priority",
            "status" => "status",
            "schedule" => "schedule",
            _ => "updated"
        };

    public sealed record WorkOrderRow(
        Guid Id,
        string Number,
        string Subject,
        Guid CaseId,
        string CaseNumber,
        string Customer,
        string Branch,
        string Owner,
        string WorkType,
        string Status,
        string Priority,
        DateTime? ScheduledStart,
        DateTime? ScheduledEnd,
        DateTime UpdatedAt);
}
