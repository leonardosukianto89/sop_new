using Microsoft.Extensions.Diagnostics.HealthChecks;
using SOPAPPLICATION.Attachments;
using SOPAPPLICATION.Communication;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Settings;
using Microsoft.Extensions.Options;

namespace SOPDB.Health;

public sealed class DatabaseHealthCheck(
    ApplicationDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Database tidak dapat dihubungi.");
}

public sealed class AttachmentStorageHealthCheck(
    IAttachmentObjectStorage storage) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        await storage.CheckHealthAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy(
                "Encrypted attachment storage belum siap.");
}

public sealed class MalwareScannerHealthCheck(
    IMalwareScanner scanner) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        await scanner.CheckHealthAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Malware scanner belum siap.");
}

public sealed class EmailDeliveryHealthCheck(
    IEmailDelivery emailDelivery) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        await emailDelivery.CheckHealthAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Email delivery belum siap.");
}

public sealed class GoogleSsoHealthCheck(
    IOptions<GoogleSsoOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!options.Value.IsConfigured)
        {
            return HealthCheckResult.Unhealthy("Google SSO belum dikonfigurasi.");
        }

        try
        {
            var addresses = await System.Net.Dns.GetHostAddressesAsync(
                "accounts.google.com", cancellationToken);
            return addresses.Length > 0
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Google OAuth host tidak dapat di-resolve.");
        }
        catch (Exception exception)
            when (exception is System.Net.Sockets.SocketException
                or OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy(
                "Google OAuth host tidak dapat di-resolve.");
        }
    }
}

public sealed class SecretSettingHealthCheck(
    IOptions<SecretSettingOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var key = Convert.FromBase64String(
                options.Value.MasterKeyBase64 ?? string.Empty);
            var healthy = key.Length == 32 &&
                          !string.IsNullOrWhiteSpace(options.Value.KeyReference);
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(key);
            return Task.FromResult(
                healthy
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy(
                        "Setting secret master key belum valid."));
        }
        catch (FormatException)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                "Setting secret master key belum valid."));
        }
    }
}
