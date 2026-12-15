using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Finance;

public sealed class OperationalAccountMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(40)] public string Role { get; set; } = "";
    public Guid FinanceAccountId { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class InventoryCostLayer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid? StockLotSerialId { get; set; }
    public Guid? SourceLedgerId { get; set; }
    [MaxLength(120)] public string SourceKey { get; set; } = "";
    public decimal ReceivedQuantity { get; set; }
    public decimal RemainingQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class InventoryCostAllocation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid IssueLedgerId { get; set; }
    public Guid CostLayerId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
}
