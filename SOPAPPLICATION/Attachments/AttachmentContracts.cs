using System.Security.Claims;

namespace SOPAPPLICATION.Attachments;

public sealed record AttachmentUploadRequest(
    Stream Content,
    string FileName,
    string? DeclaredContentType,
    string Resource,
    Guid EntityId,
    Guid? FieldDefinitionId = null,
    string? Category = null,
    string? DisplayName = null,
    int SortOrder = 0,
    bool IsInternal = true);

public sealed record AttachmentUploadResult(
    bool Succeeded,
    Guid? AttachmentId,
    string ScanStatus,
    string? Error);

public sealed record AttachmentDownload(
    Stream Content,
    string FileName,
    string ContentType,
    long SizeBytes);

public interface IAttachmentService
{
    Task<AttachmentUploadResult> UploadAsync(
        ClaimsPrincipal principal,
        AttachmentUploadRequest request,
        CancellationToken cancellationToken = default);

    Task<AttachmentDownload?> OpenReadAsync(
        ClaimsPrincipal principal,
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    Task<bool> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid attachmentId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<AttachmentUploadResult> RescanAsync(
        ClaimsPrincipal principal,
        Guid attachmentId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

public sealed record MalwareScanResult(string Status, string? Detail = null);

public interface IMalwareScanner
{
    bool IsConfigured { get; }

    Task<MalwareScanResult> ScanAsync(
        ReadOnlyMemory<byte> content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default);
}

public interface IAttachmentObjectStorage
{
    string ProviderName { get; }
    string? EncryptionKeyReference { get; }
    bool IsConfigured { get; }

    Task WriteAsync(
        string storageKey,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default);
}
