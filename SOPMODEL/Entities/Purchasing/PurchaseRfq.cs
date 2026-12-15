using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Purchasing;

public sealed class PurchaseRfq : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    public Guid BranchId { get; set; }
    public Guid DepartmentId { get; set; }
    public Guid? WarehouseId { get; set; }
    public Guid BaseCurrencyId { get; set; }
    public DateOnly RequestDate { get; set; }
    public DateOnly ResponseDeadline { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Draft";
    public Guid? SelectedBidId { get; set; }
    [MaxLength(2000)] public string? SelectionReason { get; set; }
    public string ComparisonSnapshotJson { get; set; } = "{}";
    [MaxLength(1000)] public string? Note { get; set; }
    [MaxLength(120)] public string IdempotencyKey { get; set; } = "";
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchaseRfqLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRfqId { get; set; }
    public int LineNumber { get; set; }
    public Guid PurchaseRequestLineId { get; set; }
    public Guid ProductId { get; set; }
    [MaxLength(30)] public string NeedType { get; set; } = "Stock";
    [MaxLength(30)] public string Uom { get; set; } = "PCS";
    public decimal ConversionFactorToBase { get; set; } = 1;
    public decimal RequestedQuantity { get; set; }
    public decimal OrderedQuantity { get; set; }
    public DateOnly RequiredDate { get; set; }
    public long SourceLineVersion { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class RfqSupplierInvitation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRfqId { get; set; }
    public Guid SupplierId { get; set; }
    public DateTime InvitedAt { get; set; } = DateTime.UtcNow;
    public Guid InvitedBy { get; set; }
}

public sealed class SupplierBid : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRfqId { get; set; }
    public Guid SupplierId { get; set; }
    [MaxLength(40)] public string Number { get; set; } = "";
    [MaxLength(80)] public string SupplierReference { get; set; } = "";
    public int RevisionNumber { get; set; }
    public Guid? PreviousBidId { get; set; }
    public Guid CurrencyId { get; set; }
    [MaxLength(12)] public string CurrencyCodeSnapshot { get; set; } = "";
    public int CurrencyDigitsSnapshot { get; set; }
    public decimal ExchangeRateToBase { get; set; } = 1;
    public Guid? ExchangeRateSourceId { get; set; }
    public DateOnly RateDate { get; set; }
    public Guid? PaymentTermId { get; set; }
    [MaxLength(500)] public string PaymentTermSnapshot { get; set; } = "";
    public DateOnly QuotationDate { get; set; }
    public DateOnly ValidUntil { get; set; }
    public int LeadTimeDays { get; set; }
    public decimal FreightAmount { get; set; }
    public decimal NetAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
    [MaxLength(30)] public string Status { get; set; } = "Draft";
    [MaxLength(2000)] public string? Note { get; set; }
    [MaxLength(120)] public string IdempotencyKey { get; set; } = "";
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SupplierBidLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SupplierBidId { get; set; }
    public Guid PurchaseRfqLineId { get; set; }
    public Guid UnitOfMeasureId { get; set; }
    [MaxLength(30)] public string Uom { get; set; } = "PCS";
    public decimal ConversionFactorToBase { get; set; } = 1;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int LeadTimeDays { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
}

public sealed class PurchaseRfqDecision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRfqId { get; set; }
    public Guid? SupplierBidId { get; set; }
    public Guid? WorkflowInstanceId { get; set; }
    public Guid ActorId { get; set; }
    [MaxLength(30)] public string Action { get; set; } = "";
    [MaxLength(2000)] public string? Reason { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    [MaxLength(120)] public string IdempotencyKey { get; set; } = "";
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public long DocumentVersion { get; set; }
}

public sealed class RfqPurchaseOrderLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRfqId { get; set; }
    public Guid SupplierBidId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid LinkedBy { get; set; }
    [MaxLength(120)] public string IdempotencyKey { get; set; } = "";
    [MaxLength(64)] public string RequestHash { get; set; } = "";
}
