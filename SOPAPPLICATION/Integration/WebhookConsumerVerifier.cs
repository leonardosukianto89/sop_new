using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SOPAPPLICATION.Integration;

public sealed record WebhookConsumerVerificationCommand(
    string SigningSecret,
    string EventId,
    string Timestamp,
    string SignatureHeader,
    string RequestBody,
    DateTimeOffset ReceivedAt,
    TimeSpan? AllowedClockSkew = null);

public sealed record WebhookConsumerVerificationResult(
    bool Succeeded,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public static WebhookConsumerVerificationResult Success() => new(true);

    public static WebhookConsumerVerificationResult Failure(
        string errorCode,
        string errorMessage) =>
        new(false, errorCode, errorMessage);
}

public interface IWebhookConsumerReplayStore
{
    bool TryRemember(string eventId, DateTimeOffset expiresAt);
}

public sealed class InMemoryWebhookConsumerReplayStore :
    IWebhookConsumerReplayStore
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> seenEvents =
        new(StringComparer.Ordinal);

    public bool TryRemember(string eventId, DateTimeOffset expiresAt)
    {
        foreach (var item in seenEvents)
        {
            if (item.Value <= DateTimeOffset.UtcNow)
            {
                seenEvents.TryRemove(item.Key, out _);
            }
        }

        return seenEvents.TryAdd(eventId, expiresAt);
    }
}

public static class WebhookConsumerVerifier
{
    public static readonly TimeSpan DefaultAllowedClockSkew =
        TimeSpan.FromMinutes(5);

    public static WebhookConsumerVerificationResult Verify(
        WebhookConsumerVerificationCommand command,
        IWebhookConsumerReplayStore replayStore)
    {
        if (replayStore is null)
        {
            throw new ArgumentNullException(nameof(replayStore));
        }
        if (string.IsNullOrWhiteSpace(command.SigningSecret))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_secret_missing",
                "Signing secret webhook wajib diisi.");
        }
        if (string.IsNullOrWhiteSpace(command.EventId))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_event_id_missing",
                "Header X-SOP-Event-Id wajib diisi.");
        }
        if (!long.TryParse(
                command.Timestamp,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var timestampSeconds))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_timestamp_invalid",
                "Header X-SOP-Timestamp wajib berupa Unix timestamp detik.");
        }

        var timestamp = DateTimeOffset.FromUnixTimeSeconds(timestampSeconds);
        var allowedClockSkew = command.AllowedClockSkew ??
            DefaultAllowedClockSkew;
        if (allowedClockSkew <= TimeSpan.Zero)
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_clock_skew_invalid",
                "Allowed clock skew webhook wajib lebih besar dari nol.");
        }
        if (timestamp < command.ReceivedAt.Subtract(allowedClockSkew) ||
            timestamp > command.ReceivedAt.Add(allowedClockSkew))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_timestamp_out_of_window",
                "Timestamp webhook di luar window anti-replay.");
        }

        if (!TryParseSignature(command.SignatureHeader, out var actualSignature))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_signature_invalid",
                "Header X-SOP-Signature wajib memakai format v1=<hex-hmac-sha256>.");
        }

        var expectedSignature = Sign(
            command.SigningSecret,
            $"{command.Timestamp}.{command.EventId}.{command.RequestBody}");
        if (!FixedTimeEquals(expectedSignature, actualSignature))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_signature_mismatch",
                "Signature webhook tidak cocok.");
        }

        var expiresAt = command.ReceivedAt.Add(allowedClockSkew);
        if (!replayStore.TryRemember(command.EventId, expiresAt))
        {
            return WebhookConsumerVerificationResult.Failure(
                "webhook_event_replayed",
                "Event webhook sudah pernah diterima dalam window anti-replay.");
        }

        return WebhookConsumerVerificationResult.Success();
    }

    private static bool TryParseSignature(
        string signatureHeader,
        out string signature)
    {
        signature = string.Empty;
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        foreach (var part in signatureHeader.Split(','))
        {
            var value = part.Trim();
            if (!value.StartsWith("v1=", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            signature = value[3..].Trim();
            return signature.Length == 64 &&
                   signature.All(Uri.IsHexDigit);
        }

        return false;
    }

    private static string Sign(string secret, string value)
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

    private static bool FixedTimeEquals(
        string expectedHex,
        string actualHex)
    {
        var expected = Convert.FromHexString(expectedHex);
        var actual = Convert.FromHexString(actualHex);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
