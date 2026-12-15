using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Attachments;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Attachments;
using AttachmentEntity = SOPMODEL.Entities.Attachments.Attachment;

namespace SOPDB.Attachments;

public sealed class AttachmentService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IAttachmentObjectStorage storage,
    IMalwareScanner malwareScanner,
    IOptions<AttachmentPolicyOptions> policyOptions) : IAttachmentService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> HashLocks = new();
    private readonly AttachmentPolicyOptions _policy = policyOptions.Value;

    public Task<AttachmentUploadResult> UploadAsync(
        ClaimsPrincipal principal, AttachmentUploadRequest request, CancellationToken cancellationToken = default)
        => UploadCoreAsync(principal, request, false, cancellationToken);

    internal Task<AttachmentUploadResult> UploadPresenceFileAsync(
        ClaimsPrincipal principal, AttachmentUploadRequest request, CancellationToken cancellationToken)
        => UploadCoreAsync(principal, request, true, cancellationToken);

    private async Task<AttachmentUploadResult> UploadCoreAsync(
        ClaimsPrincipal principal, AttachmentUploadRequest request, bool presenceAuthorized,
        CancellationToken cancellationToken)
    {
        if (!presenceAuthorized && (request.Resource == PermissionResources.Presence ||
            !await permissionChecker.HasPermissionAsync(
                principal, request.Resource, PermissionActions.Edit)))
        {
            return Failure("Anda tidak memiliki permission upload attachment.");
        }
        if (!TryActorId(principal, out var actorId))
        {
            return Failure("Identitas user tidak valid.");
        }
        if (!storage.IsConfigured)
        {
            return Failure("Encrypted attachment storage belum dikonfigurasi.");
        }

        byte[] content;
        try
        {
            var maximumMb = presenceAuthorized && request.Category is ("CheckInPhoto" or "CheckOutPhoto")
                ? AttachmentPolicyOptions.CheckInPhotoMaximumMb
                : await MaximumFileMbAsync(cancellationToken);
            content = await ReadLimitedAsync(request.Content, maximumMb, cancellationToken);
        }
        catch (InvalidDataException exception)
        {
            return Failure(exception.Message);
        }

        string fileName;
        try
        {
            fileName = SanitizeFileName(request.FileName);
        }
        catch (InvalidDataException exception)
        {
            return Failure(exception.Message);
        }
        DetectedAttachmentContent detected;
        try
        {
            detected = AttachmentContentInspector.Detect(fileName, content);
            if (presenceAuthorized && request.Category is ("CheckInPhoto" or "CheckOutPhoto") && detected.MimeType != "image/jpeg")
                return Failure("Foto absensi harus berupa JPEG.");
        }
        catch (InvalidDataException exception)
        {
            return Failure(exception.Message);
        }

        var hash = Convert.ToHexString(SHA256.HashData(content));
        var gate = HashLocks.GetOrAdd(hash, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            var attachmentObject = await db.AttachmentObjects
                .SingleOrDefaultAsync(
                    x => x.Sha256Hash == hash &&
                         x.SizeBytes == content.LongLength &&
                         x.PurgedAt == null,
                    cancellationToken);
            var objectCreated = false;
            if (attachmentObject is null)
            {
                var totalStorage = await db.AttachmentObjects
                    .Where(x => x.PurgedAt == null)
                    .SumAsync(x => (long?)x.SizeBytes, cancellationToken) ?? 0;
                var maximumStorage = await SettingLongAsync(
                    "attachment.max_total_storage_bytes",
                    _policy.MaximumTotalStorageBytes,
                    cancellationToken);
                if (content.LongLength > maximumStorage - totalStorage)
                {
                    return Failure("Batas total storage attachment telah tercapai.");
                }

                var storageKey =
                    $"{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}.bin";
                await storage.WriteAsync(storageKey, content, cancellationToken);
                attachmentObject = new AttachmentObject
                {
                    StorageProvider = storage.ProviderName,
                    StorageKey = storageKey,
                    SizeBytes = content.LongLength,
                    Sha256Hash = hash,
                    DetectedMimeType = detected.MimeType,
                    MalwareScanStatus = MalwareScanStatuses.Pending,
                    EncryptionKeyReference = storage.EncryptionKeyReference
                };
                db.AttachmentObjects.Add(attachmentObject);
                await db.SaveChangesAsync(cancellationToken);
                objectCreated = true;
            }
            else if (!string.Equals(
                         attachmentObject.DetectedMimeType,
                         detected.MimeType,
                         StringComparison.OrdinalIgnoreCase))
            {
                return Failure("File identik memiliki MIME signature yang tidak konsisten.");
            }

            if (objectCreated ||
                attachmentObject.MalwareScanStatus is MalwareScanStatuses.Pending
                    or MalwareScanStatuses.Failed)
            {
                var scan = await malwareScanner.ScanAsync(
                    content, fileName, detected.MimeType, cancellationToken);
                attachmentObject.MalwareScanStatus =
                    MalwareScanStatuses.All.Contains(scan.Status)
                        ? scan.Status
                        : MalwareScanStatuses.Failed;
                attachmentObject.MalwareScannedAt = DateTime.UtcNow;
                attachmentObject.Version++;
            }

            var attachment = new AttachmentEntity
            {
                AttachmentObjectId = attachmentObject.Id,
                OriginalFileName = fileName,
                FileExtension = detected.Extension,
                UploadedBy = actorId
            };
            db.Attachments.Add(attachment);
            db.AttachmentLinks.Add(new AttachmentLink
            {
                AttachmentId = attachment.Id,
                Resource = request.Resource,
                EntityId = request.EntityId,
                FieldDefinitionId = request.FieldDefinitionId,
                Category = Text(request.Category, 50),
                DisplayName = Text(request.DisplayName, 255),
                SortOrder = request.SortOrder,
                IsInternal = request.IsInternal,
                CreatedBy = actorId
            });
            db.AuditLogs.Add(Audit(
                principal,
                "ATTACHMENT_UPLOAD",
                request.Resource,
                request.EntityId.ToString(),
                $"Upload {fileName}; scan={attachmentObject.MalwareScanStatus}."));
            await db.SaveChangesAsync(cancellationToken);

            return new(
                attachmentObject.MalwareScanStatus == MalwareScanStatuses.Clean,
                attachment.Id,
                attachmentObject.MalwareScanStatus,
                attachmentObject.MalwareScanStatus == MalwareScanStatuses.Clean
                    ? null
                    : "File dikarantina sampai malware scan berstatus Clean.");
        }
        finally
        {
            gate.Release();
        }
    }

    internal async Task AbandonPresenceFileAsync(Guid attachmentId, CancellationToken cancellationToken)
    {
        var attachment = await db.Attachments.SingleOrDefaultAsync(x => x.Id == attachmentId, cancellationToken);
        if (attachment is null) return;
        attachment.IsDeleted = true;
        attachment.DeletedAt = DateTime.UtcNow;
        attachment.PurgeEligibleAt = attachment.DeletedAt;
        attachment.Version++;
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<AttachmentDownload?> OpenReadAsync(
        ClaimsPrincipal principal, Guid attachmentId, CancellationToken cancellationToken = default)
        => OpenReadCoreAsync(principal, attachmentId, false, cancellationToken);

    internal Task<AttachmentDownload?> OpenPresenceFileAsync(
        ClaimsPrincipal principal, Guid attachmentId, CancellationToken cancellationToken)
        => OpenReadCoreAsync(principal, attachmentId, true, cancellationToken);

    private async Task<AttachmentDownload?> OpenReadCoreAsync(
        ClaimsPrincipal principal, Guid attachmentId, bool presenceAuthorized, CancellationToken cancellationToken)
    {
        var record = await (
            from attachment in db.Attachments
            join attachmentObject in db.AttachmentObjects
                on attachment.AttachmentObjectId equals attachmentObject.Id
            join link in db.AttachmentLinks
                on attachment.Id equals link.AttachmentId
            where attachment.Id == attachmentId &&
                  !attachment.IsDeleted &&
                  attachmentObject.PurgedAt == null
            select new { attachment, attachmentObject, link })
            .FirstOrDefaultAsync(cancellationToken);
        if (record is null ||
            record.attachmentObject.MalwareScanStatus != MalwareScanStatuses.Clean ||
            (record.link.Resource == PermissionResources.Presence
                ? !presenceAuthorized
                : !await permissionChecker.HasPermissionAsync(principal, record.link.Resource, PermissionActions.View)))
        {
            return null;
        }

        var content = await storage.OpenReadAsync(
            record.attachmentObject.StorageKey, cancellationToken);
        db.AuditLogs.Add(Audit(
            principal,
            "ATTACHMENT_DOWNLOAD",
            record.link.Resource,
            record.link.EntityId.ToString(),
            $"Download attachment {record.attachment.Id}."));
        await db.SaveChangesAsync(cancellationToken);
        return new(
            content,
            record.attachment.OriginalFileName,
            record.attachmentObject.DetectedMimeType,
            record.attachmentObject.SizeBytes);
    }

    public async Task<AttachmentUploadResult> RescanAsync(
        ClaimsPrincipal principal, Guid attachmentId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!TryActorId(principal, out var actorId) ||
            !await db.Users.AsNoTracking().AnyAsync(x => x.Id == actorId && x.IsBuiltinAdmin &&
                !x.IsDeleted && x.Status == UserStatuses.Active, cancellationToken))
            return Failure("Hanya administrator aktif yang dapat mencoba ulang pemindaian.");
        var record = await (from attachment in db.Attachments
            join attachmentObject in db.AttachmentObjects on attachment.AttachmentObjectId equals attachmentObject.Id
            join link in db.AttachmentLinks on attachment.Id equals link.AttachmentId
            where attachment.Id == attachmentId && !attachment.IsDeleted && attachmentObject.PurgedAt == null
            select new { attachment, attachmentObject, link }).FirstOrDefaultAsync(cancellationToken);
        if (record is null || record.attachment.Version != expectedVersion)
            return Failure("Attachment tidak tersedia atau version sudah berubah. Muat ulang halaman.");
        if (record.link.Resource == PermissionResources.Presence ||
            !await permissionChecker.HasPermissionAsync(principal, record.link.Resource, PermissionActions.Edit))
            return Failure("Permission edit diperlukan untuk pemindaian ulang.");
        var gate = HashLocks.GetOrAdd(record.attachmentObject.Sha256Hash, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            await db.Entry(record.attachment).ReloadAsync(cancellationToken);
            await db.Entry(record.attachmentObject).ReloadAsync(cancellationToken);
            if (record.attachment.IsDeleted || record.attachment.Version != expectedVersion ||
                record.attachmentObject.PurgedAt is not null)
                return Failure("Attachment sudah berubah. Muat ulang halaman.");
            if (record.attachmentObject.MalwareScanStatus is not (MalwareScanStatuses.Failed or MalwareScanStatuses.Pending))
                return Failure("Pemindaian ulang hanya tersedia untuk file yang menunggu atau gagal dipindai.");
            await using var content = await storage.OpenReadAsync(record.attachmentObject.StorageKey, cancellationToken);
            var bytes = await ReadLimitedAsync(content, AttachmentPolicyOptions.MaximumConfigurableFileMb, cancellationToken);
            var scan = await malwareScanner.ScanAsync(bytes, record.attachment.OriginalFileName,
                record.attachmentObject.DetectedMimeType, cancellationToken);
            record.attachmentObject.MalwareScanStatus = MalwareScanStatuses.All.Contains(scan.Status)
                ? scan.Status : MalwareScanStatuses.Failed;
            record.attachmentObject.MalwareScannedAt = DateTime.UtcNow;
            record.attachmentObject.Version++;
            record.attachment.Version++;
            db.AuditLogs.Add(Audit(principal, "ATTACHMENT_RESCAN", record.link.Resource, record.link.EntityId.ToString(),
                $"Rescan attachment {attachmentId}; scan={record.attachmentObject.MalwareScanStatus}."));
            await db.SaveChangesAsync(cancellationToken);
            var clean = record.attachmentObject.MalwareScanStatus == MalwareScanStatuses.Clean;
            return new(clean, attachmentId, record.attachmentObject.MalwareScanStatus, clean ? null :
                record.attachmentObject.MalwareScanStatus == MalwareScanStatuses.Infected
                    ? "Antivirus mendeteksi file berbahaya. File tetap dikarantina."
                    : "Pemindaian gagal. Periksa layanan antivirus lalu coba lagi. File tetap dikarantina.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure("Attachment sudah berubah. Muat ulang halaman.");
        }
        catch (Exception exception) when (exception is IOException or CryptographicException)
        {
            return Failure("File belum dapat dibaca dari penyimpanan. Minta administrator memeriksa layanan penyimpanan lalu coba lagi.");
        }
        finally { gate.Release(); }
    }

    public async Task<bool> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid attachmentId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var record = await (
            from attachment in db.Attachments
            join link in db.AttachmentLinks
                on attachment.Id equals link.AttachmentId
            where attachment.Id == attachmentId && !attachment.IsDeleted
            select new { attachment, link })
            .FirstOrDefaultAsync(cancellationToken);
        if (record is null ||
            record.attachment.Version != expectedVersion ||
            !TryActorId(principal, out var actorId) ||
            record.link.Resource == PermissionResources.Presence ||
            !await permissionChecker.HasPermissionAsync(
                principal, record.link.Resource, PermissionActions.Delete))
        {
            return false;
        }

        record.attachment.IsDeleted = true;
        record.attachment.DeletedAt = DateTime.UtcNow;
        record.attachment.DeletedBy = actorId;
        var retentionDays = await SettingLongAsync(
            "attachment.purge_retention_days",
            _policy.PurgeRetentionDays,
            cancellationToken);
        record.attachment.PurgeEligibleAt = DateTime.UtcNow.AddDays(
            Math.Clamp(retentionDays, 1, 3650));
        record.attachment.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "ATTACHMENT_DELETE",
            record.link.Resource,
            record.link.EntityId.ToString(),
            $"Soft delete attachment {record.attachment.Id}."));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> MaximumFileMbAsync(CancellationToken cancellationToken = default)
    {
        var value = await SettingLongAsync(AttachmentPolicyOptions.MaximumFileMbKey,
            AttachmentPolicyOptions.DefaultMaximumFileMb, cancellationToken);
        return value is >= 1 and <= AttachmentPolicyOptions.MaximumConfigurableFileMb
            ? (int)value : AttachmentPolicyOptions.DefaultMaximumFileMb;
    }

    private static async Task<byte[]> ReadLimitedAsync(
        Stream source,
        int maximumMb,
        CancellationToken cancellationToken)
    {
        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var read = await source.ReadAsync(chunk, cancellationToken);
            if (read == 0)
            {
                break;
            }
            if (buffer.Length + read > (long)maximumMb * AttachmentPolicyOptions.BytesPerMb)
            {
                throw new InvalidDataException($"Ukuran attachment maksimum {maximumMb} MB.");
            }
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }
        if (buffer.Length == 0)
        {
            throw new InvalidDataException("Attachment kosong tidak diperbolehkan.");
        }
        return buffer.ToArray();
    }

    private static string SanitizeFileName(string fileName)
    {
        var safeName = Path.GetFileName(fileName ?? string.Empty).Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            safeName = safeName.Replace(invalid, '_');
        }
        if (string.IsNullOrWhiteSpace(safeName) || safeName.Length > 255)
        {
            throw new InvalidDataException("Nama file attachment tidak valid.");
        }
        return safeName;
    }

    private static string? Text(string? value, int maxLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }
        return normalized.Length <= maxLength
            ? normalized
            : normalized[..maxLength];
    }

    private static bool TryActorId(
        ClaimsPrincipal principal,
        out Guid actorId) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out actorId);

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        string resource,
        string entityId,
        string summary) => new()
    {
        ActorUserId = TryActorId(principal, out var actorId) ? actorId : null,
        ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "System",
        Action = action,
        Resource = resource,
        EntityId = entityId,
        Summary = summary
    };

    private static AttachmentUploadResult Failure(string error) =>
        new(false, null, MalwareScanStatuses.Failed, error);

    private async Task<long> SettingLongAsync(
        string key,
        long fallback,
        CancellationToken cancellationToken)
    {
        var value = await db.SystemSettings
            .Where(x => x.SettingKey == key)
            .Select(x => x.Value)
            .SingleOrDefaultAsync(cancellationToken);
        return long.TryParse(value, out var parsed) && parsed > 0
            ? parsed
            : fallback;
    }
}
