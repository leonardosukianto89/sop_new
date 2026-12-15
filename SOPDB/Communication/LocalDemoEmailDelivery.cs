using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Communication;

namespace SOPDB.Communication;

public sealed class LocalDemoEmailOptions
{
    public const string SectionName = "DemoEmail";
    public bool Enabled { get; set; }
    public string StorageRoot { get; set; } = "";
    public int RetentionDays { get; set; } = 7;
    public int MaxMessages { get; set; } = 1000;
}

public sealed record DemoEmailSummary(Guid Id, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, string Recipient, string Subject, bool Expired);
public sealed record DemoEmailPreview(DemoEmailSummary Summary, string? TextBody);

/// <summary>Explicitly enabled local capture. Nothing is sent over SMTP.</summary>
public sealed class LocalDemoEmailDelivery(
    IOptions<LocalDemoEmailOptions> options,
    IDataProtectionProvider protection,
    IHostEnvironment environment,
    TimeProvider clock) : IEmailDelivery
{
    private readonly LocalDemoEmailOptions settings = options.Value;
    private readonly IDataProtector protector = protection.CreateProtector("SOP.LocalDemoEmail.v1");
    private readonly SemaphoreSlim gate = new(1, 1);
    public string Channel => "local-demo";
    public bool IsConfigured => TryRoot(out _);

    private bool TryRoot(out string root)
    {
        root = "";
        if (!settings.Enabled || settings.RetentionDays is < 1 or > 30 || settings.MaxMessages is < 1 or > 10000 ||
            !Path.IsPathFullyQualified(settings.StorageRoot)) return false;
        try
        {
            root = Path.GetFullPath(settings.StorageRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var content = Path.GetFullPath(environment.ContentRootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (root == Path.GetPathRoot(root)?.TrimEnd(Path.DirectorySeparatorChar) ||
                root.Equals(content, comparison) || root.StartsWith(content + Path.DirectorySeparatorChar, comparison)) return false;
            var directory = new DirectoryInfo(root);
            for (var current = directory; current is not null; current = current.Parent)
                if (current.Exists && current.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
            return true;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException) { return false; }
    }

    public async Task<EmailDeliveryResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (!TryRoot(out var root)) return new(false, "DEMO_EMAIL_NOT_CONFIGURED", Channel);
        if (message.Subject.Length > 300 || message.TextBody.Length > 65536 || (message.HtmlBody?.Length ?? 0) > 65536)
            return new(false, "DEMO_EMAIL_TOO_LARGE", Channel);
        try { if (new MailAddress(message.Recipient).Address != message.Recipient) return new(false, "EMAIL_ADDRESS_INVALID", Channel); }
        catch (FormatException) { return new(false, "EMAIL_ADDRESS_INVALID", Channel); }
        await gate.WaitAsync(cancellationToken);
        string? temporary = null;
        try
        {
            Directory.CreateDirectory(root);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            if (Directory.EnumerateFiles(root, "*.mail").Take(settings.MaxMessages).Count() >= settings.MaxMessages)
                return new(false, "DEMO_EMAIL_INBOX_FULL", Channel);
            var now = clock.GetUtcNow();
            var envelope = new Envelope(Guid.NewGuid(), now, now.AddDays(settings.RetentionDays), message with { HtmlBody = null });
            var plaintext = JsonSerializer.SerializeToUtf8Bytes(envelope);
            if (plaintext.Length > 131072) return new(false, "DEMO_EMAIL_TOO_LARGE", Channel);
            var ciphertext = protector.Protect(plaintext);
            temporary = Path.Combine(root, envelope.Id.ToString("N") + ".tmp");
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await stream.WriteAsync(ciphertext, cancellationToken);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(temporary, Path.Combine(root, envelope.Id.ToString("N") + ".mail"));
            return new(true, Channel: Channel);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        { return new(false, "DEMO_EMAIL_CAPTURE_FAILED", Channel); }
        finally
        {
            try { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { gate.Release(); }
        }
    }

    public async Task<bool> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        if (!TryRoot(out var root)) return false;
        string? path = null;
        try
        {
            Directory.CreateDirectory(root);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            path = Path.Combine(root, Guid.NewGuid().ToString("N") + ".health");
            var bytes = protector.Protect(Encoding.UTF8.GetBytes("SOP demo email health"));
            await File.WriteAllBytesAsync(path, bytes, cancellationToken);
            if (Encoding.UTF8.GetString(protector.Unprotect(await File.ReadAllBytesAsync(path, cancellationToken))) != "SOP demo email health" ||
                Directory.EnumerateFiles(root, "*.mail").Take(settings.MaxMessages).Count() >= settings.MaxMessages) return false;
            foreach (var file in Directory.EnumerateFiles(root, "*.mail").Take(settings.MaxMessages))
                if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var id) || await ReadAsync(root, id, cancellationToken) is null) return false;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException) { return false; }
        finally
        {
            try { if (path is not null && File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public async Task<IReadOnlyList<DemoEmailSummary>> ListAsync(CancellationToken token = default)
    {
        if (!TryRoot(out var root) || !Directory.Exists(root)) return [];
        var items = new List<DemoEmailSummary>();
        foreach (var file in Directory.EnumerateFiles(root, "*.mail").OrderByDescending(File.GetCreationTimeUtc).Take(settings.MaxMessages))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var id)) continue;
            var item = await ReadAsync(root, id, token);
            if (item is not null) items.Add(Summary(item));
        }
        return items.OrderByDescending(x => x.CapturedAt).ToArray();
    }

    public async Task<DemoEmailPreview?> PreviewAsync(Guid id, CancellationToken token = default)
    {
        if (!TryRoot(out var root)) return null;
        var item = await ReadAsync(root, id, token);
        if (item is null) return null;
        var summary = Summary(item);
        return new(summary, summary.Expired ? null : item.Message.TextBody);
    }

    public async Task<int> RemoveExpiredAsync(CancellationToken token = default)
    {
        if (!TryRoot(out var root) || !Directory.Exists(root)) return 0;
        await gate.WaitAsync(token);
        try
        {
            var count = 0;
            foreach (var item in await ListAsync(token)) if (item.Expired)
            { File.Delete(Path.Combine(root, item.Id.ToString("N") + ".mail")); count++; }
            return count;
        }
        finally { gate.Release(); }
    }

    private DemoEmailSummary Summary(Envelope item) => new(item.Id, item.CapturedAt, item.ExpiresAt, item.Message.Recipient, item.Message.Subject, item.ExpiresAt <= clock.GetUtcNow());
    private async Task<Envelope?> ReadAsync(string root, Guid id, CancellationToken token)
    {
        var path = Path.Combine(root, id.ToString("N") + ".mail");
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 200000 || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) return null;
            var item = JsonSerializer.Deserialize<Envelope>(protector.Unprotect(await File.ReadAllBytesAsync(path, token)));
            return item?.Id == id ? item : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException or JsonException) { return null; }
    }
    private sealed record Envelope(Guid Id, DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, EmailMessage Message);
}
