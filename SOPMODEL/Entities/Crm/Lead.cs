using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Crm;

public static class LeadStatuses
{
    public const string New = "New";
    public const string Qualified = "Qualified";
    public const string Converted = "Converted";
    public const string Disqualified = "Disqualified";

    public static readonly string[] All =
    [
        New, Qualified, Converted, Disqualified
    ];
}

public sealed class Lead : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? CompanyName { get; set; }

    [MaxLength(254)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    public Guid OwnerUserId { get; set; }
    public Guid CurrencyId { get; set; }

    [MaxLength(30)]
    public string Status { get; set; } = LeadStatuses.New;

    [MaxLength(100)]
    public string Source { get; set; } = "Manual";

    public int Score { get; set; }
    public decimal EstimatedValue { get; set; }
    public DateTime ExpectedCloseDate { get; set; }
    public Guid? ConvertedBusinessPartnerId { get; set; }
    public Guid? ConvertedOpportunityId { get; set; }
    public DateTime? ConvertedAt { get; set; }
    public Guid? ConvertedBy { get; set; }
    public string CustomData { get; set; } = "{}";
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
