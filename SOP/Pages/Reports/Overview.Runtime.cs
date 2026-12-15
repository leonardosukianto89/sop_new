using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Reporting;

namespace SOP.Pages.Reports;

public sealed partial class OverviewModel
{
    [BindProperty(SupportsGet = true)] public Guid? SelectedViewId { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? AsOfDate { get; set; }
    [BindProperty, MaxLength(10000)] public string RunParametersJson { get; set; } = "{}";
    [BindProperty, MaxLength(10000)] public string? NewViewFilterJson { get; set; }
    [BindProperty, MaxLength(10000)] public string? NewViewSortJson { get; set; }
    [BindProperty, MaxLength(10000)] public string? NewViewColumnJson { get; set; }
    public ReportDefinition? RunDefinition { get; private set; }
    public bool CanRun { get; private set; }
    public string? RunUnavailable { get; private set; }
    public IReadOnlyList<SavedViewOption> AvailableViews { get; private set; } = [];
    public string? SelectedViewName => AvailableViews.FirstOrDefault(x => x.Id == SelectedViewId)?.Name;
    public string? ExecutionSourceType { get; private set; }
    public Guid? ExecutionSourceId { get; private set; }
    public Guid? ExecutionSavedViewId { get; private set; }
    public DateOnly? ExecutionAsOfDate { get; private set; }
    public string? ExecutionViewName { get; private set; }
    public bool CanRunDashboard { get; private set; }
    public IReadOnlyList<DashboardWidgetRunResult> DashboardResults { get; private set; } = [];
    public sealed record SavedViewOption(Guid Id, string Name, string Scope);

    public async Task<IActionResult> OnPostRunDashboardAsync(Guid id)
    {
        Type = "dashboard"; Id = id;
        var loaded = await LoadAsync();
        if (loaded is not Microsoft.AspNetCore.Mvc.RazorPages.PageResult) return loaded;
        if (!RunInputIsValid()) { Flash = "Gagal: tanggal atau parameter dashboard tidak valid."; return Page(); }
        if (dashboardService is null) { Flash = "Layanan dashboard belum tersedia."; return Page(); }
        var result = await dashboardService.RunAsync(id, AsOfDate!.Value, RunParametersJson, User, HttpContext.RequestAborted);
        DashboardResults = result.Widgets;
        Flash = result.Error ?? $"{DashboardResults.Count(x => x.Succeeded)}/{DashboardResults.Count} widget berhasil dijalankan. Data mengikuti permission dan scope akun saat ini.";
        return Page();
    }

    private async Task<bool> ConfigureRunAsync(ReportDefinition definition, ReportSavedView? fixedView = null)
    {
        RunDefinition = definition;
        NewViewFilterJson ??= "{}";
        NewViewSortJson ??= definition.SortJson;
        NewViewColumnJson ??= definition.ColumnJson;
        AsOfDate ??= await BusinessDateClock.CompanyTodayAsync(db);
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return false;
        AvailableViews = fixedView is not null ? [new(fixedView.Id, fixedView.Name, fixedView.Scope)] :
            await ReportViewAccess.VisibleTo(db, userId).Where(x => x.ReportDefinitionId == definition.Id)
                .OrderBy(x => x.Name).Select(x => new SavedViewOption(x.Id, x.Name, x.Scope)).ToListAsync();
        if (SelectedViewId.HasValue && !AvailableViews.Any(x => x.Id == SelectedViewId)) return false;
        CanRun = definition.Status == ReportDefinitionStatuses.Published &&
            await permissionChecker.HasPermissionAsync(User, definition.RequiredResource, PermissionActions.View);
        RunUnavailable = definition.Status != ReportDefinitionStatuses.Published
            ? "Administrator perlu menguji dan memublikasikan report sebelum dapat dijalankan."
            : !CanRun ? "Akun ini tidak memiliki akses dataset report." : null;
        return true;
    }

    private IActionResult InvalidRun(Guid definitionId)
    {
        Flash = "Gagal: tanggal laporan atau parameter tidak valid.";
        return RunSource(definitionId);
    }
    private bool RunInputIsValid()
    {
        // This page has independent forms; their unsubmitted fields cannot invalidate a report run.
        var inputs = new[] { nameof(Id), nameof(SelectedViewId), nameof(AsOfDate), nameof(RunParametersJson) };
        foreach (var key in ModelState.Keys.Where(x => !inputs.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray()) ModelState.Remove(key);
        return ModelState.IsValid;
    }
    private IActionResult RunDestination(ReportRunResult result, Guid definitionId) => result.Succeeded
        ? RedirectToPage("/Reports/Overview", new { type = "execution", id = result.ExecutionId })
        : RunSource(definitionId);
    private IActionResult RunSource(Guid definitionId) => Type == "saved-view" && SelectedViewId.HasValue
        ? RedirectToPage("/Reports/Overview", new { type = "saved-view", id = SelectedViewId, asOfDate = AsOfDate })
        : RedirectToPage("/Reports/Overview", new { type = "definition", id = definitionId, selectedViewId = SelectedViewId, asOfDate = AsOfDate });

    private async Task LoadExecutionSourceAsync(ReportExecution execution)
    {
        ExecutionSourceType = "definition"; ExecutionSourceId = execution.ReportDefinitionId;
        ExecutionAsOfDate = execution.AsOfDate;
        if (execution.SavedViewId is not { } viewId) return;
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var view = await ReportViewAccess.VisibleTo(db, userId).SingleOrDefaultAsync(x => x.Id == viewId);
        if (view is null) return;
        ExecutionSourceType = "saved-view"; ExecutionSourceId = view.Id;
        ExecutionSavedViewId = view.Id; ExecutionViewName = view.Name;
    }
}
