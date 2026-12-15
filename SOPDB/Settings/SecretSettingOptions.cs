namespace SOPDB.Settings;

public sealed class SecretSettingOptions
{
    public const string SectionName = "SettingSecrets";

    public string? MasterKeyBase64 { get; set; }
    public string KeyReference { get; set; } = "settings:v1";
}
