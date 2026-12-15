using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Crm;

public static class OpportunityActivityTypes
{
    public const string Call = "Call";
    public const string Meeting = "Meeting";
    public const string FollowUp = "FollowUp";
    public const string Note = "Note";
    public const string Email = "Email";

    public static readonly string[] All =
    [
        Call, Meeting, FollowUp, Note, Email
    ];
}

public static class OpportunityActivityStatuses
{
    public const string ToDo = "To Do";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All =
    [
        ToDo, Done, Cancelled
    ];
}

public sealed class OpportunityActivity : ICompanyTransaction
{
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpportunityId { get; set; }
    public Guid CreatedBy { get; set; }
    public int SequenceNumber { get; set; }

    [MaxLength(30)]
    public string ActivityType { get; set; } = OpportunityActivityTypes.FollowUp;

    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = OpportunityActivityStatuses.ToDo;

    [MaxLength(2000)]
    public string? Note { get; set; }

    public DateTime DueAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
