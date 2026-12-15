using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using SOPDB.Persistence;

namespace SOP.Tests;

internal static class SspRelationalTestDatabase
{
    public static ApplicationDbContext OpenExisting(ApplicationDbContext source, params Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();
        var connection = source.Database.GetDbConnection().ConnectionString;
        if (source.Database.IsNpgsql()) options.UseNpgsql(connection);
        else options.UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)));
        options.AddInterceptors(interceptors);
        return new ApplicationDbContext(options.Options);
    }
    // Opt-in only, against the dedicated local scratch server. Each test gets a fresh schema.
    public static ApplicationDbContext? TryCreate()
    {
        var postgres = Environment.GetEnvironmentVariable("SOP_DEMO_LOCAL_TEST_POSTGRES");
        if (!string.IsNullOrEmpty(postgres))
        {
            var options = new Npgsql.NpgsqlConnectionStringBuilder(postgres);
            if (options.Host != "127.0.0.1" || options.Port is not (33317 or 33318)) throw new InvalidOperationException("PostgreSQL tests require a dedicated loopback scratch server on port 33317 or 33318.");
            options.Database = "demo_test_" + Guid.NewGuid().ToString("N");
            var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(options.ConnectionString).Options);
            context.Database.EnsureCreated();
            return context;
        }
        var connection = Environment.GetEnvironmentVariable("SOP_SSP_LOCAL_TEST_MYSQL");
        if (string.IsNullOrEmpty(connection)) return null;
        var builder = new MySqlConnectionStringBuilder(connection);
        if (builder.Server != "127.0.0.1" || builder.Port != 33316) throw new InvalidOperationException("SSP relational tests only allow the dedicated loopback scratch server on port 33316.");
        builder.Database = "ssp_test_" + Guid.NewGuid().ToString("N");
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseMySql(builder.ConnectionString, new MariaDbServerVersion(new Version(10, 4, 32))).Options);
        db.Database.EnsureCreated();
        return db;
    }
}

public sealed class ScratchDatabaseFactAttribute : FactAttribute
{
    public ScratchDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SOP_DEMO_LOCAL_TEST_POSTGRES")) &&
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SOP_SSP_LOCAL_TEST_MYSQL")))
            Skip = "Enable the isolated local PostgreSQL/MySQL test database to run this relational check.";
    }
}
