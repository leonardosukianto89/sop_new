using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Attachments;

public sealed class AttachmentObject
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(30)]
    public string StorageProvider { get; set; } = string.Empty;

    [MaxLength(500)]
    public string StorageKey { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    [MaxLength(64)]
    public string Sha256Hash { get; set; } = string.Empty;

    [MaxLength(150)]
    public string DetectedMimeType { get; set; } = string.Empty;

    [MaxLength(20)]
    public string MalwareScanStatus { get; set; } = MalwareScanStatuses.Pending;

    public DateTime? MalwareScannedAt { get; set; }

    [MaxLength(200)]
    public string? EncryptionKeyReference { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PurgedAt { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class Attachment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AttachmentObjectId { get; set; }

    [MaxLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string FileExtension { get; set; } = string.Empty;

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public Guid UploadedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? DeletedBy { get; set; }
    public DateTime? PurgeEligibleAt { get; set; }
    public long Version { get; set; } = 1;
}

public sealed class AttachmentLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AttachmentId { get; set; }

    [MaxLength(50)]
    public string Resource { get; set; } = string.Empty;

    public Guid EntityId { get; set; }
    public Guid? FieldDefinitionId { get; set; }

    [MaxLength(50)]
    public string? Category { get; set; }

    [MaxLength(255)]
    public string? DisplayName { get; set; }

    public int SortOrder { get; set; }
    public bool IsInternal { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
}

public static class MalwareScanStatuses
{
    public const string Pending = "Pending";
    public const string Clean = "Clean";
    public const string Infected = "Infected";
    public const string Failed = "Failed";

    public static readonly string[] All = [Pending, Clean, Infected, Failed];
}
