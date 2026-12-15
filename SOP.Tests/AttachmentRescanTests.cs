using Microsoft.Extensions.Options;
using SOPAPPLICATION.Attachments;
using SOPDB.Attachments;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Attachments;

namespace SOP.Tests;

public sealed partial class AttachmentServiceTests
{
    [Theory]
    [InlineData(MalwareScanStatuses.Clean, true)]
    [InlineData(MalwareScanStatuses.Failed, false)]
    [InlineData(MalwareScanStatuses.Infected, false)]
    public async Task Administrator_rescan_reuses_quarantined_object_and_keeps_download_blocked_until_clean(string status, bool succeeds)
    {
        await using var db = CreateDatabase(); var principal = Principal();
        db.Users.Add(new ApplicationUser { Id = Guid.Parse(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value),
            UserName = "rescan-admin", IsBuiltinAdmin = true, Status = UserStatuses.Active });
        await db.SaveChangesAsync();
        var scanner = new MutableScanner();
        var service = new AttachmentService(db, new AllowAllPermissionChecker(), new MemoryAttachmentStorage(), scanner,
            Options.Create(new AttachmentPolicyOptions()));
        var upload = await service.UploadAsync(principal, new(new MemoryStream("QA rescan"u8.ToArray()), "qa.txt", "text/plain", PermissionResources.Task, Guid.NewGuid()));
        Assert.False(upload.Succeeded); Assert.NotNull(upload.AttachmentId);
        Assert.Null(await service.OpenReadAsync(principal, upload.AttachmentId.Value));
        scanner.Status = status;
        var rescan = await service.RescanAsync(principal, upload.AttachmentId.Value, 1);
        Assert.Equal(succeeds, rescan.Succeeded); Assert.Equal(status, rescan.ScanStatus);
        Assert.Single(db.Attachments); Assert.Single(db.AttachmentObjects); Assert.Single(db.AttachmentLinks);
        Assert.Equal(2, db.Attachments.Single().Version);
        Assert.Equal(succeeds, await service.OpenReadAsync(principal, upload.AttachmentId.Value) is not null);
        Assert.Single(db.AuditLogs.Where(x => x.Action == "ATTACHMENT_RESCAN"));
        Assert.False((await service.RescanAsync(principal, upload.AttachmentId.Value, 1)).Succeeded);
        Assert.Single(db.AuditLogs.Where(x => x.Action == "ATTACHMENT_RESCAN"));
        if (status == MalwareScanStatuses.Infected)
            Assert.False((await service.RescanAsync(principal, upload.AttachmentId.Value, 2)).Succeeded);
    }

    [Fact]
    public async Task Non_administrator_cannot_rescan_even_with_resource_edit_permission()
    {
        await using var db = CreateDatabase(); var principal = Principal(); var scanner = new MutableScanner();
        var service = new AttachmentService(db, new AllowAllPermissionChecker(), new MemoryAttachmentStorage(), scanner,
            Options.Create(new AttachmentPolicyOptions()));
        var upload = await service.UploadAsync(principal, new(new MemoryStream("QA rescan forbidden"u8.ToArray()), "qa.txt", "text/plain", PermissionResources.Task, Guid.NewGuid()));
        scanner.Status = MalwareScanStatuses.Clean;
        Assert.False((await service.RescanAsync(principal, upload.AttachmentId!.Value, 1)).Succeeded);
        Assert.Equal(MalwareScanStatuses.Failed, db.AttachmentObjects.Single().MalwareScanStatus);
        Assert.Equal(1, db.Attachments.Single().Version);
        Assert.Empty(db.AuditLogs.Where(x => x.Action == "ATTACHMENT_RESCAN"));
    }

    private sealed class MutableScanner : IMalwareScanner
    {
        public string Status { get; set; } = MalwareScanStatuses.Failed;
        public bool IsConfigured => true;
        public Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<MalwareScanResult> ScanAsync(ReadOnlyMemory<byte> content, string fileName, string contentType,
            CancellationToken cancellationToken = default) => Task.FromResult(new MalwareScanResult(Status));
    }
}
