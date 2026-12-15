using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace SOPDB.Persistence;

public static class DevelopmentDatabaseMigrator
{
    public const string AutoMigrateOnStartupKey =
        "Database:AutoMigrateOnStartup";

    public static bool IsAutoMigrateEnabled(
        IConfiguration configuration,
        IHostEnvironment environment) =>
        environment.IsDevelopment() &&
        configuration.GetValue(AutoMigrateOnStartupKey, false);

    public static async Task ApplyPendingMigrationsAsync(
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var provider = configuration["Database:Provider"]?.Trim();
        if (string.IsNullOrWhiteSpace(provider))
        {
            provider = DatabaseProviders.PostgreSql;
        }

        if (provider.Equals(
                DatabaseProviders.PostgreSql,
                StringComparison.OrdinalIgnoreCase))
        {
            var options = new DbContextOptionsBuilder<
                    PostgreSqlMigrationDbContext>()
                .UseNpgsql(
                    GetRequiredConnectionString(configuration, provider),
                    builder => builder.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        "infra"))
                .Options;
            await using var db = new PostgreSqlMigrationDbContext(options);
            await MigrateIfNeededAsync(db, cancellationToken);
            return;
        }

        if (provider.Equals(
                DatabaseProviders.MySql,
                StringComparison.OrdinalIgnoreCase))
        {
            var mariaDbVersionText = configuration["Database:MariaDbServerVersion"];
            var versionText = mariaDbVersionText
                ?? configuration["Database:MySqlServerVersion"]
                ?? "8.0.36";
            if (!Version.TryParse(versionText, out var version))
            {
                throw new InvalidOperationException(
                    $"Database server version '{versionText}' tidak valid.");
            }

            ServerVersion serverVersion = mariaDbVersionText is not null
                ? new MariaDbServerVersion(version)
                : new MySqlServerVersion(version);

            var options = new DbContextOptionsBuilder<
                    MySqlMigrationDbContext>()
                .UseMySql(
                    GetRequiredConnectionString(configuration, provider),
                    serverVersion,
                    builder => builder.MigrationsHistoryTable(
                        "__EFMigrationsHistory"))
                .Options;
            await using var db = new MySqlMigrationDbContext(options);
            await MigrateIfNeededAsync(db, cancellationToken);
            return;
        }

        throw new InvalidOperationException(
            $"Database provider '{provider}' tidak didukung untuk auto migration debug.");
    }

    private static async Task MigrateIfNeededAsync(
        DbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException(
                "Database tidak dapat dihubungi. Periksa provider dan connection string.");
        }

        var pending = await db.Database.GetPendingMigrationsAsync(
            cancellationToken);
        if (pending.Any())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
    }

    private static string GetRequiredConnectionString(
        IConfiguration configuration,
        string provider)
    {
        var connectionString = configuration.GetConnectionString(
            "DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:DefaultConnection wajib diisi untuk provider {provider}.");
        }

        return connectionString;
    }
}
