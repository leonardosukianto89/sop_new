using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Identity;

public sealed class UserIdentity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    [MaxLength(30)]
    public string Provider { get; set; } = string.Empty;

    [MaxLength(200)]
    public string ProviderSubject { get; set; } = string.Empty;

    [MaxLength(254)]
    public string? ProviderEmail { get; set; }

    public bool IsVerified { get; set; }
    public DateTime? LastSignInAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class AuthSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    [MaxLength(100)]
    public string SecurityStampSnapshot { get; set; } = string.Empty;

    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    [MaxLength(200)]
    public string? RevokedReason { get; set; }
}
