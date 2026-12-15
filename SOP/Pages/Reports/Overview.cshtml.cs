using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOP.Pages.Reports;

public sealed partial class OverviewModel(
    ApplicationDbContext db,
    IReportingService reportingService,
    IPermissionChecker permissionChecker,
    IReportDashboardService? dashboardService = null) : PageModel
{
    public IReadOnlyList<ChartBar> ChartBars { get; private set; } = [];
    public sealed record ChartBar(string Label, decimal Value);

    private static IReadOnlyList<ChartBar> ReadChart(string configuration, SOPDB.Reporting.ReportTable? table)
    {
        if (table is null) return [];
        try
        {
            using var json = System.Text.Json.JsonDocument.Parse(configuration);
            var root = json.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !root.TryGetProperty("type", out var type) || type.GetString() != "Bar" ||
                !root.TryGetProperty("category", out var category) || !root.TryGetProperty("measure", out var measure))
                return [];
            var categoryKey = category.GetString();
            var measureKey = measure.GetString();
            if (categoryKey is null || measureKey is null || !table.Columns.Contains(categoryKey) || !table.Columns.Contains(measureKey))
                return [];
            var bars = new List<ChartBar>();
            foreach (var row in table.Rows.Take(30))
                if (row.GetValueOrDefault(measureKey) is System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } value && value.TryGetDecimal(out var amount))
                    bars.Add(new(SOPDB.Reporting.ReportFileWriter.Value(row.GetValueOrDefault(categoryKey)), amount));
            return bars;
        }
        catch (Exception error) when (error is System.Text.Json.JsonException or InvalidOperationException)
        {
            return [];
        }
    }

    public SOPDB.Reporting.ReportTable? ResultTable { get; private set; }
    public IReadOnlyList<ExportFile> ExportFiles { get; private set; } = [];
    public sealed record ExportFile(Guid Id, string Name, string Status, string? Error);
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "definition";
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public string NewViewName { get; set; } = string.Empty;
    [BindProperty] public string NewScheduleName { get; set; } = string.Empty;
    [BindProperty] public string NewScheduleFrequency { get; set; } =
        ReportScheduleFrequencies.Daily;
    [BindProperty] public bool ScheduleCsv { get; set; } = true;
    [BindProperty] public bool ScheduleXlsx { get; set; }
    [BindProperty] public bool SchedulePdf { get; set; } = true;
    [BindProperty] public string ScheduleTimezone { get; set; } = "Asia/Jakarta";
    [BindProperty] public string ScheduleCron { get; set; } = "0 8 * * 1-5";
    [BindProperty] public TimeOnly ScheduleTime { get; set; } = new(8, 0);
    [BindProperty] public DateOnly ScheduleFrom { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty] public DateOnly? ScheduleTo { get; set; }

    [TempData] public string? Flash { get; set; }

    public string Breadcrumb { get; private set; } = "Reporting";
    public string Title { get; private set; } = "Reporting";
    public string Code { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<RelatedSection> Sections { get; private set; } = [];
    public ReportDefinition? Definition { get; private set; }
    public bool CanCreate { get; private set; }
    public bool CanTest { get; private set; }
    public bool CanPublish { get; private set; }
    public bool CanExport { get; private set; }
    public ReportSchedule? Schedule { get; private set; }
    public bool CanManageSchedule { get; private set; }
    public IReadOnlyList<ReportScheduleRun> ScheduleRuns { get; private set; } = [];
    public IReadOnlyList<ReportScheduleDelivery> ScheduleDeliveries { get; private set; } = [];
    public IReadOnlyList<ScheduledFile> ScheduledFiles { get; private set; } = [];
    public sealed record ScheduledFile(Guid RunId, Guid ExportId, string Format, string Status);
    [BindProperty] public long ScheduleVersion { get; set; }

    public async Task<IActionResult> OnPostScheduleActionAsync(Guid id, string action)
    {
        var service = HttpContext.RequestServices.GetRequiredService<SOPDB.Reporting.ReportScheduleAdministration>();
        var result = await service.ChangeAsync(id, ScheduleVersion, action, User, HttpContext.RequestAborted);
        Flash = result.Succeeded ? "Schedule updated." : SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RedirectToPage(new { type = "schedule", id });
    }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostTestAsync(Guid id)
    {
        var definition = await db.ReportDefinitions.SingleOrDefaultAsync(x =>
            x.Id == id &&
            !x.IsDeleted);
        if (definition is null)
        {
            return NotFound();
        }
        var result = await reportingService.TestDefinitionAsync(
            definition.Id,
            definition.Version,
            User);
        Flash = Message(result, "Report berhasil ditest.");
        return RedirectToPage(
            "/Reports/Overview",
            new { type = "definition", id = definition.Id });
    }

    public async Task<IActionResult> OnPostPublishAsync(Guid id)
    {
        var definition = await db.ReportDefinitions.SingleOrDefaultAsync(x =>
            x.Id == id &&
            !x.IsDeleted);
        if (definition is null)
        {
            return NotFound();
        }
        var result = await reportingService.PublishDefinitionAsync(
            definition.Id,
            definition.Version,
            User);
        Flash = Message(result, "Report berhasil dipublish.");
        return RedirectToPage(
            "/Reports/Overview",
            new { type = "definition", id = definition.Id });
    }

    public async Task<IActionResult> OnPostSaveViewAsync(Guid id)
    {
        var definition = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (definition is null)
        {
            return NotFound();
        }
        var result = await reportingService.SaveViewAsync(
            new SaveReportViewCommand(
                definition.Id,
                string.IsNullOrWhiteSpace(NewViewName)
                    ? $"View {definition.Code}"
                    : NewViewName,
                SavedViewScopes.Private,
                null,
                null,
                string.IsNullOrWhiteSpace(NewViewFilterJson) ? "{}" : NewViewFilterJson,
                string.IsNullOrWhiteSpace(NewViewSortJson) ? definition.SortJson : NewViewSortJson,
                string.IsNullOrWhiteSpace(NewViewColumnJson) ? definition.ColumnJson : NewViewColumnJson,
                false),
            User);
        Flash = Message(result, "Saved View berhasil dibuat.");
        return RedirectToPage(
            "/Reports/Overview",
            new { type = "definition", id = definition.Id });
    }

    public async Task<IActionResult> OnPostCreateScheduleAsync(Guid id)
    {
        var scheduleInputs = new[] { nameof(Id), nameof(NewScheduleName), nameof(NewScheduleFrequency), nameof(ScheduleTimezone),
            nameof(ScheduleCron), nameof(ScheduleTime), nameof(ScheduleFrom), nameof(ScheduleTo), nameof(ScheduleCsv), nameof(ScheduleXlsx), nameof(SchedulePdf) };
        foreach (var key in ModelState.Keys.Where(x => !scheduleInputs.Contains(x, StringComparer.OrdinalIgnoreCase)).ToArray()) ModelState.Remove(key);
        if (!ModelState.IsValid)
        {
            Flash = "Invalid schedule date or delivery time.";
            return RedirectToPage(new { type = "definition", id });
        }
        var definition = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (definition is null)
        {
            return NotFound();
        }
        if (!Guid.TryParse(
                User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var actorId))
        {
            Flash = "Gagal: user aktif tidak valid untuk recipient schedule.";
            return RedirectToPage(
                "/Reports/Overview",
                new { type = "definition", id = definition.Id });
        }

        var formats = new List<string>();
        if (ScheduleCsv) formats.Add(ReportOutputFormats.Csv);
        if (ScheduleXlsx) formats.Add(ReportOutputFormats.Xlsx);
        if (SchedulePdf) formats.Add(ReportOutputFormats.Pdf);
        if (formats.Count == 0)
        {
            formats.Add(ReportOutputFormats.Csv);
        }

        var result = await reportingService.CreateScheduleAsync(
            new CreateReportScheduleCommand(
                definition.Id,
                await SOPDB.Reporting.ReportViewAccess.VisibleTo(db, actorId).Where(x => x.ReportDefinitionId == definition.Id && x.IsDefault)
                    .OrderByDescending(x => x.OwnerUserId == actorId).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(),
                string.IsNullOrWhiteSpace(NewScheduleName)
                    ? $"Schedule {definition.Code}"
                    : NewScheduleName,
                string.IsNullOrWhiteSpace(NewScheduleFrequency)
                    ? ReportScheduleFrequencies.Daily
                    : NewScheduleFrequency,
                ScheduleTimezone,
                NewScheduleFrequency == ReportScheduleFrequencies.Custom
                    ? ScheduleCron
                    : null,
                ScheduleTime,
                ScheduleFrom,
                ScheduleTo,
                formats,
                [actorId],
                SchedulePdf,
                72,
                3),
            User);
        Flash = Message(result, "Report Schedule berhasil dibuat.");
        return RedirectToPage(
            "/Reports/Overview",
            new { type = "definition", id = definition.Id });
    }

    public async Task<IActionResult> OnPostPreviewAsync(Guid id)
    {
        if (!RunInputIsValid()) return InvalidRun(id);
        var result = await reportingService.RunAsync(
            new RunReportCommand(
                id,
                SelectedViewId,
                AsOfDate ?? await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db),
                RunParametersJson,
                ReportOutputFormats.Screen),
            User);
        Flash = result.Succeeded
            ? $"Preview berhasil: {result.ExecutionNumber}, {result.RowCount} row."
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RunDestination(result, id);
    }

    public async Task<IActionResult> OnPostExportAsync(Guid id, string format)
    {
        if (!RunInputIsValid()) return InvalidRun(id);
        var normalized = format?.Trim().ToUpperInvariant();
        var result = await reportingService.ExportAsync(
            new RunReportCommand(
                id,
                SelectedViewId,
                AsOfDate ?? await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db),
                RunParametersJson,
                normalized ?? ReportOutputFormats.Csv),
            User);
        Flash = result.Succeeded
            ? $"Export {normalized} berhasil: {result.ExecutionNumber}."
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);
        return RunDestination(result, id);
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Reporting,
                PermissionActions.View))
        {
            return Forbid();
        }
        Type = NormalizeType(Type);
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Reporting,
            PermissionActions.Create);
        CanTest = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Reporting,
            PermissionActions.Test);
        CanPublish = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Reporting,
            PermissionActions.Publish);
        CanExport = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Reporting,
            PermissionActions.Export);

        return Type switch
        {
            "saved-view" => await LoadSavedViewAsync(),
            "dashboard" => await LoadDashboardAsync(),
            "schedule" => await LoadScheduleAsync(),
            "execution" => await LoadExecutionAsync(),
            _ => await LoadDefinitionAsync()
        };
    }

    private async Task<IActionResult> LoadDefinitionAsync()
    {
        Definition = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (Definition is null)
        {
            return NotFound();
        }
        Breadcrumb = $"Reporting > {Definition.Code}";
        Title = Definition.Name;
        Code = Definition.Code;
        Status = Definition.Status;
        Summary =
            $"{Definition.DatasetCode} · {Definition.ReportType} · {Definition.RequiredResource}";
        Fields =
        [
            new("Dataset", Definition.DatasetCode),
            new("Required Resource", Definition.RequiredResource),
            new("Report Type", Definition.ReportType),
            new("Preview Limit", Definition.PreviewRowLimit.ToString()),
            new("System Report", Definition.IsSystem ? "Ya" : "Tidak"),
            new("Version", Definition.Version.ToString()),
            new("Published At", FormatDate(Definition.PublishedAt)),

        ];
        Sections = await LoadDefinitionSectionsAsync(Definition.Id);
        if (!await ConfigureRunAsync(Definition)) return NotFound();
        return Page();
    }

    private async Task<IActionResult> LoadSavedViewAsync()
    {
        var view = await SOPDB.Reporting.ReportViewAccess.VisibleTo(db, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var viewerId) ? viewerId : Guid.Empty)
            .SingleOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (view is null)
        {
            return NotFound();
        }
        var report = await db.ReportDefinitions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == view.ReportDefinitionId && !x.IsDeleted);
        if (report is null) return NotFound();
        SelectedViewId = view.Id;
        ModelState.Remove(nameof(SelectedViewId));
        if (!await ConfigureRunAsync(report, view)) return NotFound();
        Breadcrumb = $"{report.Code} > {view.Code}";
        Title = view.Name;
        Code = view.Code;
        Status = view.IsDefault ? "Default" : "Saved";
        Summary = $"{view.Scope} · {report.Code}";
        Fields =
        [
            new("Report", $"{report.Code} · {report.Name}"),
            new("Scope", view.Scope),
            new("Default", view.IsDefault ? "Ya" : "Tidak"),
            new("Filter", view.FilterJson),
            new("Sort", view.SortJson),
            new("Column", view.ColumnJson)
        ];
        Sections =
        [
            new(
                "Report Definition",
                [new RelatedRow(
                    "definition",
                    report.Id,
                    report.Code,
                    report.Name,
                    report.DatasetCode,
                    report.Status,
                    report.RequiredResource)]),
            new(
                "Schedule",
                await db.ReportSchedules.AsNoTracking()
                    .Where(x => x.SavedViewId == view.Id && !x.IsDeleted)
                    .Select(x => new RelatedRow(
                        "schedule",
                        x.Id,
                        x.Code,
                        x.Name,
                        x.Frequency,
                        x.Status,
                        x.Timezone))
                    .ToListAsync())
        ];
        return Page();
    }

    private async Task<IActionResult> LoadDashboardAsync()
    {
        var dashboard = await SOPDB.Reporting.DashboardAccess.VisibleTo(db,
                Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var dashboardUser) ? dashboardUser : Guid.Empty)
            .SingleOrDefaultAsync(x => x.Id == Id);
        if (dashboard is null)
        {
            return NotFound();
        }
        Breadcrumb = $"Dashboard > {dashboard.Code}";
        Title = dashboard.Name;
        Code = dashboard.Code;
        Status = dashboard.IsActive ? "Aktif" : "Nonaktif";
        Summary = dashboard.OwnerType;
        CanRunDashboard = dashboard.IsActive;
        AsOfDate ??= await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(db);
        Fields =
        [
            new("Owner Type", dashboard.OwnerType),
            new("Default", dashboard.IsDefault ? "Ya" : "Tidak"),
            new("Layout", dashboard.LayoutJson),
            new("Version", dashboard.Version.ToString())
        ];
        Sections =
        [
            new(
                "Widget",
                await db.DashboardWidgets.AsNoTracking()
                    .Where(x => x.DashboardId == dashboard.Id)
                    .Select(x => new RelatedRow(
                        x.ReportDefinitionId.HasValue
                            ? "definition"
                            : "dashboard",
                        x.ReportDefinitionId ?? x.Id,
                        x.WidgetKey,
                        x.Title,
                        x.WidgetType,
                        "Widget",
                        x.DrilldownRoute ?? x.ConfigurationJson))
                    .ToListAsync())
        ];
        return Page();
    }

    private async Task<IActionResult> LoadScheduleAsync()
    {
        var schedule = await db.ReportSchedules.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == Id && !x.IsDeleted);
        if (schedule is null)
        {
            return NotFound();
        }
        var report = await db.ReportDefinitions.AsNoTracking()
            .SingleAsync(x => x.Id == schedule.ReportDefinitionId);
        if (!await permissionChecker.HasPermissionAsync(User, report.RequiredResource, PermissionActions.View)) return Forbid();
        var actor = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) ? actorId : Guid.Empty;
        var admin = await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active");
        var recipients = System.Text.Json.JsonSerializer.Deserialize<Guid[]>(schedule.RecipientUserIdsJson) ?? [];
        if (!admin && schedule.CreatedBy != actor && !recipients.Contains(actor)) return Forbid();
        Schedule = schedule;
        CanManageSchedule = CanCreate && (admin || schedule.CreatedBy == actor);
        ScheduleRuns = await db.ReportScheduleRuns.AsNoTracking().Where(x => x.ScheduleId == Id).OrderByDescending(x => x.CreatedAt).Take(30).ToListAsync();
        var runIds = ScheduleRuns.Select(x => x.Id).ToArray();
        ScheduleDeliveries = await db.ReportScheduleDeliveries.AsNoTracking().Where(x => runIds.Contains(x.RunId) && (admin || x.RecipientUserId == actor)).OrderByDescending(x => x.DeliveredAt).ToListAsync();
        ScheduledFiles = await (from output in db.ReportScheduleOutputs.AsNoTracking()
            join artifact in db.ReportArtifacts.AsNoTracking() on output.ExportId equals artifact.ReportExportId
            where runIds.Contains(output.RunId) && output.RecipientUserId == actor
            select new ScheduledFile(output.RunId, output.ExportId, output.Format, artifact.Status)).ToListAsync();
        Breadcrumb = $"{report.Code} > {schedule.Code}";
        Title = schedule.Name;
        Code = schedule.Code;
        Status = schedule.Status;
        Summary = $"{schedule.Frequency} · {schedule.Timezone}";
        Fields =
        [
            new("Report", $"{report.Code} · {report.Name}"),
            new("Frequency", schedule.Frequency),
            new("Timezone", schedule.Timezone),
            new("Delivery Time", schedule.DeliveryTime?.ToString() ?? "-"),
            new("Valid From", schedule.ValidFrom.ToString("yyyy-MM-dd")),
            new("Valid To", schedule.ValidTo?.ToString("yyyy-MM-dd") ?? "-"),
            new("Output", schedule.OutputFormatsJson),
            new("Recipients", schedule.RecipientUserIdsJson),
            new("Secure Link Hours", schedule.SecureLinkExpiresInHours.ToString()),
            new("Retry Limit", schedule.RetryLimit.ToString())
        ];
        Sections =
        [
            new(
                "Report Definition",
                [new RelatedRow(
                    "definition",
                    report.Id,
                    report.Code,
                    report.Name,
                    report.DatasetCode,
                    report.Status,
                    report.RequiredResource)])
        ];
        return Page();
    }

    private async Task<IActionResult> LoadExecutionAsync()
    {
        var execution = await db.ReportExecutions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == Id);
        if (execution is null)
        {
            return NotFound();
        }
        var report = await db.ReportDefinitions.AsNoTracking()
            .SingleAsync(x => x.Id == execution.ReportDefinitionId);
        if (execution.RequestedBy != Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)) return Forbid();
        if (!await permissionChecker.HasPermissionAsync(User, report.RequiredResource, PermissionActions.View)) return Forbid();
        if (execution.PermissionScopeHash != await SOPDB.Reporting.ReportPermissionFingerprint.GetAsync(db, User, report.RequiredResource, HttpContext.RequestAborted, report.DatasetCode)) return Forbid();
        ResultTable = System.Text.Json.JsonSerializer.Deserialize<SOPDB.Reporting.ReportTable>(execution.ResultJson);
        ChartBars = ReadChart(report.VisualizationJson, ResultTable);
        await LoadExecutionSourceAsync(execution);
        ExportFiles = await (from export in db.ReportExports.AsNoTracking() join artifact in db.ReportArtifacts.AsNoTracking()
            on export.Id equals artifact.ReportExportId where export.ReportExecutionId == execution.Id
            select new ExportFile(export.Id, export.FileName, artifact.Status, artifact.Error)).ToListAsync();
        Breadcrumb = $"{report.Code} > {execution.Number}";
        Title = report.Name;
        Code = execution.Number;
        Status = execution.Status;
        Summary = $"{execution.OutputFormat} · {execution.RowCount} row";
        Fields =
        [
            new("Report", $"{report.Code} · {report.Name}"),
            new("Requested At", execution.RequestedAt.ToString("yyyy-MM-dd HH:mm")),
            new("As-of Date", execution.AsOfDate?.ToString("yyyy-MM-dd") ?? "-"),
            new("Output Format", execution.OutputFormat),
            new("Row Count", execution.RowCount.ToString()),
            new("Snapshot Key", execution.SnapshotKey),
            new("Permission Scope Hash", execution.PermissionScopeHash)
        ];
        Sections =
        [
            new(
                "Export",
                await db.ReportExports.AsNoTracking()
                    .Where(x => x.ReportExecutionId == execution.Id)
                    .Select(x => new RelatedRow(
                        "execution",
                        execution.Id,
                        x.ExportFormat,
                        x.FileName,
                        x.MaskingApplied ? "Masked" : "Unmasked",
                        x.SensitiveFieldsSuppressed ? "Sensitive Suppressed" : "Full",
                        x.ExpiresAt.ToString("yyyy-MM-dd HH:mm")))
                    .ToListAsync()),
            new(
                "Report Definition",
                [new RelatedRow(
                    "definition",
                    report.Id,
                    report.Code,
                    report.Name,
                    report.DatasetCode,
                    report.Status,
                    report.RequiredResource)])
        ];
        return Page();
    }

    private async Task<IReadOnlyList<RelatedSection>>
        LoadDefinitionSectionsAsync(Guid reportDefinitionId)
    {
        var savedViews = await SOPDB.Reporting.ReportViewAccess.VisibleTo(db, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var viewerId) ? viewerId : Guid.Empty)
            .Where(x => x.ReportDefinitionId == reportDefinitionId && !x.IsDeleted)
            .Select(x => new RelatedRow(
                "saved-view",
                x.Id,
                x.Code,
                x.Name,
                x.Scope,
                x.IsDefault ? "Default" : "Saved",
                x.FilterJson))
            .ToListAsync();
        var schedules = await db.ReportSchedules.AsNoTracking()
            .Where(x => x.ReportDefinitionId == reportDefinitionId && !x.IsDeleted)
            .Select(x => new RelatedRow(
                "schedule",
                x.Id,
                x.Code,
                x.Name,
                x.Frequency,
                x.Status,
                x.Timezone))
            .ToListAsync();
        var executions = await (await SOPDB.Reporting.ReportExecutionAccess.VisibleToAsync(db, User, permissionChecker))
            .Where(x => x.ReportDefinitionId == reportDefinitionId)
            .OrderByDescending(x => x.RequestedAt)
            .Take(20)
            .Select(x => new RelatedRow(
                "execution",
                x.Id,
                x.Number,
                x.OutputFormat,
                x.AsOfDate.HasValue
                    ? x.AsOfDate.Value.ToString("yyyy-MM-dd")
                    : "-",
                x.Status,
                $"{x.RowCount} row"))
            .ToListAsync();
        var dashboards = (await db.DashboardWidgets.AsNoTracking()
                .Where(x => x.ReportDefinitionId == reportDefinitionId)
                .Join(
                    SOPDB.Reporting.DashboardAccess.VisibleTo(db, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var dashboardViewer) ? dashboardViewer : Guid.Empty),
                    widget => widget.DashboardId,
                    dashboard => dashboard.Id,
                    (widget, dashboard) => new RelatedRow(
                        "dashboard",
                        dashboard.Id,
                        dashboard.Code,
                        dashboard.Name,
                        widget.WidgetType,
                        dashboard.IsActive ? "Aktif" : "Nonaktif",
                        widget.Title))
                .ToListAsync())
            .Distinct()
            .ToList();
        return
        [
            new("Saved View", savedViews),
            new("Dashboard", dashboards),
            new("Schedule", schedules),
            new("Execution", executions)
        ];
    }

    private static string NormalizeType(string? type) =>
        type?.Trim().ToLowerInvariant() switch
        {
            "saved-view" => "saved-view",
            "dashboard" => "dashboard",
            "schedule" => "schedule",
            "execution" => "execution",
            _ => "definition"
        };

    private static string FormatDate(DateTime? value) =>
        value?.ToString("yyyy-MM-dd HH:mm") ?? "-";

    private static string Message(ReportingResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record OverviewField(string Label, string Value);
    public sealed record RelatedSection(
        string Title,
        IReadOnlyList<RelatedRow> Rows);
    public sealed record RelatedRow(
        string Type,
        Guid Id,
        string Code,
        string Name,
        string Category,
        string Status,
        string Summary);
}
