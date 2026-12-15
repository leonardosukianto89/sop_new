using System.Collections.Concurrent;

namespace SOPDB.Integration;

public sealed record IntegrationApiRateLimitResult(
    bool Allowed,
    int Limit,
    int Remaining,
    int RetryAfterSeconds,
    DateTimeOffset ResetAtUtc)
{
    public static IntegrationApiRateLimitResult Allow(
        int limit,
        int remaining,
        DateTimeOffset resetAtUtc) =>
        new(true, limit, remaining, 0, resetAtUtc);

    public static IntegrationApiRateLimitResult Reject(
        int limit,
        DateTimeOffset now,
        DateTimeOffset resetAtUtc)
    {
        var retryAfter = Math.Max(
            1,
            (int)Math.Ceiling((resetAtUtc - now).TotalSeconds));
        return new(false, limit, 0, retryAfter, resetAtUtc);
    }
}

public sealed class IntegrationApiRateLimiter
{
    private readonly ConcurrentDictionary<Guid, WindowCounter> _windows = new();

    public IntegrationApiRateLimitResult Check(
        Guid apiClientId,
        int rateLimitPerMinute,
        DateTimeOffset? nowOverride = null)
    {
        var limit = Math.Max(1, rateLimitPerMinute);
        var now = nowOverride ?? DateTimeOffset.UtcNow;
        var windowStart = new DateTimeOffset(
            now.Year,
            now.Month,
            now.Day,
            now.Hour,
            now.Minute,
            0,
            TimeSpan.Zero);
        var resetAt = windowStart.AddMinutes(1);
        var counter = _windows.GetOrAdd(
            apiClientId,
            _ => new WindowCounter(windowStart));

        lock (counter.Gate)
        {
            if (counter.WindowStartUtc != windowStart)
            {
                counter.WindowStartUtc = windowStart;
                counter.Count = 0;
            }

            if (counter.Count >= limit)
            {
                return IntegrationApiRateLimitResult.Reject(
                    limit,
                    now,
                    resetAt);
            }

            counter.Count++;
            return IntegrationApiRateLimitResult.Allow(
                limit,
                limit - counter.Count,
                resetAt);
        }
    }

    private sealed class WindowCounter(DateTimeOffset windowStartUtc)
    {
        public object Gate { get; } = new();
        public DateTimeOffset WindowStartUtc { get; set; } = windowStartUtc;
        public int Count { get; set; }
    }
}
