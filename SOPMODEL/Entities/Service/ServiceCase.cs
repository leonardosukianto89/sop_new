using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Service;

public static class ServiceCaseStatuses
{
    public const string New = "New";
    public const string InProgress = "In Progress";
    public const string OnHold = "On Hold";
    public const string Resolved = "Resolved";
    public const string Closed = "Closed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        New, InProgress, OnHold, Resolved, Closed, Cancelled
    ];

    public static readonly string[] OpenStatuses =
    [
        New, InProgress, OnHold
    ];

    public static bool IsTerminal(string status) =>
        status is Closed or Cancelled;
}

public static class ServiceCasePriorities
{
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";
    public const string Urgent = "Urgent";

    public static readonly string[] All =
    [
        Low, Medium, High, Urgent
    ];
}

public static class ServiceCaseOrigins
{
    public const string Phone = "Phone";
    public const string Email = "Email";
    public const string Web = "Web";
    public const string WhatsApp = "WhatsApp";
    public const string WalkIn = "Walk In";
    public const string Internal = "Internal";

    public static readonly string[] All =
    [
        Phone, Email, Web, WhatsApp, WalkIn, Internal
    ];
}

public sealed class ServiceCase : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BusinessPartnerId { get; set; }
    public Guid OwnerUserId { get; set; }

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = ServiceCaseStatuses.New;

    [MaxLength(20)]
    public string Priority { get; set; } = ServiceCasePriorities.Medium;

    [MaxLength(30)]
    public string Origin { get; set; } = ServiceCaseOrigins.Phone;

    [MaxLength(150)]
    public string? ContactName { get; set; }

    [MaxLength(254)]
    public string? ContactEmail { get; set; }

    [MaxLength(50)]
    public string? ContactPhone { get; set; }

    [MaxLength(2000)]
    public string? ResolutionNote { get; set; }

    public string CustomData { get; set; } = "{}";
    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;
    public DateTime? TargetResolutionAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public Guid? ResolvedBy { get; set; }
    public DateTime? ClosedAt { get; set; }
    public Guid? ClosedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
