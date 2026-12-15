using System.Security.Claims;

namespace SOPAPPLICATION.Reporting;

public sealed record CreateReportDefinitionCommand(
    string Name,
    string DatasetCode,
    string ReportType,
    string ColumnJson,
    string FilterJson,
    string SortJson,
    string GroupJson,
    string AggregateJson,
    string CalculatedFieldJson,
    string VisualizationJson,
    int PreviewRowLimit,
    string? Description);

public sealed record SaveReportViewCommand(
    Guid ReportDefinitionId,
    string Name,
    string Scope,
    Guid? RoleId,
    Guid? AssignmentGroupId,
    string FilterJson,
    string SortJson,
    string ColumnJson,
    bool IsDefault);

public sealed record CreateReportScheduleCommand(
    Guid ReportDefinitionId,
    Guid? SavedViewId,
    string Name,
    string Frequency,
    string Timezone,
    string? CronExpression,
    TimeOnly? DeliveryTime,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    IReadOnlyList<string> OutputFormats,
    IReadOnlyList<Guid> RecipientUserIds,
    bool EmailAttachmentEnabled,
    int SecureLinkExpiresInHours,
    int RetryLimit);

public sealed record RunReportCommand(
    Guid ReportDefinitionId,
    Guid? SavedViewId,
    DateOnly? AsOfDate,
    string ParameterJson,
    string OutputFormat);

public sealed record ReportingResult(
    bool Succeeded,
    Guid? Id = null,
    string? Code = null,
    IReadOnlyList<string>? Errors = null)
{
    public static ReportingResult Success(Guid id, string code) =>
        new(true, id, code);

    public static ReportingResult Failure(params string[] errors) =>
        new(false, null, null, errors);
}

public sealed record ReportRunResult(
    bool Succeeded,
    Guid? ExecutionId = null,
    string? ExecutionNumber = null,
    int RowCount = 0,
    string? SnapshotKey = null,
    Guid? ExportId = null,
    IReadOnlyList<string>? Errors = null)
{
    public static ReportRunResult Success(
        Guid executionId,
        string executionNumber,
        int rowCount,
        string snapshotKey,
        Guid? exportId = null) =>
        new(true, executionId, executionNumber, rowCount, snapshotKey, exportId);

    public static ReportRunResult Failure(params string[] errors) =>
        new(false, null, null, 0, null, null, errors);
}

public interface IReportingService
{
    Task<ReportingResult> CreateDefinitionAsync(
        CreateReportDefinitionCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ReportingResult> TestDefinitionAsync(
        Guid reportDefinitionId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ReportingResult> PublishDefinitionAsync(
        Guid reportDefinitionId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ReportingResult> SaveViewAsync(
        SaveReportViewCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ReportingResult> CreateScheduleAsync(
        CreateReportScheduleCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ReportRunResult> RunAsync(
        RunReportCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<ReportRunResult> ExportAsync(
        RunReportCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
