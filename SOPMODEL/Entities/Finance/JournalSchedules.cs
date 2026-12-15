using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public static class JournalScheduleStatuses
{
    public const string Draft = "Draft", Published = "Published", Retired = "Retired";
    public static readonly string[] All = [Draft, Published, Retired];
}

public static class JournalScheduleKinds
{
    public const string Recurring = "Recurring", Accrual = "Accrual";
    public static readonly string[] All = [Recurring, Accrual];
}

public static class JournalScheduleFrequencies
{
    public const string Daily = "Daily", Weekly = "Weekly", Monthly = "Monthly", Quarterly = "Quarterly", Annual = "Annual";
    public static readonly string[] All = [Daily, Weekly, Monthly, Quarterly, Annual];
}

/// <summary>A versioned administrator-owned journal definition. Publishing never posts a journal.</summary>
public sealed class JournalSchedule : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FamilyId { get; set; }
    public Guid PublishedKey { get; set; }
    [MaxLength(40)] public string Code { get; set; } = "";
    [MaxLength(150)] public string Name { get; set; } = "";
    public int RevisionNo { get; set; } = 1;
    public Guid BranchId { get; set; }
    public Guid CurrencyId { get; set; }
    [MaxLength(20)] public string Kind { get; set; } = JournalScheduleKinds.Recurring;
    [MaxLength(20)] public string Frequency { get; set; } = JournalScheduleFrequencies.Monthly;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int ReversalOffsetDays { get; set; } = 1;
    [MaxLength(500)] public string Description { get; set; } = "";
    [MaxLength(20)] public string Status { get; set; } = JournalScheduleStatuses.Draft;
    [MaxLength(64)] public string? PublishedSnapshotHash { get; set; }
    public Guid CreateRequestId { get; set; }
    [MaxLength(64)] public string CreateRequestHash { get; set; } = "";
    public Guid? PublishRequestId { get; set; }
    [MaxLength(64)] public string? PublishRequestHash { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class JournalScheduleLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JournalScheduleId { get; set; }
    public int LineNumber { get; set; }
    public Guid FinanceAccountId { get; set; }
    public Guid? DepartmentId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public decimal ExchangeRateSnapshot { get; set; } = 1m;
    [MaxLength(500)] public string? Description { get; set; }
    public bool IsDeleted { get; set; }
    public Guid ArchiveKey { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
}

/// <summary>The generated draft and its original definition remain traceable across template revisions.</summary>
public sealed class JournalScheduleOccurrence : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JournalScheduleId { get; set; }
    public Guid FamilyId { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly? ReversalDueDate { get; set; }
    public Guid JournalEntryId { get; set; }
    public string DefinitionSnapshotJson { get; set; } = "{}";
    public Guid GenerateRequestId { get; set; }
    [MaxLength(64)] public string GenerateRequestHash { get; set; } = "";
    public Guid? ReversalRequestId { get; set; }
    [MaxLength(64)] public string? ReversalRequestHash { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}
