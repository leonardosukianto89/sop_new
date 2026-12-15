namespace SOPMODEL.Entities.Core;

public sealed class SalesOrderQuotation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public Guid QuotationId { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class SalesOrderPurchaseRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public Guid PurchaseRequestId { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class PurchaseRequestPurchaseOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseRequestId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class PurchaseOrderReceipt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseOrderId { get; set; }
    public Guid PurchaseReceiptId { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class PurchaseOrderPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseOrderId { get; set; }
    public Guid PaymentId { get; set; }
    public decimal AllocatedAmount { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class SalesOrderDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public Guid OrderDeliveryId { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class OrderDeliveryGoodsIssue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OrderDeliveryId { get; set; }
    public Guid SalesGoodsIssueId { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}

public sealed class SalesOrderPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public Guid PaymentId { get; set; }
    public decimal AllocatedAmount { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
    public Guid? LinkedBy { get; set; }
}
