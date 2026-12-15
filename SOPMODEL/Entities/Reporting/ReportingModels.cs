using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Reporting;

public static class ReportDefinitionStatuses
{
    public const string Draft = "Draft";
    public const string Tested = "Tested";
    public const string Published = "Published";
    public const string Retired = "Retired";

    public static readonly string[] All =
    [
        Draft, Tested, Published, Retired
    ];
}

public static class ReportDefinitionTypes
{
    public const string System = "System";
    public const string Custom = "Custom";
    public const string Clone = "Clone";

    public static readonly string[] All =
    [
        System, Custom, Clone
    ];
}

public static class ReportDatasetCodes
{
    public const string Company = "Company";
    public const string BusinessPartner = "BusinessPartner";
    public const string Product = "Product";
    public const string InventoryStock = "InventoryStock";
    public const string OpportunityPipeline = "OpportunityPipeline";
    public const string Quotation = "Quotation";
    public const string SalesOrder = "SalesOrder";
    public const string Purchasing = "Purchasing";
    public const string Payment = "Payment";
    public const string FinanceReference = "FinanceReference";
    public const string FinancialLedger = "FinancialLedger";
    public const string FinancialTrialBalance = "FinancialTrialBalance";
    public const string FinancialBalanceSheet = "FinancialBalanceSheet";
    public const string FinancialProfitLoss = "FinancialProfitLoss";
    public const string FinancialCashFlow = "FinancialCashFlow";
    public const string FinancialControlReconciliation = "FinancialControlReconciliation";
    public const string FinancialControlSources = "FinancialControlSources";
    public const string FinancialWithholding = "FinancialWithholding";
    public const string FinancialBudgetActual = "FinancialBudgetActual";
    public const string FinancialFxValuations = "FinancialFxValuations";

    public static readonly string[] All =
    [
        Company, BusinessPartner, Product, InventoryStock,
        OpportunityPipeline, Quotation, SalesOrder, Purchasing,
        Payment, FinanceReference, FinancialLedger, FinancialTrialBalance,
        FinancialBalanceSheet, FinancialProfitLoss, FinancialCashFlow, FinancialControlReconciliation, FinancialControlSources, FinancialWithholding, FinancialBudgetActual, FinancialFxValuations
    ];
}

public static class ReportOutputFormats
{
    public const string Screen = "Screen";
    public const string Csv = "CSV";
    public const string Xlsx = "XLSX";
    public const string Pdf = "PDF";

    public static readonly string[] All =
    [
        Screen, Csv, Xlsx, Pdf
    ];
}

public static class SavedViewScopes
{
    public const string Private = "Private";
    public const string Role = "Role";
    public const string AssignmentGroup = "AssignmentGroup";

    public static readonly string[] All =
    [
        Private, Role, AssignmentGroup
    ];
}

public static class DashboardOwnerTypes
{
    public const string User = "User";
    public const string Role = "Role";

    public static readonly string[] All =
    [
        User, Role
    ];
}

public static class DashboardWidgetTypes
{
    public const string Kpi = "KPI";
    public const string Table = "Table";
    public const string Chart = "Chart";
    public const string Task = "Task";
    public const string Notification = "Notification";
    public const string Shortcut = "Shortcut";

    public static readonly string[] All =
    [
        Kpi, Table, Chart, Task, Notification, Shortcut
    ];
}

public static class ReportScheduleFrequencies
{
    public const string Daily = "Daily";
    public const string Weekly = "Weekly";
    public const string Monthly = "Monthly";
    public const string Custom = "Custom";

    public static readonly string[] All =
    [
        Daily, Weekly, Monthly, Custom
    ];
}

public static class ReportScheduleStatuses
{
    public const string Active = "Active";
    public const string Paused = "Paused";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Active, Paused, Expired, Cancelled
    ];
}

public static class ReportExecutionStatuses
{
    public const string Requested = "Requested";
    public const string Completed = "Completed";
    public const string Failed = "Failed";

    public static readonly string[] All =
    [
        Requested, Completed, Failed
    ];
}

public sealed class ReportDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [MaxLength(50)]
    public string DatasetCode { get; set; } = ReportDatasetCodes.Company;

    [MaxLength(30)]
    public string ReportType { get; set; } = ReportDefinitionTypes.Custom;

    [MaxLength(30)]
    public string Status { get; set; } = ReportDefinitionStatuses.Draft;

    [MaxLength(50)]
    public string RequiredResource { get; set; } = string.Empty;

    public string ColumnJson { get; set; } = "[]";
    public string FilterJson { get; set; } = "{}";
    public string SortJson { get; set; } = "[]";
    public string GroupJson { get; set; } = "[]";
    public string AggregateJson { get; set; } = "[]";
    public string CalculatedFieldJson { get; set; } = "[]";
    public string VisualizationJson { get; set; } = "{}";
    public int PreviewRowLimit { get; set; } = 100;
    public bool IsSystem { get; set; }
    public Guid? SourceReportDefinitionId { get; set; }
    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public DateTime? TestedAt { get; set; }
    public Guid? TestedBy { get; set; }
    public string? TestResultJson { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime? RetiredAt { get; set; }
    public Guid? RetiredBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ReportSavedView
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    public Guid ReportDefinitionId { get; set; }
    public Guid OwnerUserId { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Scope { get; set; } = SavedViewScopes.Private;

    public Guid? RoleId { get; set; }
    public Guid? AssignmentGroupId { get; set; }
    public string FilterJson { get; set; } = "{}";
    public string SortJson { get; set; } = "[]";
    public string ColumnJson { get; set; } = "[]";
    public bool IsDefault { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class Dashboard
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string OwnerType { get; set; } = DashboardOwnerTypes.Role;

    public Guid? OwnerUserId { get; set; }
    public Guid? RoleId { get; set; }
    public string LayoutJson { get; set; } = "{}";
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class DashboardWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DashboardId { get; set; }

    [MaxLength(50)]
    public string WidgetKey { get; set; } = string.Empty;

    [MaxLength(30)]
    public string WidgetType { get; set; } = DashboardWidgetTypes.Table;

    public Guid? ReportDefinitionId { get; set; }
    public Guid? SavedViewId { get; set; }

    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public string PositionJson { get; set; } = "{}";
    public string ConfigurationJson { get; set; } = "{}";

    [MaxLength(500)]
    public string? DrilldownRoute { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ReportSchedule
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    public Guid ReportDefinitionId { get; set; }
    public Guid? SavedViewId { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Frequency { get; set; } = ReportScheduleFrequencies.Daily;

    [MaxLength(80)]
    public string Timezone { get; set; } = "Asia/Jakarta";

    [MaxLength(120)]
    public string? CronExpression { get; set; }

    public TimeOnly? DeliveryTime { get; set; }
    public DateOnly ValidFrom { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly? ValidTo { get; set; }
    public string OutputFormatsJson { get; set; } = "[\"CSV\"]";
    public string RecipientUserIdsJson { get; set; } = "[]";
    public bool EmailAttachmentEnabled { get; set; }
    public int SecureLinkExpiresInHours { get; set; } = 72;
    public int RetryLimit { get; set; } = 3;

    [MaxLength(30)]
    public string Status { get; set; } = ReportScheduleStatuses.Active;

    public DateTime? LastRunAt { get; set; }
    public DateTime? NextRunAt { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ReportExecution
{
    public string ResultJson { get; set; } = "{}";
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    public Guid ReportDefinitionId { get; set; }
    public Guid? SavedViewId { get; set; }
    public Guid? ScheduleId { get; set; }
    public Guid RequestedBy { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateOnly? AsOfDate { get; set; }

    [MaxLength(120)]
    public string SnapshotKey { get; set; } = string.Empty;

    public string ParameterJson { get; set; } = "{}";
    public string EffectiveFilterJson { get; set; } = "{}";

    [MaxLength(30)]
    public string OutputFormat { get; set; } = ReportOutputFormats.Screen;

    [MaxLength(30)]
    public string Status { get; set; } = ReportExecutionStatuses.Requested;

    public int RowCount { get; set; }
    public DateTime? CompletedAt { get; set; }

    [MaxLength(2000)]
    public string? ErrorMessage { get; set; }

    [MaxLength(128)]
    public string PermissionScopeHash { get; set; } = string.Empty;

    public long Version { get; set; } = 1;
}

public sealed class ReportExport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReportExecutionId { get; set; }

    [MaxLength(30)]
    public string ExportFormat { get; set; } = ReportOutputFormats.Csv;

    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? StorageKey { get; set; }

    public int RowCount { get; set; }
    public bool MaskingApplied { get; set; } = true;
    public bool SensitiveFieldsSuppressed { get; set; } = true;

    [MaxLength(128)]
    public string? DownloadTokenHash { get; set; }

    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(72);
    public Guid RequestedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int DownloadCount { get; set; }
    public DateTime? LastDownloadedAt { get; set; }
    public long Version { get; set; } = 1;
}
