using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Settings;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Settings;

namespace SOPDB.Settings;

public sealed partial class SecretSettingService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IOptions<SecretSettingOptions> options) : ISecretSettingService
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly SecretSettingOptions _options = options.Value;

    public async Task<SecretSettingMetadata> ReplaceAsync(
        ClaimsPrincipal principal,
        string settingKey,
        string plaintext,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeKey(settingKey);
        var actorId = ActorId(principal);
        if (!actorId.HasValue ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Setting,
                PermissionActions.Edit))
        {
            throw new UnauthorizedAccessException(
                "Permission Edit Setting diperlukan.");
        }
        if (string.IsNullOrEmpty(plaintext) || plaintext.Length > 65536)
        {
            throw new InvalidOperationException(
                "Secret wajib diisi dan maksimum 64 KB.");
        }

        var key = RequiredMasterKey();
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var tag = new byte[TagSize];
            var ciphertext = new byte[plaintextBytes.Length];
            using (var aes = new AesGcm(key, TagSize))
            {
                aes.Encrypt(nonce, plaintextBytes, ciphertext, tag);
            }

            var now = DateTime.UtcNow;
            var active = await db.SettingSecrets
                .Where(x =>
                    x.SettingKey == normalizedKey &&
                    x.Status == SettingSecretStatuses.Active)
                .ToListAsync(cancellationToken);
            foreach (var existing in active)
            {
                existing.Status = SettingSecretStatuses.Replaced;
                existing.ReplacedAt = now;
                existing.Version++;
            }

            var secret = new SettingSecret
            {
                SettingKey = normalizedKey,
                Ciphertext = ciphertext,
                Nonce = nonce,
                AuthenticationTag = tag,
                Fingerprint = Convert.ToHexString(
                    SHA256.HashData(plaintextBytes)),
                EncryptionKeyReference = _options.KeyReference,
                CreatedAt = now,
                CreatedBy = actorId.Value
            };
            db.SettingSecrets.Add(secret);
            db.AuditLogs.Add(Audit(
                principal,
                "SECRET_REPLACE",
                normalizedKey,
                $"Secret diganti; fingerprint={secret.Fingerprint[..12]}."));
            await db.SaveChangesAsync(cancellationToken);
            return Metadata(secret);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public async Task<string?> ResolveInternalAsync(
        string settingKey,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeKey(settingKey);
        var secret = await db.SettingSecrets.AsNoTracking()
            .Where(x =>
                x.SettingKey == normalizedKey &&
                x.Status == SettingSecretStatuses.Active)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (secret is null)
        {
            return null;
        }
        if (!string.Equals(
                secret.EncryptionKeyReference,
                _options.KeyReference,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Secret memakai encryption key reference yang tidak aktif.");
        }

        var key = RequiredMasterKey();
        var plaintext = new byte[secret.Ciphertext.Length];
        try
        {
            using (var aes = new AesGcm(key, TagSize))
            {
                aes.Decrypt(
                    secret.Nonce,
                    secret.Ciphertext,
                    secret.AuthenticationTag,
                    plaintext);
            }
            return Encoding.UTF8.GetString(plaintext);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                "Integrity secret tidak valid atau key tidak cocok.", exception);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public async Task<bool> RevokeAsync(
        ClaimsPrincipal principal,
        string settingKey,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = NormalizeKey(settingKey);
        var actorId = ActorId(principal);
        if (!actorId.HasValue ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Setting,
                PermissionActions.Edit))
        {
            return false;
        }

        var secret = await db.SettingSecrets.SingleOrDefaultAsync(
            x =>
                x.SettingKey == normalizedKey &&
                x.Status == SettingSecretStatuses.Active,
            cancellationToken);
        if (secret is null || secret.Version != expectedVersion)
        {
            return false;
        }

        secret.Status = SettingSecretStatuses.Revoked;
        secret.RevokedAt = DateTime.UtcNow;
        secret.RevokedBy = actorId;
        secret.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "SECRET_REVOKE",
            normalizedKey,
            $"Secret dicabut; fingerprint={secret.Fingerprint[..12]}."));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private byte[] RequiredMasterKey()
    {
        if (string.IsNullOrWhiteSpace(_options.MasterKeyBase64))
        {
            throw new InvalidOperationException(
                "SettingSecrets:MasterKeyBase64 belum dikonfigurasi.");
        }
        try
        {
            var key = Convert.FromBase64String(_options.MasterKeyBase64);
            if (key.Length != 32)
            {
                CryptographicOperations.ZeroMemory(key);
                throw new InvalidOperationException(
                    "Setting secret master key wajib 256-bit.");
            }
            return key;
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "Setting secret master key bukan Base64 valid.", exception);
        }
    }

    private static string NormalizeKey(string settingKey)
    {
        var normalized = settingKey?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!SettingKeyPattern().IsMatch(normalized))
        {
            throw new InvalidOperationException(
                "Setting key hanya boleh memakai a-z, 0-9, titik, underscore, dan dash.");
        }
        return normalized;
    }

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actorId)
            ? actorId
            : null;

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        string settingKey,
        string summary) => new()
    {
        ActorUserId = ActorId(principal),
        ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
        Action = action,
        Resource = PermissionResources.Setting,
        EntityId = settingKey,
        Summary = summary,
        IsSensitive = true
    };

    private static SecretSettingMetadata Metadata(SettingSecret secret) =>
        new(
            secret.Id,
            secret.SettingKey,
            secret.Fingerprint,
            secret.EncryptionKeyReference,
            secret.Status,
            secret.CreatedAt,
            secret.Version);

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,99}$")]
    private static partial Regex SettingKeyPattern();
}
