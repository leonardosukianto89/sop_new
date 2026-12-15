using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Service;

public static class ServiceAssignmentStatuses
{
    public const string Assigned = "Assigned";
    public const string Accepted = "Accepted";
    public const string InProgress = "In Progress";
    public const string Completed = "Completed";
    public const string Declined = "Declined";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Assigned, Accepted, InProgress, Completed, Declined, Cancelled
    ];

    public static bool IsTerminal(string status) =>
        status is Completed or Declined or Cancelled;
}

public static class ServiceAssignmentRoles
{
    public const string LeadTechnician = "Lead Technician";
    public const string Technician = "Technician";
    public const string Helper = "Helper";
    public const string Inspector = "Inspector";

    public static readonly string[] All =
    [
        LeadTechnician, Technician, Helper, Inspector
    ];
}

public sealed class ServiceAssignment : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkOrderId { get; set; }
    public Guid TechnicianUserId { get; set; }
    public int SequenceNumber { get; set; }

    [MaxLength(30)]
    public string Role { get; set; } = ServiceAssignmentRoles.Technician;

    [MaxLength(20)]
    public string Status { get; set; } = ServiceAssignmentStatuses.Assigned;

    [MaxLength(2000)]
    public string Instructions { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? OutcomeNote { get; set; }

    public DateTime ScheduledStart { get; set; }
    public DateTime ScheduledEnd { get; set; }
    public DateTime? ActualStart { get; set; }
    public DateTime? ActualEnd { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
