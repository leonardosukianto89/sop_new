namespace SOPMODEL.Entities.Presence;

public sealed class DailyPresence
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public string Timezone { get; set; } = "";
    public DateTime CheckInUtc { get; set; }
    public DateTime? CheckOutUtc { get; set; }
    public bool Corrected { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class PresenceCapture
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PresenceId { get; set; }
    public bool IsCheckIn { get; set; }
    public DateTime CapturedAtUtc { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double Accuracy { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? PhotoId { get; set; }
}

public enum CorrectionKind { CheckIn = 1, CheckOut, FullDay }
public enum CorrectionStatus { Pending, Approved, Rejected, Superseded }

public sealed class PresenceCorrection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public string Timezone { get; set; } = "";
    public CorrectionKind Kind { get; set; }
    public string Reason { get; set; } = "";
    public DateTime? ProposedInUtc { get; set; }
    public DateTime? ProposedOutUtc { get; set; }
    public DateTime? PreviousInUtc { get; set; }
    public DateTime? PreviousOutUtc { get; set; }
    public long? SourceVersion { get; set; }
    public Guid? AttachmentId { get; set; }
    public CorrectionStatus Status { get; set; }
    public int? PendingSlot { get; set; } = 1;
    public DateTime RequestedAtUtc { get; set; }
    public Guid? DecidedBy { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    public string? DecisionReason { get; set; }
}
