using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class AuditLog
{
    public long Id { get; set; }
    public Guid? ActorUserId { get; set; }

    [MaxLength(200)]
    public string ActorName { get; set; } = "System";

    [MaxLength(50)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? EntityId { get; set; }

    [MaxLength(500)]
    public string Summary { get; set; } = string.Empty;

    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }

    [MaxLength(100)]
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    public bool IsSensitive { get; set; }

    [MaxLength(64)]
    public string? PreviousHash { get; set; }

    [MaxLength(64)]
    public string? EventHash { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
