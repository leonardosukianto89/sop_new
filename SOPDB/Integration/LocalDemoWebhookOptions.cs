namespace SOPDB.Integration;

public sealed class LocalDemoWebhookOptions
{
    public const string SectionName = "IntegrationApi:LocalDemo";
    public bool Enabled { get; set; }
    public bool AllowExternalDelivery { get; set; }
}
