namespace SOPDB.Attachments;

public sealed class AttachmentPolicyOptions
{
    public const string SectionName = "Attachment";
    public const string MaximumFileMbKey = "attachment.max_file_size_mb";
    public const int DefaultMaximumFileMb = 2;
    public const int MaximumConfigurableFileMb = 25;
    public const int BytesPerMb = 1024 * 1024;
    public const long FixedMaximumFileBytes = (long)MaximumConfigurableFileMb * BytesPerMb;
    public const int CheckInPhotoMaximumMb = 5;

    public static bool ValidMaximumFileMb(string? value) =>
        int.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var size) && size is >= 1 and <= MaximumConfigurableFileMb;

    public long MaximumTotalStorageBytes { get; set; } = 10L * 1024 * 1024 * 1024;
    public int PurgeRetentionDays { get; set; } = 30;
}

public sealed class AttachmentStorageOptions
{
    public const string SectionName = "Attachment:Storage";

    public string RootPath { get; set; } = "App_Data/attachments";
    public string? EncryptionKeyBase64 { get; set; }
    public string EncryptionKeyReference { get; set; } = "local:v1";
}

public sealed class MalwareScannerOptions
{
    public const string SectionName = "Attachment:MalwareScanner";

    public string? Endpoint { get; set; }
    public string? HealthEndpoint { get; set; }
    public string? ApiKey { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
}
