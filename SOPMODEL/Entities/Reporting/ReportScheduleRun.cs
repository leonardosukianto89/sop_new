using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Reporting;

public sealed class ReportScheduleRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScheduleId { get; set; }
    public DateTime ScheduledFor { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(20)] public string Status { get; set; } = "Queued";
    public int AttemptCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    [MaxLength(2000)] public string? Error { get; set; }
    public long Version { get; set; } = 1;
}

// One permission-filtered export per recipient and format. Never share an owner's snapshot.
public sealed class ReportScheduleOutput
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RunId { get; set; }
    public Guid RecipientUserId { get; set; }
    [MaxLength(10)] public string Format { get; set; } = "CSV";
    public Guid ExecutionId { get; set; }
    public Guid ExportId { get; set; }
}

// Inspectable local delivery adapter: no external email is sent by the demo scheduler.
public sealed class ReportScheduleDelivery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RunId { get; set; }
    public Guid RecipientUserId { get; set; }
    [MaxLength(20)] public string Channel { get; set; } = "LocalDemo";
    public bool HasAttachments { get; set; }
    public string ManifestJson { get; set; } = "[]";
    public DateTime DeliveredAt { get; set; } = DateTime.UtcNow;
}
