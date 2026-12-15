using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public static class TaxTypes
{
    public const string Ppn = "PPN";
    public const string PpnBm = "PPnBM";
    public const string Pph = "PPh";
    public const string Other = "Other";
    public static readonly string[] All = [Ppn, PpnBm, Pph, Other];
}

public static class TaxAppliesTo
{
    public const string Sales = "Sales";
    public const string Purchase = "Purchase";
    public const string Both = "Both";
    public static readonly string[] All = [Sales, Purchase, Both];
}

public static class TaxCalculationMethods
{
    public const string Percentage = "Percentage";
    public const string FixedAmount = "FixedAmount";
    public static readonly string[] All = [Percentage, FixedAmount];
}

public static class TaxRoundingLevels
{
    public const string Line = "Line";
    public const string Document = "Document";
    public static readonly string[] All = [Line, Document];
}

public static class TaxRateStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Published = "Published";
    public const string Rejected = "Rejected";
    public const string Superseded = "Superseded";
}

public sealed class TaxCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(50)] public string Code { get; set; } = string.Empty;
    [MaxLength(100)] public string? ReferenceCode { get; set; }
    [MaxLength(50)] public string? GovernmentCode { get; set; }
    [MaxLength(150)] public string Name { get; set; } = string.Empty;
    [MaxLength(20)] public string TaxType { get; set; } = TaxTypes.Ppn;
    [MaxLength(20)] public string AppliesTo { get; set; } = TaxAppliesTo.Both;
    [MaxLength(20)] public string CalculationMethod { get; set; } =
        TaxCalculationMethods.Percentage;
    [MaxLength(20)] public string RoundingLevel { get; set; } = TaxRoundingLevels.Line;
    public int CalculationSequence { get; set; } = 1;
    public bool IsWithholding { get; set; }
    public bool IsRecoverable { get; set; }
    public Guid? InputTaxAccountId { get; set; }
    public Guid? OutputTaxAccountId { get; set; }
    public Guid? PayableAccountId { get; set; }
    public Guid? ReceivableAccountId { get; set; }
    public bool IsActive { get; set; } = true;
    [MaxLength(2000)] public string? InternalNote { get; set; }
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

public sealed class TaxRateVersion
{
    public decimal TaxableBaseNumerator { get; set; } = 1m;
    public decimal TaxableBaseDenominator { get; set; } = 1m;
    public bool CompoundOnPrevious { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TaxCodeId { get; set; }
    public int VersionNo { get; set; }
    public decimal? RatePercentage { get; set; }
    public decimal? FixedAmount { get; set; }
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; } = new(9999, 12, 31);
    [MaxLength(20)] public string Status { get; set; } = TaxRateStatuses.Draft;
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime? RejectedAt { get; set; }
    public Guid? RejectedBy { get; set; }
    [MaxLength(1000)] public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
