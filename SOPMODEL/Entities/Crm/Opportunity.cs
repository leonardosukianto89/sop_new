using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Crm;

public static class OpportunityStages
{
    public const string New = "New";
    public const string Qualified = "Qualified";
    public const string Proposal = "Proposal";
    public const string Negotiation = "Negotiation";
    public const string Won = "Won";
    public const string Lost = "Lost";

    public static readonly string[] All =
    [
        New, Qualified, Proposal, Negotiation, Won, Lost
    ];

    public static readonly string[] OpenStages =
    [
        New, Qualified, Proposal, Negotiation
    ];
}

public static class OpportunityStatuses
{
    public const string Open = "Open";
    public const string Won = "Won";
    public const string Lost = "Lost";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Open, Won, Lost, Cancelled
    ];
}

public sealed class Opportunity : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LeadId { get; set; }
    public Guid BusinessPartnerId { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid CurrencyId { get; set; }

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Stage { get; set; } = "Qualified";

    [MaxLength(20)]
    public string Status { get; set; } = OpportunityStatuses.Open;

    public int Probability { get; set; }
    public decimal EstimatedValue { get; set; }

    [MaxLength(100)]
    public string Source { get; set; } = "Manual";

    public int LeadScore { get; set; }

    [MaxLength(500)]
    public string? WonLostReason { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime ExpectedCloseDate { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
