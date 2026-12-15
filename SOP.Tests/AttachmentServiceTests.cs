using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Attachments;
using SOPDB.Attachments;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Attachments;

namespace SOP.Tests;

public sealed partial class AttachmentServiceTests
{
    [Fact]
    public async Task Clean_upload_is_encrypted_persisted_linked_and_downloadable()
    {
        await using var db = CreateDatabase();
        var storage = new MemoryAttachmentStorage();
        var service = new AttachmentService(
            db,
            new AllowAllPermissionChecker(),
            storage,
            new CleanMalwareScanner(),
            Options.Create(new AttachmentPolicyOptions()));
        var principal = Principal();
        var content = Encoding.UTF8.GetBytes("%PDF-1.7\nsafe demo");
        var entityId = Guid.NewGuid();

        var uploaded = await service.UploadAsync(
            principal,
            new AttachmentUploadRequest(
                new MemoryStream(content),
                "invoice.pdf",
                "application/pdf",
                PermissionResources.Company,
                entityId));

        Assert.True(uploaded.Succeeded);
        Assert.Equal(MalwareScanStatuses.Clean, uploaded.ScanStatus);
        Assert.Single(db.AttachmentObjects);
        Assert.Single(db.Attachments);
        Assert.Single(db.AttachmentLinks);
        Assert.Single(db.AuditLogs);

        var download = await service.OpenReadAsync(
            principal, uploaded.AttachmentId!.Value);

        Assert.NotNull(download);
        await using var downloaded = download!.Content;
        using var buffer = new MemoryStream();
        await downloaded.CopyToAsync(buffer);
        Assert.Equal(content, buffer.ToArray());
        Assert.Equal(2, db.AuditLogs.Count());
    }

    [Fact]
    public async Task Scanner_failure_keeps_file_quarantined()
    {
        await using var db = CreateDatabase();
        var service = new AttachmentService(
            db,
            new AllowAllPermissionChecker(),
            new MemoryAttachmentStorage(),
            new FailedMalwareScanner(),
            Options.Create(new AttachmentPolicyOptions()));

        var uploaded = await service.UploadAsync(
            Principal(),
            new AttachmentUploadRequest(
                new MemoryStream("%PDF-1.7\npending"u8.ToArray()),
                "pending.pdf",
                "application/pdf",
                PermissionResources.Company,
                Guid.NewGuid()));

        Assert.False(uploaded.Succeeded);
        Assert.NotNull(uploaded.AttachmentId);
        Assert.Equal(MalwareScanStatuses.Failed, uploaded.ScanStatus);
        Assert.Null(await service.OpenReadAsync(
            Principal(), uploaded.AttachmentId.Value));
    }

    [Fact]
    public async Task File_storage_encrypts_bytes_at_rest_and_can_decrypt_them()
    {
        var root = Path.Combine(
            Path.GetTempPath(), "sop-attachment-tests", Guid.NewGuid().ToString("N"));
        var plaintext = Encoding.UTF8.GetBytes("sensitive attachment content");
        var storage = new EncryptedFileAttachmentStorage(
            Options.Create(new AttachmentStorageOptions
            {
                RootPath = root,
                EncryptionKeyBase64 = Convert.ToBase64String(
                    RandomNumberGenerator.GetBytes(32)),
                EncryptionKeyReference = "test:v1"
            }));
        const string storageKey = "2026/07/object.bin";

        try
        {
            await storage.WriteAsync(storageKey, plaintext);
            var encrypted = await File.ReadAllBytesAsync(
                Path.Combine(root, "2026", "07", "object.bin"));
            Assert.NotEqual(plaintext, encrypted);

            await using var decrypted = await storage.OpenReadAsync(storageKey);
            using var result = new MemoryStream();
            await decrypted.CopyToAsync(result);
            Assert.Equal(plaintext, result.ToArray());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ClaimsPrincipal Principal() =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, "Attachment Tester")
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed class MemoryAttachmentStorage : IAttachmentObjectStorage
    {
        private readonly Dictionary<string, byte[]> _content = [];

        public string ProviderName => "MemoryEncryptedTest";
        public string? EncryptionKeyReference => "test:v1";
        public bool IsConfigured => true;

        public Task WriteAsync(
            string storageKey,
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken = default)
        {
            _content.Add(storageKey, content.ToArray());
            return Task.CompletedTask;
        }

        public Task<Stream> OpenReadAsync(
            string storageKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(
                new MemoryStream(_content[storageKey], writable: false));

        public Task DeleteAsync(
            string storageKey,
            CancellationToken cancellationToken = default)
        {
            _content.Remove(storageKey);
            return Task.CompletedTask;
        }

        public Task<bool> CheckHealthAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class CleanMalwareScanner : IMalwareScanner
    {
        public bool IsConfigured => true;

        public Task<MalwareScanResult> ScanAsync(
            ReadOnlyMemory<byte> content,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new MalwareScanResult(MalwareScanStatuses.Clean));

        public Task<bool> CheckHealthAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FailedMalwareScanner : IMalwareScanner
    {
        public bool IsConfigured => false;

        public Task<MalwareScanResult> ScanAsync(
            ReadOnlyMemory<byte> content,
            string fileName,
            string contentType,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new MalwareScanResult(MalwareScanStatuses.Failed));

        public Task<bool> CheckHealthAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
