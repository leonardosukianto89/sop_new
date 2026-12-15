namespace SOPDB.Integration;

public sealed class IntegrationRetentionOptions
{
    public const string SectionName = "IntegrationApi:Retention";

    public bool Enabled { get; set; }
    public int PollIntervalMinutes { get; set; } = 60;
    public int IdempotencyRetentionDays { get; set; } = 7;
    public int IntegrationLogRetentionDays { get; set; } = 90;
    public int BatchSize { get; set; } = 500;

    public int EffectivePollIntervalMinutes => Math.Clamp(
        PollIntervalMinutes,
        1,
        1_440);

    public int EffectiveIdempotencyRetentionDays => Math.Clamp(
        IdempotencyRetentionDays,
        1,
        365);

    public int EffectiveIntegrationLogRetentionDays => Math.Clamp(
        IntegrationLogRetentionDays,
        1,
        3_650);

    public int EffectiveBatchSize => Math.Clamp(BatchSize, 1, 5_000);
}
