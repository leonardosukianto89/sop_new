using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed class ReportDashboardService(ApplicationDbContext db, IReportingService reports, IPermissionChecker permissions,
    ILogger<ReportDashboardService>? logger = null) : IReportDashboardService
{
    public async Task<DashboardRunResult> RunAsync(Guid dashboardId, DateOnly asOfDate, string parametersJson,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !await permissions.HasPermissionAsync(principal, PermissionResources.Reporting, PermissionActions.View))
            return new(false, [], "Tidak memiliki akses menjalankan dashboard.");
        var dashboard = await DashboardAccess.VisibleTo(db, actor).SingleOrDefaultAsync(x => x.Id == dashboardId && x.IsActive, cancellationToken);
        if (dashboard is null) return new(false, [], "Dashboard aktif tidak tersedia untuk akun ini.");
        JsonObject parameters;
        try { parameters = JsonNode.Parse(parametersJson) as JsonObject ?? throw new InvalidOperationException("Parameter harus berupa JSON object."); }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException) { return new(false, [], exception.Message); }
        var widgets = await db.DashboardWidgets.AsNoTracking().Where(x => x.DashboardId == dashboard.Id).OrderBy(x => x.WidgetKey).ToListAsync(cancellationToken);
        if (widgets.Count is 0 or > 24) return new(false, [], "Dashboard memerlukan satu sampai 24 widget.");
        var results = new List<DashboardWidgetRunResult>();
        foreach (var widget in widgets)
        {
            var item = new DashboardWidgetRunResult(widget.Id, widget.WidgetKey, widget.Title, widget.WidgetType) { ReportDefinitionId = widget.ReportDefinitionId };
            if (!widget.ReportDefinitionId.HasValue) { results.Add(item with { Error = "Pilih Report Definition pada konfigurasi widget." }); continue; }
            try
            {
                var configuration = JsonNode.Parse(widget.ConfigurationJson) as JsonObject ?? throw new InvalidOperationException("Konfigurasi widget harus berupa JSON object.");
                var filters = configuration["filter"]?.DeepClone() ?? new JsonObject();
                if (filters is not JsonObject) throw new InvalidOperationException("Filter widget harus berupa JSON object.");
                var effectiveParameters = new JsonObject { ["all"] = new JsonArray(parameters.DeepClone(), filters) }.ToJsonString();
                var run = await reports.RunAsync(new(widget.ReportDefinitionId.Value, widget.SavedViewId, asOfDate, effectiveParameters, ReportOutputFormats.Screen), principal, cancellationToken);
                if (!run.Succeeded) { results.Add(item with { Error = string.Join("; ", run.Errors ?? []) }); continue; }
                var execution = await db.ReportExecutions.AsNoTracking().SingleAsync(x => x.Id == run.ExecutionId && x.RequestedBy == actor, cancellationToken);
                var definition = await db.ReportDefinitions.AsNoTracking().SingleAsync(x => x.Id == execution.ReportDefinitionId, cancellationToken);
                if (execution.PermissionScopeHash != await ReportPermissionFingerprint.GetAsync(db, principal, definition.RequiredResource, cancellationToken, definition.DatasetCode))
                    throw new InvalidOperationException("Permission atau scope berubah. Jalankan ulang dashboard.");
                var table = JsonSerializer.Deserialize<ReportTable>(execution.ResultJson) ?? throw new InvalidOperationException("Snapshot report tidak tersedia.");
                var viewName = widget.SavedViewId is { } viewId ? await ReportViewAccess.VisibleTo(db, actor).Where(x => x.Id == viewId).Select(x => x.Name).SingleOrDefaultAsync(cancellationToken) : null;
                item = item with { ExecutionId = execution.Id, ExecutionNumber = execution.Number, SnapshotAtUtc = execution.RequestedAt,
                    SavedViewName = viewName, EffectiveFilterJson = execution.EffectiveFilterJson, Columns = table.Columns, Rows = table.Rows };
                results.Add(Present(item, configuration));
            }
            catch (Exception exception) when (exception is InvalidOperationException or JsonException or FormatException or OverflowException)
            { results.Add(item with { Error = exception.Message }); }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger?.LogError(exception, "Dashboard widget {WidgetId} failed for dashboard {DashboardId}", widget.Id, dashboard.Id);
                results.Add(item with { Error = "Widget gagal dijalankan. Coba ulang; administrator dapat memeriksa log bila masalah berlanjut." });
            }
        }
        return new(results.Any(x => x.Succeeded), results);
    }

    private static DashboardWidgetRunResult Present(DashboardWidgetRunResult item, JsonObject configuration)
    {
        var configuredValue = configuration["valueField"]?.GetValue<string>();
        var valueField = configuredValue is null ? item.Columns.FirstOrDefault(column => item.Rows.Count > 0 && item.Rows.All(row => Number(row.GetValueOrDefault(column)).HasValue))
            : item.Columns.SingleOrDefault(x => x.Equals(configuredValue, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException("Value field widget tidak ada dalam hasil report.");
        var metric = configuration["metric"]?.GetValue<string>()?.ToLowerInvariant();
        if (item.WidgetType == DashboardWidgetTypes.Kpi)
        {
            if (metric is null && item.Rows.Count == 1 && valueField is not null)
                return item with { KpiValue = Number(item.Rows[0].GetValueOrDefault(valueField)), KpiLabel = valueField };
            if (metric is null or "count") return item with { KpiValue = item.Rows.Count, KpiLabel = "Baris pada snapshot" };
            if (valueField is null) throw new InvalidOperationException("Pilih value field numerik untuk KPI.");
            var values = item.Rows.Select(x => Number(x.GetValueOrDefault(valueField)) ?? throw new InvalidOperationException("Value field harus numerik dan tidak dimasking.")).ToArray();
            return item with { KpiValue = metric switch { "sum" => values.Sum(), "average" => values.Length == 0 ? 0 : values.Average(), _ => throw new InvalidOperationException("Metric KPI yang didukung: count, sum, average.") }, KpiLabel = metric + " · " + valueField };
        }
        if (item.WidgetType != DashboardWidgetTypes.Chart) return item;
        if (metric is not null and not "count" and not "sum" and not "average") throw new InvalidOperationException("Metric chart yang didukung: count, sum, average.");
        var configuredCategory = configuration["categoryField"]?.GetValue<string>();
        var categoryField = configuredCategory is null ? item.Columns.FirstOrDefault(x => x != valueField) :
            item.Columns.SingleOrDefault(x => x.Equals(configuredCategory, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException("Category field widget tidak ada dalam hasil report.");
        if (categoryField is null && valueField is not null)
            return item with { Chart = [new(item.Title, item.Rows.Sum(x => Number(x.GetValueOrDefault(valueField)) ?? throw new InvalidOperationException("Value chart harus numerik.")))] };
        if (categoryField is null) return item with { Chart = [] };
        var points = item.Rows.GroupBy(row => ReportFileWriter.Value(row.GetValueOrDefault(categoryField))).Take(20)
            .Select(group => new DashboardChartPoint(group.Key, valueField is null || metric == "count" ? group.Count() : metric == "average" ?
                group.Average(row => Number(row.GetValueOrDefault(valueField)) ?? throw new InvalidOperationException("Value chart harus numerik dan tidak dimasking.")) :
                group.Sum(row => Number(row.GetValueOrDefault(valueField)) ?? throw new InvalidOperationException("Value chart harus numerik dan tidak dimasking.")))).ToArray();
        return item with { Chart = points };
    }
    private static decimal? Number(object? value) => value switch
    {
        JsonElement element when element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var number) => number,
        byte or short or int or long or float or double or decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
        _ => null
    };
}
