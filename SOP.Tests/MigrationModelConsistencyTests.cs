using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SOPDB.Persistence;

namespace SOP.Tests;

public sealed class MigrationModelConsistencyTests
{
    [Fact]
    public void PostgreSql_model_matches_the_committed_migration_snapshot_without_connecting_to_a_database()
    {
        using var db = new PostgreSqlMigrationDbContext(new DbContextOptionsBuilder<PostgreSqlMigrationDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=metadata_only;Username=unused",
                provider => provider.MigrationsHistoryTable("__EFMigrationsHistory", "infra")).Options);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void MySql_model_matches_the_committed_migration_snapshot_without_connecting_to_a_database()
    {
        using var db = new MySqlMigrationDbContext(new DbContextOptionsBuilder<MySqlMigrationDbContext>()
            .UseMySql("Server=127.0.0.1;Port=1;Database=metadata_only;User=unused", new MySqlServerVersion(new Version(8, 0, 36)),
                provider => provider.MigrationsHistoryTable("__EFMigrationsHistory")).Options);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData(true, "DROP NOT NULL")]
    [InlineData(false, "MODIFY COLUMN")]
    public void Base_currency_opening_migration_generates_nullable_exchange_rate_sql(bool postgres, string expected)
    {
        using DbContext db = postgres
            ? new PostgreSqlMigrationDbContextFactory().CreateDbContext([])
            : new MySqlMigrationDbContextFactory().CreateDbContext([]);
        const string migration = "20261123090000_BaseCurrencyOpenItemOpening";
        var previous = db.Database.GetMigrations().TakeWhile(id => id != migration).Last();
        var sql = db.GetService<IMigrator>().GenerateScript(previous, migration);
        Assert.Contains("ForeignCurrencyOpenings", sql);
        Assert.Contains("ExchangeRateId", sql);
        Assert.Contains(expected, sql);
    }
}
