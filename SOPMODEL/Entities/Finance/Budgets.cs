using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public static class BudgetStatuses
{
    public const string Draft = "Draft", Published = "Published", Retired = "Retired";
}
public static class BudgetControlModes
{
    public const string Hard = "Hard", Warn = "Warn";
}
public static class BudgetEventKinds
{
    public const string Reserved = "Reserved", Consumed = "Consumed", Released = "Released", Restored = "Restored";
}

/// <summary>A branch/fiscal-year budget revision. Publication does not create financial movements.</summary>
public sealed class BudgetVersion : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FamilyId { get; set; }
    public Guid PublishedKey { get; set; }
    [MaxLength(40)] public string Code { get; set; } = "";
    [MaxLength(150)] public string Name { get; set; } = "";
    public int RevisionNo { get; set; } = 1;
    public Guid BranchId { get; set; }
    public Guid FiscalYearId { get; set; }
    public Guid CurrencyId { get; set; }
    [MaxLength(20)] public string Status { get; set; } = BudgetStatuses.Draft;
    [MaxLength(10)] public string ControlMode { get; set; } = BudgetControlModes.Hard;
    [MaxLength(64)] public string? PublishedSnapshotHash { get; set; }
    public Guid CreateRequestId { get; set; }
    [MaxLength(64)] public string CreateRequestHash { get; set; } = "";
    public Guid? PublishRequestId { get; set; }
    [MaxLength(64)] public string? PublishRequestHash { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? PublishedBy { get; set; }
    public DateTime? PublishedAt { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class BudgetLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetVersionId { get; set; }
    public int LineNumber { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public Guid FinanceAccountId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid DepartmentKey { get; set; }
    public decimal PlannedAmount { get; set; }
}

/// <summary>Spending intent; its dated balance is the sum of append-only reservation events.</summary>
public sealed class BudgetCommitment : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetLineId { get; set; }
    [MaxLength(40)] public string Number { get; set; } = "";
    [MaxLength(500)] public string Purpose { get; set; } = "";
    public DateOnly ReservationDate { get; set; }
    public decimal Amount { get; set; }
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class BudgetCommitmentEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetCommitmentId { get; set; }
    [MaxLength(15)] public string Kind { get; set; } = "";
    public DateOnly EffectiveDate { get; set; }
    public decimal ReservedDelta { get; set; }
    public Guid? BudgetApplicationId { get; set; }
    public Guid? JournalEntryId { get; set; }
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    [MaxLength(500)] public string Reason { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A Draft claim against a commitment; posting consumes the hold atomically.</summary>
public sealed class BudgetJournalApplication : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetCommitmentId { get; set; }
    public Guid JournalEntryId { get; set; }
    public decimal Amount { get; set; }
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Immutable budget check recorded alongside the posted journal, including soft-limit exceptions.</summary>
public sealed class BudgetPostingCheck
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BudgetLineId { get; set; }
    public Guid JournalEntryId { get; set; }
    public DateOnly PostingDate { get; set; }
    public decimal Planned { get; set; }
    public decimal ActualAfter { get; set; }
    public decimal ReservedAfter { get; set; }
    public decimal AvailableAfter { get; set; }
    [MaxLength(10)] public string ControlMode { get; set; } = BudgetControlModes.Hard;
    public bool Exceeded { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
