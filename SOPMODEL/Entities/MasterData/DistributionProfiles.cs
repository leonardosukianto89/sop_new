using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.MasterData;

public sealed partial class BusinessPartner
{
    [MaxLength(50)] public string? LegacyCode { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? ProvinceId { get; set; }
    public Guid? CityId { get; set; }
    public Guid? AreaId { get; set; }
    public Guid? SalespersonId { get; set; }
    public Guid? CustomerTypeId { get; set; }
    public Guid? CustomerClassId { get; set; }
    [MaxLength(20)] public string? PostalCode { get; set; }
    [MaxLength(50)] public string? Phone2 { get; set; }
    [MaxLength(50)] public string? Mobile { get; set; }
    [MaxLength(50)] public string? Fax { get; set; }
    [MaxLength(200)] public string? OwnerName { get; set; }
    [MaxLength(300)] public string? Website { get; set; }
    [MaxLength(200)] public string? TaxName { get; set; }
    [MaxLength(1000)] public string? TaxAddress { get; set; }
    [MaxLength(30)] public string? NationalId { get; set; }
    [MaxLength(2000)] public string? InternalNote { get; set; }
    public bool IsBlacklisted { get; set; }
    [MaxLength(500)] public string? BlacklistReason { get; set; }
    public decimal CreditLimit { get; set; }
    public Guid? CreditLimitCurrencyId { get; set; }
    public bool EnforceCreditLimit { get; set; }
    public bool BlockOverdue { get; set; }
    public Guid? DefaultPaymentTermId { get; set; }
    public decimal DefaultDiscountPercent { get; set; }
    [MaxLength(50)] public string? MemberNumber { get; set; }
    public DateOnly? BirthDate { get; set; }
}

public sealed partial class Product
{
    [MaxLength(50)] public string? LegacyCode { get; set; }
    public Guid? ColorId { get; set; }
    public Guid? ConditionId { get; set; }
    public Guid? ModelId { get; set; }
    public Guid? DistributionGroupId { get; set; }
    [MaxLength(100)] public string? Variant { get; set; }
    public decimal MinimumSellingPrice { get; set; }
}
