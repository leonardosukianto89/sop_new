using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Sales;

public sealed class QuotationLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuotationId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? UnitOfMeasureId { get; set; }
    public int LineNumber { get; set; }

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    public decimal Quantity { get; set; }
    public decimal BaseUnitPrice { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public bool DiscountRequiresApproval { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public bool IsAlternative { get; set; }

    [MaxLength(50)]
    public string? AlternativeGroupKey { get; set; }

    public decimal AcceptedQuantity { get; set; }
    public long Version { get; set; } = 1;
}
