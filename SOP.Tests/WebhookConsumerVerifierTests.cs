using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SOPAPPLICATION.Integration;

namespace SOP.Tests;

public sealed class WebhookConsumerVerifierTests
{
    [Fact]
    public void Verify_accepts_valid_signature_and_rejects_event_replay()
    {
        var store = new InMemoryWebhookConsumerReplayStore();
        var now = DateTimeOffset.UtcNow;
        var command = Command(now);

        var accepted = WebhookConsumerVerifier.Verify(command, store);
        var replay = WebhookConsumerVerifier.Verify(command, store);

        Assert.True(accepted.Succeeded, accepted.ErrorMessage);
        Assert.False(replay.Succeeded);
        Assert.Equal("webhook_event_replayed", replay.ErrorCode);
    }

    [Fact]
    public void Verify_rejects_stale_timestamp_before_remembering_event()
    {
        var store = new InMemoryWebhookConsumerReplayStore();
        var now = DateTimeOffset.UtcNow;
        var staleCommand = Command(now.AddMinutes(-10), receivedAt: now);
        var freshCommand = Command(now, receivedAt: now);

        var stale = WebhookConsumerVerifier.Verify(staleCommand, store);
        var fresh = WebhookConsumerVerifier.Verify(freshCommand, store);

        Assert.False(stale.Succeeded);
        Assert.Equal("webhook_timestamp_out_of_window", stale.ErrorCode);
        Assert.True(fresh.Succeeded, fresh.ErrorMessage);
    }

    [Fact]
    public void Verify_rejects_mismatched_signature()
    {
        var store = new InMemoryWebhookConsumerReplayStore();
        var now = DateTimeOffset.UtcNow;
        var command = Command(now) with
        {
            SignatureHeader = "v1=" + new string('0', 64)
        };

        var result = WebhookConsumerVerifier.Verify(command, store);

        Assert.False(result.Succeeded);
        Assert.Equal("webhook_signature_mismatch", result.ErrorCode);
    }

    private static WebhookConsumerVerificationCommand Command(
        DateTimeOffset eventTimestamp,
        DateTimeOffset? receivedAt = null)
    {
        const string secret = "DemoWebhookSecret01!";
        const string eventId = "demo-event-0001";
        const string body = """{"eventId":"demo-event-0001","payload":{"number":"GL00001"}}""";
        var timestamp = eventTimestamp
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);
        return new WebhookConsumerVerificationCommand(
            secret,
            eventId,
            timestamp,
            "v1=" + HmacSha256Hex(secret, $"{timestamp}.{eventId}.{body}"),
            body,
            receivedAt ?? eventTimestamp);
    }

    private static string HmacSha256Hex(string secret, string value)
    {
        var secretBytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            return Convert.ToHexString(
                    HMACSHA256.HashData(
                        secretBytes,
                        Encoding.UTF8.GetBytes(value)))
                .ToLowerInvariant();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secretBytes);
        }
    }
}
