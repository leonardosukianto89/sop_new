using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public static class SalesInvoiceStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";
    public const string Reversed = "Reversed";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Approved, Posted, Cancelled, Reversed
    ];
}

public sealed class SalesInvoice : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    public Guid BranchId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid? PaymentTermId { get; set; }
    public bool IsDirectSale { get; set; }
    public Guid? SalesPriceListId { get; set; }
    [MaxLength(64)] public string? CreateRequestHash { get; set; }
    public DateOnly InvoiceDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal ExchangeRateSnapshot { get; set; } = 1m;
    public decimal SubtotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public string? TaxCalculationSnapshotJson { get; set; }
    public decimal FreightAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid? SalespersonId { get; set; }
    [MaxLength(100)] public string? ReferenceNumber { get; set; }
    public DateOnly? ReferenceDate { get; set; }
    [MaxLength(100)] public string? DeliveryNoteNumber { get; set; }
    [MaxLength(100)] public string? TaxInvoiceNumber { get; set; }
    public decimal CreditLimitSnapshot { get; set; }
    public decimal CreditExposureBeforeSnapshot { get; set; }
    public decimal CreditExposureAfterSnapshot { get; set; }
    public Guid? OpenItemId { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = SalesInvoiceStatuses.Draft;

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    [MaxLength(500)]
    public string? CancellationReason { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public long Version { get; set; } = 1;
}
