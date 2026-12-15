using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Reporting;

namespace SOP.Pages.Reports;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "definition";
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "code";
    [BindProperty(SupportsGet = true)] public string Direction { get; set; } = "asc";
    [BindProperty(SupportsGet = true)] public int CurrentPage { get; set; } = 1;

    public IReadOnlyList<ReportTypeItem> Types { get; private set; } = [];
    public IReadOnlyList<ReportListItem> Items { get; private set; } = [];
    public string Title { get; private set; } = "Report Definition";
    public string Description { get; private set; } =
        "Report builder, saved view, dashboard, schedule, dan audit export.";
    public int PageSize { get; private set; }
    public int TotalCount { get; private set; }
    public int TotalPages { get; private set; }
    public bool CanCreateDefinition { get; private set; }
    public bool CanPrepareDemoSchedules { get; private set; }
    [TempData] public string? ScheduleMessage { get; set; }
    public async Task<IActionResult> OnPostPrepareDemoSchedulesAsync()
    {
        var result = await HttpContext.RequestServices.GetRequiredService<SOPDB.Reporting.ReportScheduleAdministration>()
            .PrepareDemoAsync(User, HttpContext.RequestServices.GetRequiredService<IConfiguration>(), HttpContext.RequestAborted);
        ScheduleMessage = result.Succeeded ? $"Demo schedules prepared: {result.Code}. Enable the scheduler to process due reports automatically." : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage(new { type = "schedule" });
    }
    public int FirstItemNumber => TotalCount == 0 ? 0 : ((CurrentPage - 1) * PageSize) + 1;
    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Reporting,
                PermissionActions.View))
        {
            return Forbid();
        }

        Type = NormalizeType(Type);
        var scheduleConfiguration = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        CanPrepareDemoSchedules = Type == "schedule" && (scheduleConfiguration.GetValue("DemoData:Enabled", false) ||
            scheduleConfiguration.GetValue("Reports:Scheduler:DemoPreparationEnabled", false)) &&
            Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var scheduleAdmin) &&
            await db.Users.AnyAsync(x => x.Id == scheduleAdmin && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active");
        Types = ReportTypes;
        (Title, Description) = TypeDefinition(Type);
        PageSize = await preferences.GetListPageSizeAsync();
        CanCreateDefinition = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Reporting,
            PermissionActions.Create);

        IEnumerable<ReportListItem> items = Type switch
        {
            "saved-view" => await SOPDB.Reporting.ReportViewAccess.VisibleTo(db, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var viewerId) ? viewerId : Guid.Empty)
                .Where(x => !x.IsDeleted)
                .Join(
                    db.ReportDefinitions.AsNoTracking(),
                    view => view.ReportDefinitionId,
                    report => report.Id,
                    (view, report) => new ReportListItem(
                        view.Id,
                        view.Code,
                        view.Name,
                        view.Scope,
                        view.IsDefault ? "Default" : "Saved",
                        $"{report.Code} · {report.DatasetCode}"))
                .ToListAsync(),
            "dashboard" => await SOPDB.Reporting.DashboardAccess.VisibleTo(db,
                    Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var dashboardUser) ? dashboardUser : Guid.Empty)
                .Select(x => new ReportListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.OwnerType,
                    x.IsActive ? "Aktif" : "Nonaktif",
                    (x.IsDefault ? "Default · " : string.Empty) +
                    x.LayoutJson))
                .ToListAsync(),
            "schedule" => await db.ReportSchedules.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Join(
                    db.ReportDefinitions.AsNoTracking(),
                    schedule => schedule.ReportDefinitionId,
                    report => report.Id,
                    (schedule, report) => new ReportListItem(
                        schedule.Id,
                        schedule.Code,
                        schedule.Name,
                        schedule.Frequency,
                        schedule.Status,
                        $"{report.Code} · {schedule.Timezone} · {schedule.OutputFormatsJson}"))
                .ToListAsync(),
            "execution" => await (await SOPDB.Reporting.ReportExecutionAccess.VisibleToAsync(db, User, permissionChecker))
                .Join(
                    db.ReportDefinitions.AsNoTracking(),
                    execution => execution.ReportDefinitionId,
                    report => report.Id,
                    (execution, report) => new ReportListItem(
                        execution.Id,
                        execution.Number,
                        report.Name,
                        execution.OutputFormat,
                        execution.Status,
                        $"{report.Code} · {execution.RowCount} row · {execution.RequestedAt:yyyy-MM-dd HH:mm}"))
                .ToListAsync(),
            _ => await db.ReportDefinitions.AsNoTracking()
                .Where(x => !x.IsDeleted)
                .Select(x => new ReportListItem(
                    x.Id,
                    x.Code,
                    x.Name,
                    x.DatasetCode,
                    x.Status,
                    $"{x.ReportType} · {x.RequiredResource} · Limit {x.PreviewRowLimit}"))
                .ToListAsync()
        };

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            items = items.Where(x =>
                x.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Status.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                x.Summary.Contains(term, StringComparison.OrdinalIgnoreCase));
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

    public string NextDirection(string column)
        => Sort == column && Direction == "asc" ? "desc" : "asc";

    public string SortIndicator(string column)
        => Sort != column ? string.Empty : Direction == "asc" ? "↑" : "↓";

    private static IEnumerable<ReportListItem> ApplySort(
        IEnumerable<ReportListItem> items,
        string sort,
        bool descending)
    {
        Func<ReportListItem, string> selector = sort switch
        {
            "name" => x => x.Name,
            "category" => x => x.Category,
            "status" => x => x.Status,
            "summary" => x => x.Summary,
            _ => x => x.Code
        };
        return descending
            ? items.OrderByDescending(selector, StringComparer.OrdinalIgnoreCase)
            : items.OrderBy(selector, StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeSort(string? sort) =>
        sort?.Trim().ToLowerInvariant() switch
        {
            "name" => "name",
            "category" => "category",
            "status" => "status",
            "summary" => "summary",
            _ => "code"
        };

    private static string NormalizeType(string? type) =>
        type?.Trim().ToLowerInvariant() switch
        {
            "saved-view" => "saved-view",
            "dashboard" => "dashboard",
            "schedule" => "schedule",
            "execution" => "execution",
            _ => "definition"
        };

    private static (string Title, string Description) TypeDefinition(
        string type) => type switch
        {
            "saved-view" => ("Saved View", "Filter, sort, column set, dan scope sharing report."),
            "dashboard" => ("Dashboard", "Widget KPI, table, chart, task, notification, dan shortcut."),
            "schedule" => ("Report Schedule", "Delivery report harian, mingguan, bulanan, atau custom cron."),
            "execution" => ("Report Execution", "Audit preview/export, snapshot as-of, masking, dan secure link."),
            _ => ("Report Definition", "Dataset registry, builder metadata, lifecycle Draft-Tested-Published-Retired.")
        };

    private static readonly ReportTypeItem[] ReportTypes =
    [
        new("definition", "Report Definition"),
        new("saved-view", "Saved View"),
        new("dashboard", "Dashboard"),
        new("schedule", "Schedule"),
        new("execution", "Execution")
    ];

    public sealed record ReportTypeItem(string Key, string Label);
    public sealed record ReportListItem(
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Status,
        string Summary);
}
