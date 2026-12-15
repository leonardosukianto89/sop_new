using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public sealed class SalesPriceList
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public Guid CurrencyId { get; set; }
    public Guid? BranchId { get; set; }
    public bool TaxInclusive { get; set; }
    public bool IsActive { get; set; } = true;

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchasePriceList
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public Guid CurrencyId { get; set; }
    public Guid? BranchId { get; set; }
    public bool TaxInclusive { get; set; }
    public bool IsActive { get; set; } = true;

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SalesPriceListVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesPriceListId { get; set; }
    public int VersionNo { get; set; } = 1;
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; } = DateOnly.MaxValue;

    [MaxLength(20)]
    public string Status { get; set; } = PriceListVersionStatuses.Draft;

    public Guid? SupersedesVersionId { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchasePriceListVersion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchasePriceListId { get; set; }
    public int VersionNo { get; set; } = 1;
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; } = DateOnly.MaxValue;

    [MaxLength(20)]
    public string Status { get; set; } = PriceListVersionStatuses.Draft;

    public Guid? SupersedesVersionId { get; set; }
    public DateTime? PublishedAt { get; set; }
    public Guid? PublishedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SalesPriceListItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesPriceListVersionId { get; set; }
    public Guid ProductId { get; set; }
    public Guid UnitOfMeasureId { get; set; }
    public decimal MinimumQuantity { get; set; }
    public decimal UnitPrice { get; set; }

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public Guid ArchiveKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PurchasePriceListItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchasePriceListVersionId { get; set; }
    public Guid ProductSupplierId { get; set; }
    public Guid UnitOfMeasureId { get; set; }
    public decimal MinimumQuantity { get; set; }
    public decimal UnitPrice { get; set; }

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public Guid ArchiveKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PriceListImportBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(20)]
    public string Kind { get; set; } = PriceListKinds.Sales;

    public Guid PriceListVersionId { get; set; }

    [MaxLength(255)]
    public string FileName { get; set; } = string.Empty;

    [MaxLength(64)]
    public string ContentHash { get; set; } = string.Empty;

    public string RowsJson { get; set; } = "[]";
    public int RowCount { get; set; }
    public int ErrorCount { get; set; }
    public int WarningCount { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = PriceListImportStatuses.Previewed;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? CommittedAt { get; set; }
    public Guid? CommittedBy { get; set; }
    public long Version { get; set; } = 1;
}

public static class PriceListKinds
{
    public const string Sales = "Sales";
    public const string Purchase = "Purchase";
    public static readonly string[] All = [Sales, Purchase];

    public static bool IsValid(string? value) =>
        All.Contains(value, StringComparer.Ordinal);
}

public static class PriceListVersionStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Superseded = "Superseded";
    public static readonly string[] All = [Draft, Published, Superseded];
}

public static class PriceListImportStatuses
{
    public const string Previewed = "Previewed";
    public const string Committed = "Committed";
    public const string Expired = "Expired";
}
