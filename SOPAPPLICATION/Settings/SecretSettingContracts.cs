using System.Security.Claims;

namespace SOPAPPLICATION.Settings;

public sealed record SecretSettingMetadata(
    Guid Id,
    string SettingKey,
    string Fingerprint,
    string EncryptionKeyReference,
    string Status,
    DateTime CreatedAt,
    long Version);

public interface ISecretSettingService
{
    Task<SecretSettingMetadata> ReplaceAsync(
        ClaimsPrincipal principal,
        string settingKey,
        string plaintext,
        CancellationToken cancellationToken = default);

    Task<string?> ResolveInternalAsync(
        string settingKey,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeAsync(
        ClaimsPrincipal principal,
        string settingKey,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}
