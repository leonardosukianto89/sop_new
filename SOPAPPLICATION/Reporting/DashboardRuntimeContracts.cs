using System.Security.Claims;

namespace SOPAPPLICATION.Reporting;

public sealed record DashboardChartPoint(string Label, decimal Value);
public sealed record DashboardWidgetRunResult(Guid WidgetId, string Key, string Title, string WidgetType)
{
    public Guid? ReportDefinitionId { get; init; }
    public Guid? ExecutionId { get; init; }
    public string? ExecutionNumber { get; init; }
    public DateTime? SnapshotAtUtc { get; init; }
    public string? SavedViewName { get; init; }
    public string? EffectiveFilterJson { get; init; }
    public IReadOnlyList<string> Columns { get; init; } = [];
    public IReadOnlyList<Dictionary<string, object?>> Rows { get; init; } = [];
    public decimal? KpiValue { get; init; }
    public string? KpiLabel { get; init; }
    public IReadOnlyList<DashboardChartPoint> Chart { get; init; } = [];
    public string? Error { get; init; }
    public bool Succeeded => Error is null && ExecutionId.HasValue;
}
public sealed record DashboardRunResult(bool Succeeded, IReadOnlyList<DashboardWidgetRunResult> Widgets, string? Error = null);
public interface IReportDashboardService
{
    Task<DashboardRunResult> RunAsync(Guid dashboardId, DateOnly asOfDate, string parametersJson,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default);
}
