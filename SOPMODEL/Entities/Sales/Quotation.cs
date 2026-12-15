using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public static class QuotationStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Sent = "Sent";
    public const string Accepted = "Accepted";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Submitted, Approved, Sent,
        Accepted, Rejected, Cancelled, Expired
    ];
}

public sealed class Quotation : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? OpportunityId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? SalesPriceListId { get; set; }
    public Guid? PaymentTermId { get; set; }

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = QuotationStatuses.Draft;

    public int RevisionNumber { get; set; } = 1;
    public DateTime QuotationDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    public decimal Subtotal { get; set; }
    public decimal HeaderDiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public bool RequiresApproval { get; set; }

    [MaxLength(500)]
    public string? ApprovalReason { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    [MaxLength(4000)]
    public string? TermsAndConditions { get; set; }

    [MaxLength(100)]
    public string? IdempotencyKey { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? RejectedAt { get; set; }
    public Guid? RejectedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public Guid? AcceptedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
