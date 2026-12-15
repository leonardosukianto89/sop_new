using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SOPDB.Settings;

namespace SOPDB.Integration;

public sealed record ProtectedWebhookSecret(
    byte[] Ciphertext,
    string Hash,
    string Hint,
    string EncryptionKeyReference);

public interface IWebhookSecretProtector
{
    ProtectedWebhookSecret Protect(string plaintext);
    string Unprotect(byte[] ciphertext, string encryptionKeyReference);
    string Hash(string plaintext);
}

public sealed class WebhookSecretProtector(
    IOptions<SecretSettingOptions> options) : IWebhookSecretProtector
{
    private const byte PayloadVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly SecretSettingOptions _options = options.Value;

    public ProtectedWebhookSecret Protect(string plaintext)
    {
        if (string.IsNullOrWhiteSpace(plaintext) ||
            plaintext.Length is < 16 or > 256)
        {
            throw new InvalidOperationException(
                "Webhook signing secret wajib 16-256 karakter.");
        }

        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var masterKey = RequiredMasterKey();
        var encryptionKey = DeriveKey(
            masterKey,
            "sop:webhook-signing-secret:encryption:v1");
        var hashKey = DeriveKey(
            masterKey,
            "sop:webhook-signing-secret:hash:v1");
        try
        {
            var hash = Convert.ToHexString(
                HMACSHA256.HashData(hashKey, plaintextBytes));
            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var tag = new byte[TagSize];
            var encrypted = new byte[plaintextBytes.Length];
            using (var aes = new AesGcm(encryptionKey, TagSize))
            {
                aes.Encrypt(nonce, plaintextBytes, encrypted, tag);
            }

            var payload = new byte[1 + NonceSize + TagSize + encrypted.Length];
            payload[0] = PayloadVersion;
            nonce.CopyTo(payload, 1);
            tag.CopyTo(payload, 1 + NonceSize);
            encrypted.CopyTo(payload, 1 + NonceSize + TagSize);
            return new ProtectedWebhookSecret(
                payload,
                hash,
                plaintext.Length <= 4 ? plaintext : $"...{plaintext[^4..]}",
                _options.KeyReference);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            CryptographicOperations.ZeroMemory(masterKey);
            CryptographicOperations.ZeroMemory(encryptionKey);
            CryptographicOperations.ZeroMemory(hashKey);
        }
    }

    public string Unprotect(
        byte[] ciphertext,
        string encryptionKeyReference)
    {
        if (!string.Equals(
                encryptionKeyReference,
                _options.KeyReference,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Webhook signing secret memakai encryption key reference yang tidak aktif.");
        }
        if (ciphertext.Length <= 1 + NonceSize + TagSize ||
            ciphertext[0] != PayloadVersion)
        {
            throw new InvalidOperationException(
                "Payload webhook signing secret tidak valid.");
        }

        var masterKey = RequiredMasterKey();
        var encryptionKey = DeriveKey(
            masterKey,
            "sop:webhook-signing-secret:encryption:v1");
        var plaintext = new byte[
            ciphertext.Length - 1 - NonceSize - TagSize];
        try
        {
            using (var aes = new AesGcm(encryptionKey, TagSize))
            {
                aes.Decrypt(
                    ciphertext.AsSpan(1, NonceSize),
                    ciphertext.AsSpan(1 + NonceSize + TagSize),
                    ciphertext.AsSpan(1 + NonceSize, TagSize),
                    plaintext);
            }
            return Encoding.UTF8.GetString(plaintext);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                "Integrity webhook signing secret tidak valid atau key tidak cocok.",
                exception);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(masterKey);
            CryptographicOperations.ZeroMemory(encryptionKey);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public string Hash(string plaintext)
    {
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var masterKey = RequiredMasterKey();
        var hashKey = DeriveKey(
            masterKey,
            "sop:webhook-signing-secret:hash:v1");
        try
        {
            return Convert.ToHexString(
                HMACSHA256.HashData(hashKey, plaintextBytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            CryptographicOperations.ZeroMemory(masterKey);
            CryptographicOperations.ZeroMemory(hashKey);
        }
    }

    private byte[] RequiredMasterKey()
    {
        if (string.IsNullOrWhiteSpace(_options.MasterKeyBase64))
        {
            throw new InvalidOperationException(
                "SettingSecrets:MasterKeyBase64 wajib dikonfigurasi untuk webhook signing secret.");
        }
        try
        {
            var key = Convert.FromBase64String(_options.MasterKeyBase64);
            if (key.Length != 32)
            {
                CryptographicOperations.ZeroMemory(key);
                throw new InvalidOperationException(
                    "Master key webhook signing secret wajib 256-bit.");
            }
            return key;
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "Master key webhook signing secret bukan Base64 valid.",
                exception);
        }
    }

    private static byte[] DeriveKey(byte[] masterKey, string context) =>
        HMACSHA256.HashData(
            masterKey,
            Encoding.UTF8.GetBytes(context));
}
