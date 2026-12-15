using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SOPDB.Persistence;

public sealed class PostgreSqlMigrationDbContext(
    DbContextOptions<PostgreSqlMigrationDbContext> options)
    : ApplicationDbContext(options);

public sealed class MySqlMigrationDbContext(
    DbContextOptions<MySqlMigrationDbContext> options)
    : ApplicationDbContext(options);

public sealed class PostgreSqlMigrationDbContextFactory
    : IDesignTimeDbContextFactory<PostgreSqlMigrationDbContext>
{
    public PostgreSqlMigrationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
                "SOP_EF_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=sop_migration_design;Username=sop;Password=sop";
        var options = new DbContextOptionsBuilder<PostgreSqlMigrationDbContext>()
            .UseNpgsql(
                connectionString,
                provider => provider.MigrationsHistoryTable(
                    "__EFMigrationsHistory", "infra"))
            .Options;
        return new PostgreSqlMigrationDbContext(options);
    }
}

public sealed class MySqlMigrationDbContextFactory
    : IDesignTimeDbContextFactory<MySqlMigrationDbContext>
{
    public MySqlMigrationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
                "SOP_EF_CONNECTION_STRING")
            ?? "Server=localhost;Port=3306;Database=sop_migration_design;User=sop;Password=sop";
        var versionText = Environment.GetEnvironmentVariable(
                "SOP_EF_MYSQL_VERSION")
            ?? "8.0.36";
        if (!Version.TryParse(versionText, out var version))
        {
            throw new InvalidOperationException(
                $"SOP_EF_MYSQL_VERSION '{versionText}' tidak valid.");
        }

        var options = new DbContextOptionsBuilder<MySqlMigrationDbContext>()
            .UseMySql(
                connectionString,
                new MySqlServerVersion(version),
                provider => provider.MigrationsHistoryTable(
                    "__EFMigrationsHistory"))
            .Options;
        return new MySqlMigrationDbContext(options);
    }
}
