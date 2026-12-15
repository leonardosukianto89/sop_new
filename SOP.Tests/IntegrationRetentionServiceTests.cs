using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities.Integration;

namespace SOP.Tests;

public sealed class IntegrationRetentionServiceTests
{
    [Fact]
    public async Task Process_deletes_expired_idempotency_keys_and_old_logs_only()
    {
        await using var db = CreateDatabase();
        var now = new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);
        db.IdempotencyKeys.AddRange(
            Key("expired-old", now.AddDays(-10), now.AddDays(-9)),
            Key("expired-recent", now.AddDays(-1), now.AddHours(-2)),
            Key("unexpired-old", now.AddDays(2), now.AddDays(-10)));
        db.IntegrationLogs.AddRange(
            Log("old-log", now.AddDays(-91)),
            Log("new-log", now.AddDays(-10)));
        await db.SaveChangesAsync();

        var service = Service(
            db,
            new IntegrationRetentionOptions
            {
                IdempotencyRetentionDays = 7,
                IntegrationLogRetentionDays = 90,
                BatchSize = 10
            });

        var result = await service.ProcessAsync(now);

        Assert.Equal(1, result.IdempotencyKeysDeleted);
        Assert.Equal(1, result.IntegrationLogsDeleted);
        Assert.False(await db.IdempotencyKeys.AnyAsync(x => x.Key == "expired-old"));
        Assert.True(await db.IdempotencyKeys.AnyAsync(x => x.Key == "expired-recent"));
        Assert.True(await db.IdempotencyKeys.AnyAsync(x => x.Key == "unexpired-old"));
        Assert.False(await db.IntegrationLogs.AnyAsync(x => x.CorrelationId == "old-log"));
        Assert.True(await db.IntegrationLogs.AnyAsync(x => x.CorrelationId == "new-log"));
    }

    [Fact]
    public async Task Process_honors_batch_size_per_table()
    {
        await using var db = CreateDatabase();
        var now = new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);
        for (var index = 0; index < 3; index++)
        {
            db.IdempotencyKeys.Add(Key(
                $"expired-{index}",
                now.AddDays(-10 - index),
                now.AddDays(-9 - index)));
            db.IntegrationLogs.Add(Log(
                $"old-log-{index}",
                now.AddDays(-100 - index)));
        }
        await db.SaveChangesAsync();

        var service = Service(
            db,
            new IntegrationRetentionOptions
            {
                IdempotencyRetentionDays = 7,
                IntegrationLogRetentionDays = 90,
                BatchSize = 2
            });

        var result = await service.ProcessAsync(now);

        Assert.Equal(2, result.IdempotencyKeysDeleted);
        Assert.Equal(2, result.IntegrationLogsDeleted);
        Assert.Equal(1, await db.IdempotencyKeys.CountAsync());
        Assert.Equal(1, await db.IntegrationLogs.CountAsync());
    }

    [Fact]
    public async Task Process_converts_local_time_to_utc()
    {
        await using var db = CreateDatabase();
        var utcNow = new DateTime(2026, 7, 29, 12, 0, 0, DateTimeKind.Utc);
        db.IdempotencyKeys.Add(Key(
            "expired-old",
            utcNow.AddDays(-10),
            utcNow.AddDays(-9)));
        await db.SaveChangesAsync();
        var service = Service(
            db,
            new IntegrationRetentionOptions
            {
                IdempotencyRetentionDays = 7,
                IntegrationLogRetentionDays = 90
            });

        var result = await service.ProcessAsync(utcNow.ToLocalTime());

        Assert.Equal(1, result.IdempotencyKeysDeleted);
        Assert.Empty(await db.IdempotencyKeys.ToListAsync());
    }

    private static IntegrationRetentionService Service(
        ApplicationDbContext db,
        IntegrationRetentionOptions options) =>
        new(db, Options.Create(options));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static IdempotencyKey Key(
        string key,
        DateTime expiresAt,
        DateTime lastSeenAt) =>
        new()
        {
            OwnerType = IntegrationOwnerTypes.ApiClient,
            OwnerId = "client-1",
            Key = key,
            Method = "POST",
            RequestPath = "/api/v1/transactions/general-journals",
            RequestHash = key,
            Status = IdempotencyKeyStatuses.Completed,
            ExpiresAt = expiresAt,
            LastSeenAt = lastSeenAt,
            CreatedAt = lastSeenAt,
            CompletedAt = lastSeenAt
        };

    private static IntegrationLog Log(
        string correlationId,
        DateTime createdAt) =>
        new()
        {
            Direction = IntegrationLogDirections.Inbound,
            Method = "POST",
            Path = "/api/v1/transactions/general-journals",
            CorrelationId = correlationId,
            RequestHeadersMaskedJson = "{}",
            DurationMs = 10,
            CreatedAt = createdAt
        };
}
