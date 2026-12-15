namespace SOPAPPLICATION.Integration;

public sealed record IntegrationRetentionResult(
    int IdempotencyKeysDeleted,
    int IntegrationLogsDeleted,
    DateTime IdempotencyCutoffUtc,
    DateTime IntegrationLogCutoffUtc)
{
    public int TotalDeleted => IdempotencyKeysDeleted + IntegrationLogsDeleted;
}

public interface IIntegrationRetentionService
{
    Task<IntegrationRetentionResult> ProcessAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}
