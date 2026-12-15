namespace SOPDB.Security;

public sealed class GoogleSsoOptions
{
    public const string SectionName = "Authentication:Google";
    public const string Scheme = "Google";

    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);
}
