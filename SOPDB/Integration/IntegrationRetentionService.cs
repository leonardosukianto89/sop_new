using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;

namespace SOPDB.Integration;

public sealed class IntegrationRetentionService(
    ApplicationDbContext db,
    IOptions<IntegrationRetentionOptions> options) :
    IIntegrationRetentionService
{
    private IntegrationRetentionOptions Options => options.Value;

    public async Task<IntegrationRetentionResult> ProcessAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            utcNow = utcNow.ToUniversalTime();
        }

        var idempotencyCutoff = utcNow.AddDays(
            -Options.EffectiveIdempotencyRetentionDays);
        var integrationLogCutoff = utcNow.AddDays(
            -Options.EffectiveIntegrationLogRetentionDays);
        var batchSize = Options.EffectiveBatchSize;

        var expiredKeys = await db.IdempotencyKeys
            .Where(x =>
                x.ExpiresAt <= utcNow &&
                x.LastSeenAt < idempotencyCutoff)
            .OrderBy(x => x.ExpiresAt)
            .ThenBy(x => x.LastSeenAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
        if (expiredKeys.Count > 0)
        {
            db.IdempotencyKeys.RemoveRange(expiredKeys);
        }

        var oldLogs = await db.IntegrationLogs
            .Where(x => x.CreatedAt < integrationLogCutoff)
            .OrderBy(x => x.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
        if (oldLogs.Count > 0)
        {
            db.IntegrationLogs.RemoveRange(oldLogs);
        }

        if (expiredKeys.Count > 0 || oldLogs.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new IntegrationRetentionResult(
            expiredKeys.Count,
            oldLogs.Count,
            idempotencyCutoff,
            integrationLogCutoff);
    }
}
