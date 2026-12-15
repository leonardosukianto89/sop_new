using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class Company
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? ReferenceCode { get; set; }

    [MaxLength(200)]
    public string LegalName { get; set; } = string.Empty;

    [MaxLength(200)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? TaxId { get; set; }

    [MaxLength(100)]
    public string? RegistrationNo { get; set; }

    public bool IsPkp { get; set; }

    [MaxLength(100)]
    public string? PkpNumber { get; set; }

    [MaxLength(50)]
    public string? BusinessEntityType { get; set; }

    public Guid BaseCurrencyId { get; set; }

    [MaxLength(50)]
    public string Timezone { get; set; } = "Asia/Jakarta";

    [MaxLength(10)]
    public string DefaultLanguage { get; set; } = "id-ID";

    public int FiscalYearStartMonth { get; set; } = 1;
    public string? Address { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(254)]
    public string? Email { get; set; }

    [MaxLength(500)]
    public string? Website { get; set; }

    [MaxLength(1000)]
    public string? InternalNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
