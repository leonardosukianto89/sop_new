using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOP.Services;
using SOPDB.Attachments;
using SOPDB.Security;

namespace SOP.Pages.RecordActions;

[Authorize]
public sealed class AttachmentModel(TransactionAttachments records, AttachmentService storage) : PageModel
{
    public async Task<IActionResult> OnPostUploadAsync(string kind, Guid recordId, IFormFile? upload, CancellationToken token)
    {
        var target = await records.FindVisibleAsync(User, kind, recordId, token);
        if (target is null) return NotFound();
        if (!await records.CanChangeAsync(User, target, recordId, PermissionActions.Edit, token)) return Forbid();

        if (upload is null || upload.Length == 0)
            return Back(target, recordId, false, "Pilih file yang akan diunggah.");
        var maximumMb = await storage.MaximumFileMbAsync(token);
        if (upload.Length > (long)maximumMb * AttachmentPolicyOptions.BytesPerMb)
            return Back(target, recordId, false, $"Ukuran attachment maksimum {maximumMb} MB.");

        await using var stream = upload.OpenReadStream();
        var result = await storage.UploadAsync(User, new(stream, upload.FileName,
            upload.ContentType, target.Resource, recordId, Category: "Transaction"), token);
        return Back(target, recordId, result.Succeeded, result.Succeeded ? "Attachment berhasil diunggah." :
            result.Error ?? "Attachment gagal diunggah.");
    }

    public async Task<IActionResult> OnGetDownloadAsync(string kind, Guid recordId, Guid attachmentId, CancellationToken token)
    {
        var target = await records.FindVisibleAsync(User, kind, recordId, token);
        if (target is null || !await records.HasLinkAsync(target, recordId, attachmentId, token)) return NotFound();
        var file = await storage.OpenReadAsync(User, attachmentId, token);
        if (file is null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string kind, Guid recordId, Guid attachmentId, long version,
        CancellationToken token)
    {
        var target = await records.FindVisibleAsync(User, kind, recordId, token);
        if (target is null || !await records.HasLinkAsync(target, recordId, attachmentId, token)) return NotFound();
        if (!await records.CanChangeAsync(User, target, recordId, PermissionActions.Delete, token)) return Forbid();
        var deleted = await storage.SoftDeleteAsync(User, attachmentId, version, token);
        return Back(target, recordId, deleted, deleted ? "Attachment dihapus." :
            "Attachment tidak dapat dihapus atau sudah berubah. Muat ulang halaman.");
    }

    private IActionResult Back(TransactionAttachments.Target target, Guid recordId, bool success, string message)
    {
        TempData[success ? "Success" : "Error"] = message;
        var route = new Microsoft.AspNetCore.Routing.RouteValueDictionary(target.Route(recordId)
            .ToDictionary(pair => pair.Key, pair => (object?)pair.Value));
        if (target.Page == "/Standalone/Overview") route["kind"] = "issue";
        return RedirectToPage(target.Page, pageHandler: null, routeValues: route, fragment: "attachment");
    }
}
