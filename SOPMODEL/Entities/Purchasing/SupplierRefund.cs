using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Purchasing;

public sealed class SupplierRefund : ICompanyTransaction
{
    [MaxLength(64)] public string? StandaloneHash { get; set; }

    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; }
    [MaxLength(40)] public string Number { get; set; } = "";
    public Guid? PurchaseReceiptLineId { get; set; }
    public Guid? SupplierId { get; set; }
    public Guid? CurrencyId { get; set; }
    public DateOnly RefundDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal OriginalUnitPrice { get; set; }
    public decimal NewUnitPrice { get; set; }
    public decimal TotalAmount { get; set; }
    [MaxLength(100)] public string? ReferenceNumber { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}

public sealed class SupplierRefundOffset : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; }
    public Guid SupplierRefundId { get; set; }
    public Guid TargetOpenItemId { get; set; }
    public DateOnly OffsetDate { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}


public sealed class SupplierRefundLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SupplierRefundId { get; set; }
    public Guid SupplierInvoiceLineId { get; set; }
    public decimal Quantity { get; set; }
    public decimal OriginalUnitPrice { get; set; }
    public decimal NewUnitPrice { get; set; }
    public decimal Amount { get; set; }
}
