using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public sealed class SalesInvoiceLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesInvoiceId { get; set; }
    public int LineNumber { get; set; }
    public Guid? SalesOrderId { get; set; }
    public Guid? SalesOrderLineId { get; set; }
    public string SerialUnitIdsJson { get; set; } = "[]";
    public Guid? StockLotSerialId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? UnitOfMeasureId { get; set; }
    public Guid? WarehouseId { get; set; }

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}
