using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public static class PaymentWithholdingStatuses
{
    public const string Draft = "Draft";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";
    public const string Reversed = "Reversed";
    public static readonly string[] All = [Draft, Posted, Cancelled, Reversed];
}

public static class WithholdingCertificateActions
{
    public const string Recorded = "Recorded";
    public const string CorrectionRequired = "CorrectionRequired";
    public const string CancellationConfirmed = "CancellationConfirmed";
    public static readonly string[] All = [Recorded, CorrectionRequired, CancellationConfirmed];
}

/// <summary>One versioned tax assessment against a gross payment allocation. Posted amounts and party snapshots are immutable.</summary>
public sealed class PaymentWithholding : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = string.Empty;
    public Guid PaymentId { get; set; }
    public Guid PaymentAllocationId { get; set; }
    public Guid OpenItemId { get; set; }
    public Guid TaxCodeId { get; set; }
    public Guid TaxRateVersionId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid FinanceAccountId { get; set; }
    public DateOnly TaxDate { get; set; }
    public decimal GrossAllocationAmount { get; set; }
    public decimal ConsiderationAmount { get; set; }
    public decimal TaxableBase { get; set; }
    public decimal Amount { get; set; }
    public decimal ExchangeRateSnapshot { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
    [MaxLength(50)] public string TaxCode { get; set; } = string.Empty;
    [MaxLength(150)] public string TaxName { get; set; } = string.Empty;
    [MaxLength(50)] public string? GovernmentCode { get; set; }
    [MaxLength(70)] public string SourceNumber { get; set; } = string.Empty;
    [MaxLength(200)] public string IssuerName { get; set; } = string.Empty;
    [MaxLength(30)] public string IssuerTaxId { get; set; } = string.Empty;
    [MaxLength(200)] public string RecipientName { get; set; } = string.Empty;
    [MaxLength(30)] public string RecipientTaxId { get; set; } = string.Empty;
    [MaxLength(22)] public string? IssuerNitku { get; set; }
    [MaxLength(22)] public string? RecipientNitku { get; set; }
    [MaxLength(500)] public string? BasisReason { get; set; }
    public bool UseDemoCertificate { get; set; }
    [MaxLength(20)] public string Status { get; set; } = PaymentWithholdingStatuses.Draft;
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = string.Empty;
    public Guid ArchiveKey { get; set; }
    public Guid? PostingJournalEntryId { get; set; }
    public Guid? ReversalJournalEntryId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public DateOnly? ReversalDate { get; set; }
    [MaxLength(500)] public string? CorrectionReason { get; set; }
    public long Version { get; set; } = 1;
}

/// <summary>Append-only evidence. An accounting reversal requests a tax correction; it does not cancel an external certificate.</summary>
public sealed class WithholdingCertificateEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PaymentWithholdingId { get; set; }
    public int Sequence { get; set; }
    public Guid RequestId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = string.Empty;
    [MaxLength(30)] public string Action { get; set; } = WithholdingCertificateActions.Recorded;
    [MaxLength(100)] public string? Reference { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public bool IsDemo { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}
