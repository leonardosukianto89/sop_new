using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public sealed partial class BusinessPartner
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string PartnerType { get; set; } = "Customer";

    [MaxLength(30)]
    public string? TaxId { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(254)]
    public string? Email { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    public Guid? CustomerGroupId { get; set; }
    public Guid? SupplierGroupId { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class BusinessPartnerGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(20)]
    public string GroupKind { get; set; } = BusinessPartnerGroupKinds.Customer;

    public Guid? SalesPriceListId { get; set; }
    public Guid? PurchasePriceListId { get; set; }
    public Guid? PaymentTermId { get; set; }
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

public static class BusinessPartnerGroupKinds
{
    public const string Customer = "Customer";
    public const string Supplier = "Supplier";
    public static readonly string[] All = [Customer, Supplier];

    public static bool IsValid(string? value) =>
        All.Contains(value, StringComparer.Ordinal);
}
