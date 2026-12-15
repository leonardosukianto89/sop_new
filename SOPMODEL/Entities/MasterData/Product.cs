using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public sealed partial class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public Guid? CategoryId { get; set; }
    public Guid? BrandId { get; set; }
    public Guid? ProductTypeMasterId { get; set; }

    [MaxLength(30)]
    public string ProductType { get; set; } = "Stock";

    [MaxLength(30)]
    public string DefaultUom { get; set; } = "PCS";

    [MaxLength(30)]
    public string TrackingType { get; set; } = "None";

    [MaxLength(30)]
    public string ValuationMethod { get; set; } = "FIFO";

    [MaxLength(30)]
    public string PickingStrategy { get; set; } = "FIFO";

    [MaxLength(1000)]
    public string? Description { get; set; }

    public decimal UnitPrice { get; set; }
    public bool IsSellable { get; set; } = true;
    public bool IsPurchasable { get; set; } = true;
    public bool IsInventoryItem { get; set; } = true;
    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}
