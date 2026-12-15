using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SOPDB.Settings;

namespace SOPDB.MasterData;

public sealed record ProtectedBankAccountNumber(
    byte[] Ciphertext,
    string Hash,
    string Last4,
    string EncryptionKeyReference);

public interface IPartnerBankAccountProtector
{
    ProtectedBankAccountNumber Protect(string accountNumber);
    string Unprotect(
        byte[] ciphertext,
        string hash,
        string encryptionKeyReference);
    string Hash(string accountNumber);
    string Mask(string last4);
}

public sealed class PartnerBankAccountProtector(
    IOptions<SecretSettingOptions> options) : IPartnerBankAccountProtector
{
    private const byte PayloadVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly SecretSettingOptions _options = options.Value;

    public ProtectedBankAccountNumber Protect(string accountNumber)
    {
        var canonical = Canonicalize(accountNumber);
        var plaintext = Encoding.UTF8.GetBytes(canonical);
        var masterKey = RequiredMasterKey();
        var encryptionKey = DeriveKey(
            masterKey,
            "sop:partner-bank-account:encryption:v1");
        var hashKey = DeriveKey(
            masterKey,
            "sop:partner-bank-account:hash:v1");
        try
        {
            var hashBytes = HMACSHA256.HashData(hashKey, plaintext);
            var hash = Convert.ToHexString(hashBytes);
            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var tag = new byte[TagSize];
            var encrypted = new byte[plaintext.Length];
            using (var aes = new AesGcm(encryptionKey, TagSize))
            {
                aes.Encrypt(
                    nonce,
                    plaintext,
                    encrypted,
                    tag,
                    hashBytes);
            }

            var payload = new byte[1 + NonceSize + TagSize + encrypted.Length];
            payload[0] = PayloadVersion;
            nonce.CopyTo(payload, 1);
            tag.CopyTo(payload, 1 + NonceSize);
            encrypted.CopyTo(payload, 1 + NonceSize + TagSize);
            return new ProtectedBankAccountNumber(
                payload,
                hash,
                canonical[^Math.Min(4, canonical.Length)..],
                _options.KeyReference);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(masterKey);
            CryptographicOperations.ZeroMemory(encryptionKey);
            CryptographicOperations.ZeroMemory(hashKey);
        }
    }

    public string Unprotect(
        byte[] ciphertext,
        string hash,
        string encryptionKeyReference)
    {
        if (!string.Equals(
                encryptionKeyReference,
                _options.KeyReference,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Nomor rekening memakai encryption key reference yang tidak aktif.");
        }
        if (ciphertext.Length <= 1 + NonceSize + TagSize ||
            ciphertext[0] != PayloadVersion)
        {
            throw new InvalidOperationException(
                "Payload nomor rekening terenkripsi tidak valid.");
        }

        byte[] hashBytes;
        try
        {
            hashBytes = Convert.FromHexString(hash);
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "Hash nomor rekening tidak valid.",
                exception);
        }
        if (hashBytes.Length != 32)
        {
            throw new InvalidOperationException(
                "Hash nomor rekening tidak valid.");
        }

        var masterKey = RequiredMasterKey();
        var encryptionKey = DeriveKey(
            masterKey,
            "sop:partner-bank-account:encryption:v1");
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
                    plaintext,
                    hashBytes);
            }
            return Encoding.UTF8.GetString(plaintext);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                "Integrity nomor rekening tidak valid atau key tidak cocok.",
                exception);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hashBytes);
            CryptographicOperations.ZeroMemory(masterKey);
            CryptographicOperations.ZeroMemory(encryptionKey);
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public string Hash(string accountNumber)
    {
        var canonical = Canonicalize(accountNumber);
        var plaintext = Encoding.UTF8.GetBytes(canonical);
        var masterKey = RequiredMasterKey();
        var hashKey = DeriveKey(
            masterKey,
            "sop:partner-bank-account:hash:v1");
        try
        {
            return Convert.ToHexString(
                HMACSHA256.HashData(hashKey, plaintext));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(masterKey);
            CryptographicOperations.ZeroMemory(hashKey);
        }
    }

    public string Mask(string last4) =>
        string.IsNullOrWhiteSpace(last4)
            ? "••••"
            : $"•••• •••• •••• {last4}";

    private byte[] RequiredMasterKey()
    {
        if (string.IsNullOrWhiteSpace(_options.MasterKeyBase64))
        {
            throw new InvalidOperationException(
                "SettingSecrets:MasterKeyBase64 wajib dikonfigurasi untuk enkripsi rekening.");
        }
        try
        {
            var key = Convert.FromBase64String(_options.MasterKeyBase64);
            if (key.Length != 32)
            {
                CryptographicOperations.ZeroMemory(key);
                throw new InvalidOperationException(
                    "Master key enkripsi rekening wajib 256-bit.");
            }
            return key;
        }
        catch (FormatException exception)
        {
            throw new InvalidOperationException(
                "Master key enkripsi rekening bukan Base64 valid.",
                exception);
        }
    }

    private static byte[] DeriveKey(byte[] masterKey, string context) =>
        HMACSHA256.HashData(
            masterKey,
            Encoding.UTF8.GetBytes(context));

    private static string Canonicalize(string accountNumber)
    {
        var value = new string(
            (accountNumber ?? string.Empty)
            .Where(character =>
                !char.IsWhiteSpace(character) &&
                character != '-')
            .Select(char.ToUpperInvariant)
            .ToArray());
        if (value.Length is < 4 or > 64 ||
            value.Any(character => !char.IsAsciiLetterOrDigit(character)))
        {
            throw new InvalidOperationException(
                "Nomor rekening wajib 4-64 karakter alfanumerik; spasi dan tanda hubung diabaikan.");
        }
        return value;
    }
}
