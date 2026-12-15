using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Service;

public static class WorkOrderStatuses
{
    public const string Draft = "Draft";
    public const string Scheduled = "Scheduled";
    public const string InProgress = "In Progress";
    public const string OnHold = "On Hold";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        Draft, Scheduled, InProgress, OnHold, Completed, Cancelled
    ];

    public static bool IsTerminal(string status) =>
        status is Completed or Cancelled;
}

public static class WorkOrderTypes
{
    public const string Inspection = "Inspection";
    public const string Repair = "Repair";
    public const string Installation = "Installation";
    public const string PreventiveMaintenance = "Preventive Maintenance";
    public const string CorrectiveMaintenance = "Corrective Maintenance";
    public const string Other = "Other";

    public static readonly string[] All =
    [
        Inspection,
        Repair,
        Installation,
        PreventiveMaintenance,
        CorrectiveMaintenance,
        Other
    ];
}

public sealed class WorkOrder : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ServiceCaseId { get; set; }
    public Guid BranchId { get; set; }
    public Guid OwnerUserId { get; set; }

    [MaxLength(30)]
    public string Number { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(30)]
    public string WorkType { get; set; } = WorkOrderTypes.Repair;

    [MaxLength(20)]
    public string Status { get; set; } = WorkOrderStatuses.Draft;

    [MaxLength(20)]
    public string Priority { get; set; } = ServiceCasePriorities.Medium;

    [MaxLength(1000)]
    public string ServiceAddress { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? CompletionNote { get; set; }

    [MaxLength(2000)]
    public string? CancellationReason { get; set; }

    public DateTime? ScheduledStart { get; set; }
    public DateTime? ScheduledEnd { get; set; }
    public DateTime? ActualStart { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}
