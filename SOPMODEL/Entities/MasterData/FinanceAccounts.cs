using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public static class FinanceAccountSystemTypes
{
    public const string Asset = "Asset";
    public const string Liability = "Liability";
    public const string Equity = "Equity";
    public const string Revenue = "Revenue";
    public const string Expense = "Expense";

    public static readonly string[] All =
    [
        Asset,
        Liability,
        Equity,
        Revenue,
        Expense
    ];

    public static string NormalBalance(string systemType) =>
        systemType is Asset or Expense
            ? FinanceAccountNormalBalances.Debit
            : FinanceAccountNormalBalances.Credit;
}

public static class FinanceAccountNormalBalances
{
    public const string Debit = "Debit";
    public const string Credit = "Credit";
    public static readonly string[] All = [Debit, Credit];
}

public static class FinanceAccountStatuses
{
    public const string Draft = "Draft";
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public static readonly string[] All = [Draft, Active, Inactive];
}

public static class FinanceAccountChangeTypes
{
    public const string Create = "Create";
    public const string Update = "Update";
    public const string Delete = "Delete";
    public static readonly string[] All = [Create, Update, Delete];
}

public static class FinanceAccountApprovalStatuses
{
    public const string Draft = "Draft";
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public static readonly string[] All = [Draft, Pending, Approved, Rejected];
}

public sealed class FinanceAccountType
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string SystemType { get; set; } = FinanceAccountSystemTypes.Asset;

    [MaxLength(10)]
    public string NormalBalance { get; set; } = FinanceAccountNormalBalances.Debit;

    public bool IsSystem { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FinanceAccountSubtype
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public Guid AccountTypeId { get; set; }

    [MaxLength(50)]
    public string SystemBehaviorKey { get; set; } = string.Empty;

    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FinanceAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(50)]
    public string AccountNumber { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public Guid? ParentAccountId { get; set; }
    public Guid AccountTypeId { get; set; }
    public Guid AccountSubtypeId { get; set; }

    [MaxLength(10)]
    public string NormalBalance { get; set; } = FinanceAccountNormalBalances.Debit;

    public bool IsPostable { get; set; }
    public bool IsControlAccount { get; set; }
    public bool AllowManualJournal { get; set; } = true;
    public bool RequiresReconciliation { get; set; }
    public Guid? CurrencyId { get; set; }

    [MaxLength(50)]
    public string? SystemAccountKey { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = FinanceAccountStatuses.Draft;

    [MaxLength(2000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";

    // Set by the posting engine when the first posted journal line uses this account.
    // It makes structural immutability enforceable before the journal slice is added.
    public bool HasPostedActivity { get; set; }
    public DateTime? FirstPostedAt { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class FinanceAccountChangeRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FinanceAccountId { get; set; }
    public int RevisionNo { get; set; } = 1;

    [MaxLength(20)]
    public string ChangeType { get; set; } = FinanceAccountChangeTypes.Update;

    [MaxLength(20)]
    public string Status { get; set; } = FinanceAccountApprovalStatuses.Draft;

    public string ProposedDataJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public Guid? DecidedBy { get; set; }

    [MaxLength(1000)]
    public string? DecisionNote { get; set; }

    public long Version { get; set; } = 1;
}
