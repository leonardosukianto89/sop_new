using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Settings;

namespace SOP.Tests;

public sealed class SecretSettingServiceTests
{
    [Fact]
    public async Task Replace_resolve_and_revoke_never_persist_plaintext()
    {
        await using var db = CreateDatabase();
        var key = RandomNumberGenerator.GetBytes(32);
        var service = new SecretSettingService(
            db,
            new AllowAllPermissionChecker(),
            Options.Create(new SecretSettingOptions
            {
                MasterKeyBase64 = Convert.ToBase64String(key),
                KeyReference = "test:v1"
            }));
        const string plaintext = "smtp-password-super-secret";
        var principal = Principal();

        var metadata = await service.ReplaceAsync(
            principal, "integration.smtp.password", plaintext);
        var stored = await db.SettingSecrets.SingleAsync();

        Assert.False(stored.Ciphertext.SequenceEqual(
            Encoding.UTF8.GetBytes(plaintext)));
        Assert.Equal(plaintext, await service.ResolveInternalAsync(
            "integration.smtp.password"));
        Assert.DoesNotContain(
            plaintext,
            string.Join(" ", db.AuditLogs.Select(x => x.Summary)));

        Assert.True(await service.RevokeAsync(
            principal,
            "integration.smtp.password",
            metadata.Version));
        Assert.Null(await service.ResolveInternalAsync(
            "integration.smtp.password"));
    }

    [Fact]
    public async Task Replacing_secret_preserves_immutable_history()
    {
        await using var db = CreateDatabase();
        var service = CreateService(db);
        var principal = Principal();

        await service.ReplaceAsync(principal, "api.client.secret", "version-one");
        await service.ReplaceAsync(principal, "api.client.secret", "version-two");

        var versions = await db.SettingSecrets
            .OrderBy(x => x.CreatedAt)
            .ToListAsync();
        Assert.Equal(2, versions.Count);
        Assert.Equal(
            SOPMODEL.Entities.Settings.SettingSecretStatuses.Replaced,
            versions[0].Status);
        Assert.Equal(
            SOPMODEL.Entities.Settings.SettingSecretStatuses.Active,
            versions[1].Status);
        Assert.Equal("version-two", await service.ResolveInternalAsync(
            "api.client.secret"));
    }

    private static SecretSettingService CreateService(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            Options.Create(new SecretSettingOptions
            {
                MasterKeyBase64 = Convert.ToBase64String(
                    RandomNumberGenerator.GetBytes(32)),
                KeyReference = "test:v1"
            }));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ClaimsPrincipal Principal() =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, "Secret Administrator")
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
