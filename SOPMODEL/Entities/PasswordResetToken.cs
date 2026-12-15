using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities;

public sealed class PasswordResetToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    [MaxLength(64)]
    public string TokenHash { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Purpose { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class TokenPurposes
{
    public const string SetPassword = "SetPassword";
    public const string ResetPassword = "ResetPassword";
}
