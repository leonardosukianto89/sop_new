using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public sealed class ProductCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class ProductBrand
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class ProductTypeMaster
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? AllowedItemKind { get; set; }

    public bool DefaultSellable { get; set; } = true;
    public bool DefaultPurchasable { get; set; } = true;
    public bool DefaultInventoryItem { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class UomCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class UnitOfMeasure
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UomCategoryId { get; set; }

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Symbol { get; set; } = string.Empty;

    public int DecimalPrecision { get; set; }
    public bool AllowFraction { get; set; }
    public bool IsReferenceUom { get; set; }
    public decimal? FactorToReference { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long Version { get; set; } = 1;
}

public sealed class ProductUom
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid UnitOfMeasureId { get; set; }
    public decimal ConversionFactorToBase { get; set; } = 1;
    public bool IsBaseUom { get; set; }
    public bool IsSalesUom { get; set; }
    public bool IsPurchaseUom { get; set; }
    public bool IsInventoryUom { get; set; }
    public int VersionNo { get; set; } = 1;
    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow;
    public bool IsCurrent { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public sealed class ProductIdentifier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid ProductUomId { get; set; }

    [MaxLength(30)]
    public string IdentifierType { get; set; } = "Barcode";

    [MaxLength(100)]
    public string Value { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ProductSupplier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid BusinessPartnerId { get; set; }
    public Guid ProductUomId { get; set; }

    [MaxLength(100)]
    public string? SupplierProductCode { get; set; }

    public int LeadTimeDays { get; set; }
    public decimal MinimumOrderQuantity { get; set; }
    public int Priority { get; set; } = 1;
    public bool IsPreferred { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
