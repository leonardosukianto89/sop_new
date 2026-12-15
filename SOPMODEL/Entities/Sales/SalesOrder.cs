using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public static class SalesOrderStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Confirmed = "Confirmed";
    public const string Processing = "Processing";
    public const string PartiallyFulfilled = "PartiallyFulfilled";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string Closed = "Closed";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Confirmed, Processing,
        PartiallyFulfilled, Completed, Cancelled, Closed
    ];
}

public sealed class SalesOrder : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? QuotationId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid? SalesPriceListId { get; set; }
    public Guid? PaymentTermId { get; set; }

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = SalesOrderStatuses.Draft;

    public DateTime OrderDate { get; set; }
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

    [MaxLength(100)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(64)]
    public string? CreateRequestHash { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public Guid? ConfirmedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
