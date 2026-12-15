using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public sealed class SalesOrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public Guid? QuotationLineId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? UnitOfMeasureId { get; set; }
    public Guid? WarehouseId { get; set; }
    public int LineNumber { get; set; }

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(20)]
    public string FulfillmentStatus { get; set; } = "Open";

    public decimal Quantity { get; set; }
    public decimal BaseUnitPrice { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal DeliveredQuantity { get; set; }
    public decimal InvoicedQuantity { get; set; }
    public decimal CancelledQuantity { get; set; }
    public long Version { get; set; } = 1;
}
