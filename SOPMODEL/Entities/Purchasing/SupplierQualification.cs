using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Purchasing;

public static class SupplierQualificationStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string RevisionRequested = "RevisionRequested";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Draft, PendingApproval, Approved, Rejected, RevisionRequested, Cancelled];
}

// SupplierId is the stable aggregate key. Renewal never erases a previous decision.
public sealed class SupplierQualification
{
    public Guid SupplierId { get; set; }
    public Guid? CurrentReviewId { get; set; }
    public Guid? ApprovedReviewId { get; set; }
    public int LastRevisionNumber { get; set; }
    public bool IsSuspended { get; set; }
    [MaxLength(1000)] public string? SuspensionReason { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public Guid? SuspendedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? UpdatedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SupplierQualificationReview : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(30)] public string Number { get; set; } = "";
    public Guid SupplierId { get; set; }
    public Guid? BranchId { get; set; }
    public int RevisionNumber { get; set; }
    public Guid? PreviousReviewId { get; set; }
    [MaxLength(30)] public string Status { get; set; } = SupplierQualificationStatuses.Draft;
    public DateOnly ValidFrom { get; set; }
    public DateOnly ValidTo { get; set; }
    public string CriteriaJson { get; set; } = "[]";
    [MaxLength(2000)] public string? Summary { get; set; }
    [MaxLength(120)] public string IdempotencyKey { get; set; } = "";
    [MaxLength(64)] public string CreateRequestHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid UpdatedBy { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public Guid? SubmittedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public Guid? DecidedBy { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class SupplierQualificationDecision
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SupplierId { get; set; }
    public Guid? ReviewId { get; set; }
    [MaxLength(30)] public string Action { get; set; } = "";
    [MaxLength(30)] public string? FromStatus { get; set; }
    [MaxLength(30)] public string ToStatus { get; set; } = "";
    [MaxLength(2000)] public string? Comment { get; set; }
    public Guid ActorId { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public long DocumentVersion { get; set; }
    [MaxLength(120)] public string IdempotencyKey { get; set; } = "";
    public Guid? WorkflowInstanceId { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = "";
}
