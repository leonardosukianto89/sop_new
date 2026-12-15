using System.Text;

namespace SOPDB.Attachments;

internal sealed record DetectedAttachmentContent(
    string Extension,
    string MimeType);

internal static class AttachmentContentInspector
{
    private static readonly HashSet<string> ZipExtensions = new(
        StringComparer.OrdinalIgnoreCase)
        { ".zip", ".docx", ".xlsx", ".pptx" };

    public static DetectedAttachmentContent Detect(
        string fileName,
        ReadOnlySpan<byte> content)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var mime = extension switch
        {
            ".pdf" when StartsWith(content, "%PDF-"u8) => "application/pdf",
            ".png" when StartsWith(content, [0x89, 0x50, 0x4E, 0x47]) => "image/png",
            ".jpg" or ".jpeg" when StartsWith(content, [0xFF, 0xD8, 0xFF]) => "image/jpeg",
            ".gif" when StartsWith(content, "GIF8"u8) => "image/gif",
            ".webp" when content.Length >= 12 &&
                         StartsWith(content, "RIFF"u8) &&
                         content.Slice(8, 4).SequenceEqual("WEBP"u8) => "image/webp",
            _ when ZipExtensions.Contains(extension) &&
                   StartsWith(content, [0x50, 0x4B, 0x03, 0x04]) =>
                extension == ".zip"
                    ? "application/zip"
                    : "application/vnd.openxmlformats-officedocument",
            ".doc" or ".xls" or ".ppt"
                when StartsWith(
                    content,
                    [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]) =>
                "application/x-ole-storage",
            ".txt" when IsText(content) => "text/plain",
            ".csv" when IsText(content) => "text/csv",
            _ => throw new InvalidDataException(
                "Extension atau signature file tidak termasuk whitelist.")
        };

        return new(extension.TrimStart('.'), mime);
    }

    private static bool StartsWith(
        ReadOnlySpan<byte> content,
        ReadOnlySpan<byte> signature) =>
        content.Length >= signature.Length &&
        content[..signature.Length].SequenceEqual(signature);

    private static bool IsText(ReadOnlySpan<byte> content)
    {
        if (content.Contains((byte)0))
        {
            return false;
        }

        try
        {
            _ = new UTF8Encoding(false, true).GetString(content);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
