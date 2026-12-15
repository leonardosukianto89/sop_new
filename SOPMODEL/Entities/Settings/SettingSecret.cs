using System.ComponentModel.DataAnnotations;

namespace SOPMODEL.Entities.Settings;

public sealed class SettingSecret
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [MaxLength(100)]
    public string SettingKey { get; set; } = string.Empty;

    public byte[] Ciphertext { get; set; } = [];
    public byte[] Nonce { get; set; } = [];
    public byte[] AuthenticationTag { get; set; } = [];

    [MaxLength(64)]
    public string Fingerprint { get; set; } = string.Empty;

    [MaxLength(200)]
    public string EncryptionKeyReference { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Status { get; set; } = SettingSecretStatuses.Active;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid CreatedBy { get; set; }
    public DateTime? ReplacedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Guid? RevokedBy { get; set; }
    public long Version { get; set; } = 1;
}

public static class SettingSecretStatuses
{
    public const string Active = "Active";
    public const string Replaced = "Replaced";
    public const string Revoked = "Revoked";
}
