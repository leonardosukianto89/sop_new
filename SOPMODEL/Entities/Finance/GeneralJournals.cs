using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public static class JournalEntryStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";
    public const string Reversed = "Reversed";

    public static readonly string[] All =
    [
        Draft,
        PendingApproval,
        Approved,
        Posted,
        Cancelled,
        Reversed
    ];
}

public static class JournalEntrySources
{
    public const string Manual = "Manual";
    public const string Operational = "Operational";
    public const string Reversal = "Reversal";
    public const string Opening = "Opening";

    public static readonly string[] All =
    [
        Manual,
        Operational,
        Reversal,
        Opening
    ];
}

public sealed class JournalEntry : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    public Guid BranchId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public Guid? CurrencyId { get; set; }

    public DateOnly DocumentDate { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);

    public DateOnly PostingDate { get; set; } =
        DateOnly.FromDateTime(DateTime.UtcNow);

    [MaxLength(30)]
    public string SourceType { get; set; } = JournalEntrySources.Manual;

    public Guid? SourceId { get; set; }

    [MaxLength(70)]
    public string? SourceNumber { get; set; }

    [MaxLength(70)]
    public string? ReferenceNumber { get; set; }

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Status { get; set; } = JournalEntryStatuses.Draft;

    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    public Guid? ReversalOfJournalEntryId { get; set; }
    public Guid? ReversalJournalEntryId { get; set; }

    public string CustomData { get; set; } = "{}";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTime? ReversedAt { get; set; }
    public Guid? ReversedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class JournalEntryLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JournalEntryId { get; set; }
    public int LineNumber { get; set; }
    public Guid FinanceAccountId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? BusinessPartnerId { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? CurrencyId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public decimal ExchangeRateSnapshot { get; set; } = 1m;
    public decimal BaseDebitAmount { get; set; }
    public decimal BaseCreditAmount { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public Guid? SourceLineId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}
