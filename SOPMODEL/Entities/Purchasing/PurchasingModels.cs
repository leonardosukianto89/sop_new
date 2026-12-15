using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Purchasing;

public static class PurchaseNeedTypes
{
    public const string Stock = "Stock";
    public const string NonStock = "NonStock";
    public const string Service = "Service";

    public static readonly string[] All =
    [
        Stock, NonStock, Service
    ];
}

public static class PurchaseRequestStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string PartiallySourced = "PartiallySourced";
    public const string FullySourced = "FullySourced";
    public const string Closed = "Closed";
    public const string Cancelled = "Cancelled";
    public const string Rejected = "Rejected";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Approved, PartiallySourced,
        FullySourced, Closed, Cancelled, Rejected
    ];
}

public static class PurchaseOrderStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string PartiallyReceived = "PartiallyReceived";
    public const string Received = "Received";
    public const string PartiallyInvoiced = "PartiallyInvoiced";
    public const string Invoiced = "Invoiced";
    public const string Closed = "Closed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, PendingApproval, Approved, PartiallyReceived,
        Received, PartiallyInvoiced, Invoiced, Closed, Cancelled
    ];
}

public static class PurchaseReceiptTypes
{
    public const string Goods = "Goods";
    public const string Service = "Service";
    public const string Administrative = "Administrative";

    public static readonly string[] All =
    [
        Goods, Service, Administrative
    ];
}

public static class PurchaseReceiptStatuses
{
    public const string Draft = "Draft";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, Posted, Cancelled
    ];
}

public static class SupplierInvoiceStatuses
{
    public const string Draft = "Draft";
    public const string Matched = "Matched";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Posted = "Posted";
    public const string Cancelled = "Cancelled";
    public const string Reversed = "Reversed";

    public static readonly string[] All =
    [
        Draft, Matched, PendingApproval, Approved,
        Posted, Cancelled, Reversed
    ];
}

public static class ThreeWayMatchStatuses
{
    public const string Matched = "Matched";
    public const string WithinTolerance = "WithinTolerance";
    public const string Variance = "Variance";
    public const string Blocked = "Blocked";

    public static readonly string[] All =
    [
        Matched, WithinTolerance, Variance, Blocked
    ];
}

public sealed class PurchaseRequest : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    public int RevisionNo { get; set; }
    public DateOnly RequestDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly RequiredDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public Guid RequesterUserId { get; set; }
    public Guid BranchId { get; set; }
    public Guid DepartmentId { get; set; }
    public Guid? WarehouseId { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal EstimatedTotal { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = PurchaseRequestStatuses.Draft;

    [MaxLength(30)]
    public string SourceType { get; set; } = "Manual";

    [MaxLength(100)]
    public string? SourceReference { get; set; }

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchaseRequestLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRequestId { get; set; }
    public int LineNumber { get; set; }
    public Guid ProductId { get; set; }

    [MaxLength(30)]
    public string NeedType { get; set; } = PurchaseNeedTypes.Stock;

    [MaxLength(30)]
    public string Uom { get; set; } = "PCS";

    public decimal RequestedQuantity { get; set; }
    public decimal SourcedQuantity { get; set; }
    public DateOnly RequiredDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public Guid? SuggestedSupplierId { get; set; }
    public decimal EstimatedUnitPrice { get; set; }
    public decimal EstimatedLineTotal => RequestedQuantity * EstimatedUnitPrice;

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchaseOrder : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    public int RevisionNo { get; set; }
    public DateOnly OrderDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly RequiredDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public Guid SupplierId { get; set; }
    public Guid BranchId { get; set; }
    public Guid DepartmentId { get; set; }
    public Guid? WarehouseId { get; set; }
    public Guid CurrencyId { get; set; }
    public Guid? PaymentTermId { get; set; }
    public decimal ExchangeRateSnapshot { get; set; } = 1m;
    public decimal SubtotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal FreightAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal InvoicedAmount { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = PurchaseOrderStatuses.Draft;

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchaseOrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseOrderId { get; set; }
    public int LineNumber { get; set; }
    public Guid? PurchaseRequestLineId { get; set; }
    public Guid ProductId { get; set; }

    [MaxLength(30)]
    public string NeedType { get; set; } = PurchaseNeedTypes.Stock;

    [MaxLength(30)]
    public string Uom { get; set; } = "PCS";

    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal InvoicedQuantity { get; set; }
    public decimal CancelledQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchaseReceipt : ICompanyTransaction
{
    [MaxLength(64)] public string? StandaloneHash { get; set; }

    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(30)]
    public string ReceiptType { get; set; } = PurchaseReceiptTypes.Goods;

    public Guid? PurchaseOrderId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? WarehouseId { get; set; }
    public Guid CurrencyId { get; set; }
    public DateOnly ReceiptDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal AcceptedAmount { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = PurchaseReceiptStatuses.Posted;

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchaseReceiptLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseReceiptId { get; set; }
    public int LineNumber { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    public Guid ProductId { get; set; }

    [MaxLength(100)]
    public string? Shelf { get; set; }

    [MaxLength(30)]
    public string Uom { get; set; } = "PCS";

    public decimal ReceivedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineAmount { get; set; }

    [MaxLength(1000)]
    public string? TrackingSnapshotJson { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SupplierInvoice : ICompanyTransaction
{
    [MaxLength(64)] public string? StandaloneHash { get; set; }

    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(40)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(80)]
    public string SupplierInvoiceNumber { get; set; } = string.Empty;

    public Guid SupplierId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public Guid CurrencyId { get; set; }
    public DateOnly InvoiceDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public decimal SubtotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public string? TaxCalculationSnapshotJson { get; set; }
    public decimal FreightAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid? OpenItemId { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = SupplierInvoiceStatuses.Matched;

    [MaxLength(120)]
    public string? IdempotencyKey { get; set; }

    [MaxLength(1000)]
    public string? Note { get; set; }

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

public sealed class SupplierInvoiceLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SupplierInvoiceId { get; set; }
    public int LineNumber { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    public Guid? PurchaseReceiptLineId { get; set; }
    public Guid ProductId { get; set; }

    [MaxLength(30)]
    public string Uom { get; set; } = "PCS";

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class ThreeWayMatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SupplierInvoiceId { get; set; }
    public Guid SupplierInvoiceLineId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public Guid? PurchaseReceiptId { get; set; }
    public Guid? PurchaseReceiptLineId { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal InvoicedQuantity { get; set; }
    public decimal QuantityVariance { get; set; }
    public decimal UnitPriceVariance { get; set; }
    public decimal AmountVariance { get; set; }
    public decimal ToleranceQuantity { get; set; }
    public decimal ToleranceAmount { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = ThreeWayMatchStatuses.Matched;

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}
