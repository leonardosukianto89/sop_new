using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Attachments;

namespace SOPDB.Attachments;

public sealed class EncryptedFileAttachmentStorage(
    IOptions<AttachmentStorageOptions> options) : IAttachmentObjectStorage
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly AttachmentStorageOptions _options = options.Value;

    public string ProviderName => "EncryptedFile";
    public string? EncryptionKeyReference => _options.EncryptionKeyReference;
    public bool IsConfigured => TryGetKey(out _);

    public async Task WriteAsync(
        string storageKey,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default)
    {
        var key = RequiredKey();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var ciphertext = new byte[content.Length];
        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, content.Span, ciphertext, tag);
        }

        var path = ResolvePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = new FileStream(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            81920,
            FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(nonce, cancellationToken);
        await stream.WriteAsync(tag, cancellationToken);
        await stream.WriteAsync(ciphertext, cancellationToken);
    }

    public async Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var encrypted = await File.ReadAllBytesAsync(
            ResolvePath(storageKey), cancellationToken);
        if (encrypted.Length < NonceSize + TagSize)
        {
            throw new InvalidDataException("Objek attachment terenkripsi tidak valid.");
        }

        var plaintext = new byte[encrypted.Length - NonceSize - TagSize];
        using (var aes = new AesGcm(RequiredKey(), TagSize))
        {
            aes.Decrypt(
                encrypted.AsSpan(0, NonceSize),
                encrypted.AsSpan(NonceSize + TagSize),
                encrypted.AsSpan(NonceSize, TagSize),
                plaintext);
        }
        return new MemoryStream(plaintext, writable: false);
    }

    public Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = ResolvePath(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        return Task.CompletedTask;
    }

    public Task<bool> CheckHealthAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsConfigured)
        {
            return Task.FromResult(false);
        }

        try
        {
            Directory.CreateDirectory(Path.GetFullPath(_options.RootPath));
            return Task.FromResult(true);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    private byte[] RequiredKey()
    {
        if (!TryGetKey(out var key))
        {
            throw new InvalidOperationException(
                "Attachment:Storage:EncryptionKeyBase64 wajib berisi key 256-bit.");
        }
        return key;
    }

    private bool TryGetKey(out byte[] key)
    {
        key = [];
        if (string.IsNullOrWhiteSpace(_options.EncryptionKeyBase64))
        {
            return false;
        }

        try
        {
            key = Convert.FromBase64String(_options.EncryptionKeyBase64);
            return key.Length == 32;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private string ResolvePath(string storageKey)
    {
        var root = Path.GetFullPath(_options.RootPath);
        var normalizedKey = storageKey.Replace('/', Path.DirectorySeparatorChar);
        var path = Path.GetFullPath(Path.Combine(root, normalizedKey));
        var requiredPrefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!path.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage key attachment tidak valid.");
        }
        return path;
    }
}
