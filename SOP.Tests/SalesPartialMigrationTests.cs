using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOP.Tests;

public sealed class SalesMySqlScratchFactAttribute:FactAttribute
{
    public SalesMySqlScratchFactAttribute()
    {
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SOP_SSP_LOCAL_TEST_MYSQL")) ||
            !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SOP_DEMO_LOCAL_TEST_POSTGRES")))
            Skip="Enable only the isolated loopback MySQL/MariaDB database to verify this migration.";
    }
}

public sealed partial class InventoryPostingServiceTests
{
    [SalesMySqlScratchFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_MySql_migration_keeps_foreign_keys_and_existing_order_then_allows_second_order()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            Assert.True(db.Database.IsMySql());var seed=await ReservationSeedAsync(db);var (quote,line)=await PartialQuotationAsync(db,seed);
            var firstCommand=PartialCommand(seed,quote,line,1,"migration-first");var first=await PartialSales(db).CreateFromQuotationAsync(firstCommand,Principal(seed.User));Assert.True(first.Succeeded);
            await db.Database.OpenConnectionAsync();var foreignKeys=await PartialSchemaCountAsync(db,"SELECT count(*) FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND TABLE_NAME IN ('SalesOrders','SalesOrderQuotations')");
            // Recreate the prior schema only inside this guarded, randomly named scratch database.
            var priorSchema="""
                CREATE INDEX ix_scratch_actor_support ON SalesOrders(CreatedBy);
                ALTER TABLE SalesOrders DROP INDEX IX_SalesOrders_CreatedBy_IdempotencyKey;
                CREATE INDEX IX_SalesOrders_CreatedBy_IdempotencyKey ON SalesOrders(CreatedBy,IdempotencyKey);
                ALTER TABLE SalesOrders DROP INDEX ix_scratch_actor_support;
                CREATE INDEX ix_scratch_quote_support ON SalesOrderQuotations(QuotationId);
                ALTER TABLE SalesOrderQuotations DROP INDEX IX_SalesOrderQuotations_QuotationId;
                CREATE UNIQUE INDEX IX_SalesOrderQuotations_QuotationId ON SalesOrderQuotations(QuotationId);
                ALTER TABLE SalesOrderQuotations DROP INDEX ix_scratch_quote_support;
                ALTER TABLE SalesOrders DROP COLUMN CreateRequestHash;
                CREATE TABLE IF NOT EXISTS __EFMigrationsHistory (MigrationId varchar(150) NOT NULL PRIMARY KEY,ProductVersion varchar(32) NOT NULL);
                INSERT INTO __EFMigrationsHistory VALUES ('20261101090901_ReservationVersion20261101','8.0.20');
                """;
            foreach(var statement in priorSchema.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))await db.Database.ExecuteSqlRawAsync(statement);
            var sqlPath=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../artifacts/chrome-audit-20261029/sales-partial-mysql-migration.sql"));
            var sql=await File.ReadAllTextAsync(sqlPath);Assert.Contains("20261102025830_SalesOrderPartial20261102",sql);
            foreach(var statement in sql.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))await db.Database.ExecuteSqlRawAsync(statement);
            db.ChangeTracker.Clear();Assert.Equal(foreignKeys,await PartialSchemaCountAsync(db,"SELECT count(*) FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA=DATABASE() AND TABLE_NAME IN ('SalesOrders','SalesOrderQuotations')"));
            Assert.Equal(0,await PartialSchemaCountAsync(db,"SELECT count(*) FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() AND INDEX_NAME LIKE '%PartialMigration'"));
            Assert.Null((await db.SalesOrders.SingleAsync()).CreateRequestHash);Assert.Equal(first.Id,(await PartialSales(db).CreateFromQuotationAsync(firstCommand,Principal(seed.User))).Id);
            var second=await PartialSales(db).CreateFromQuotationAsync(PartialCommand(seed,quote,line,2,"migration-second"),Principal(seed.User));Assert.True(second.Succeeded,string.Join(";",second.Errors??[]));
            Assert.Equal(2,await db.SalesOrders.CountAsync());Assert.Equal(2,await db.SalesOrderQuotations.CountAsync());Assert.Equal(3,await db.SalesOrderLines.SumAsync(x=>x.Quantity));Assert.Equal(0,await db.StockBalances.SumAsync(x=>x.ReservedQuantity));
        }
        finally { await db.Database.CloseConnectionAsync();await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task<int> PartialSchemaCountAsync(ApplicationDbContext db,string sql)
    {
        await using var command=db.Database.GetDbConnection().CreateCommand();command.CommandText=sql;return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
