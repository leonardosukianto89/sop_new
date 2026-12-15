using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public static class FiscalCalendarTypes
{
    public const string Monthly = "Monthly";
    public const string Period13 = "Period13";
    public const string FourFourFive = "445";
    public const string Custom = "Custom";
    public static readonly string[] All = [Monthly, Period13, FourFourFive, Custom];
}

public static class FiscalYearStatuses
{
    public const string Draft = "Draft";
    public const string Open = "Open";
    public const string Closed = "Closed";
}

public static class FiscalPeriodStatuses
{
    public const string Open = "Open";
    public const string SoftClosed = "SoftClosed";
    public const string HardClosed = "HardClosed";
    public static readonly string[] All = [Open, SoftClosed, HardClosed];
    public static int Rank(string status)
    {
        var rank = Array.IndexOf(All, status);
        if (rank < 0)
        {
            throw new InvalidOperationException("Fiscal Period status tidak valid.");
        }
        return rank;
    }
}

public static class FiscalModules
{
    public const string Sales = "Sales";
    public const string Purchase = "Purchase";
    public const string Inventory = "Inventory";
    public const string Finance = "Finance";
    public static readonly string[] All = [Sales, Purchase, Inventory, Finance];
}

public static class FiscalReopenStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public static readonly string[] All = [PendingApproval, Approved, Rejected];
}

public static class FiscalClosingChecklistStatuses
{
    public const string Open = "Open";
    public const string Cleared = "Cleared";
    public const string Waived = "Waived";
    public static readonly string[] All = [Open, Cleared, Waived];
}

public static class FiscalClosingChecklistKeys
{
    public const string Subledger = "SUBLEDGER";
    public const string Journal = "JOURNAL";
    public const string Reconciliation = "RECONCILIATION";
    public const string Inventory = "INVENTORY";
    public const string Depreciation = "DEPRECIATION";
    public const string Tax = "TAX";
    public const string UnresolvedTask = "UNRESOLVED_TASK";
    public static readonly string[] All =
    [
        Subledger, Journal, Reconciliation, Inventory, Depreciation, Tax,
        UnresolvedTask
    ];
}

public sealed class FiscalYear
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(50)] public string Code { get; set; } = string.Empty;
    [MaxLength(100)] public string? ReferenceCode { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    [MaxLength(20)] public string CalendarType { get; set; } =
        FiscalCalendarTypes.Monthly;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    [MaxLength(20)] public string Status { get; set; } = FiscalYearStatuses.Draft;
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FiscalPeriod
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public Guid ArchiveKey { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FiscalYearId { get; set; }
    public int PeriodNo { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    [MaxLength(20)] public string Status { get; set; } = FiscalPeriodStatuses.Open;
    public DateTime? SoftClosedAt { get; set; }
    public Guid? SoftClosedBy { get; set; }
    public DateTime? HardClosedAt { get; set; }
    public Guid? HardClosedBy { get; set; }
    [MaxLength(2000)] public string? CloseNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FiscalPeriodModuleLock
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FiscalPeriodId { get; set; }
    [MaxLength(20)] public string Module { get; set; } = string.Empty;
    [MaxLength(20)] public string Status { get; set; } = FiscalPeriodStatuses.Open;
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    [MaxLength(2000)] public string? Reason { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FiscalPeriodReopenRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FiscalPeriodModuleLockId { get; set; }
    [MaxLength(20)] public string FromStatus { get; set; } = string.Empty;
    [MaxLength(20)] public string TargetStatus { get; set; } = FiscalPeriodStatuses.Open;
    [MaxLength(2000)] public string Reason { get; set; } = string.Empty;
    [MaxLength(20)] public string Status { get; set; } =
        FiscalReopenStatuses.PendingApproval;
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public Guid RequestedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public Guid? DecidedBy { get; set; }
    [MaxLength(2000)] public string? DecisionNote { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FiscalClosingChecklistItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FiscalPeriodId { get; set; }

    [MaxLength(20)]
    public string Module { get; set; } = string.Empty;

    [MaxLength(50)]
    public string ChecklistKey { get; set; } = string.Empty;

    [MaxLength(250)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = FiscalClosingChecklistStatuses.Open;

    public int IssueCount { get; set; }

    [MaxLength(2000)]
    public string? Details { get; set; }

    public Guid? TaskId { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public Guid? ResolvedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FiscalPostingException
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FiscalPeriodId { get; set; }

    [MaxLength(20)]
    public string Module { get; set; } = string.Empty;

    public DateOnly PostingDate { get; set; }

    [MaxLength(2000)]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Resource { get; set; }

    public Guid? EntityId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}
