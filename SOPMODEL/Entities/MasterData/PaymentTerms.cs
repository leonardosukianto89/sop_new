using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public static class PaymentTermAppliesTo
{
    public const string Sales = "Sales";
    public const string Purchase = "Purchase";
    public const string Both = "Both";

    public static readonly string[] All = [Sales, Purchase, Both];

    public static bool Supports(string appliesTo, string documentKind) =>
        appliesTo == Both || appliesTo == documentKind;
}

public static class PaymentTermBusinessDayAdjustments
{
    public const string NextBusinessDay = "NextBusinessDay";

    public static readonly string[] All = [NextBusinessDay];
}

public static class PaymentTermDueBases
{
    public const string InvoiceDate = "InvoiceDate";
    public const string EndOfMonth = "EndOfMonth";
    public const string NextMonthDay = "NextMonthDay";

    public static readonly string[] All =
    [
        InvoiceDate,
        EndOfMonth,
        NextMonthDay
    ];
}

public sealed class PaymentTerm
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string AppliesTo { get; set; } = PaymentTermAppliesTo.Both;

    [MaxLength(30)]
    public string BusinessDayAdjustment { get; set; } =
        PaymentTermBusinessDayAdjustments.NextBusinessDay;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    [MaxLength(2000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PaymentTermLine
{
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PaymentTermId { get; set; }
    public int SequenceNo { get; set; }
    public decimal Percentage { get; set; }

    [MaxLength(30)]
    public string DueBasis { get; set; } = PaymentTermDueBases.InvoiceDate;

    public int DueDays { get; set; }
    public int? DayOfMonth { get; set; }

    [MaxLength(255)]
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
