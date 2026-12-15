namespace SOPDB.Integration;

public sealed class WebhookDeliveryOptions
{
    public const string SectionName = "IntegrationApi:WebhookWorker";

    public bool Enabled { get; set; }
    public int PollIntervalSeconds { get; set; } = 15;
    public int BatchSize { get; set; } = 20;
    public int MaxAttempts { get; set; } = 5;
    public int InitialRetrySeconds { get; set; } = 60;
    public int MaxRetrySeconds { get; set; } = 3600;
    public int DeliveryTimeoutSeconds { get; set; } = 10;
    public string UserAgent { get; set; } = "SOP-ERP-Webhook/1.0";

    public int EffectivePollIntervalSeconds => Math.Clamp(
        PollIntervalSeconds,
        1,
        300);

    public int EffectiveBatchSize => Math.Clamp(BatchSize, 1, 100);

    public int EffectiveMaxAttempts => Math.Clamp(MaxAttempts, 1, 20);

    public int EffectiveInitialRetrySeconds => Math.Clamp(
        InitialRetrySeconds,
        1,
        86_400);

    public int EffectiveMaxRetrySeconds => Math.Clamp(
        MaxRetrySeconds,
        EffectiveInitialRetrySeconds,
        86_400);

    public int EffectiveDeliveryTimeoutSeconds => Math.Clamp(
        DeliveryTimeoutSeconds,
        1,
        120);
}
