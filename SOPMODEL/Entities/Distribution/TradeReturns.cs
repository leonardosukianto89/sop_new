using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Distribution;

public sealed class TradeReturn : ICompanyTransaction
{
    [MaxLength(64)] public string? StandaloneHash { get; set; }

    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = "";
    [MaxLength(10)] public string Direction { get; set; } = "Sales";
    public Guid? SourceInvoiceId { get; set; }
    public Guid BranchId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid BusinessPartnerId { get; set; }
    public Guid CurrencyId { get; set; }
    public DateOnly ReturnDate { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Draft";
    [MaxLength(100)] public string? ReferenceNumber { get; set; }
    [MaxLength(100)] public string? DeliveryNoteNumber { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    public decimal SubtotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal ExchangeRateSnapshot { get; set; } = 1;
    public Guid? CreditOpenItemId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class TradeReturnLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TradeReturnId { get; set; }
    public Guid? SourceInvoiceLineId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? DirectUnitCost { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid? ConditionId { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
}

public sealed class TradeReturnUnit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TradeReturnLineId { get; set; }
    public Guid StockLotSerialId { get; set; }
}

public sealed class ReturnOffset : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Number { get; set; } = "";
    public Guid TradeReturnId { get; set; }
    public Guid TargetOpenItemId { get; set; }
    public DateOnly OffsetDate { get; set; }
    public decimal Amount { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Posted";
    [MaxLength(500)] public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public long Version { get; set; } = 1;
}
