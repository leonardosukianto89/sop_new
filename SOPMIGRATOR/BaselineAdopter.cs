using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

internal static class BaselineAdopter
{
    public static async Task<string> AdoptAsync(
        DbContext db,
        CancellationToken cancellationToken = default)
    {
        var migrations = db.Database.GetMigrations().ToList();
        var baselineId = migrations.FirstOrDefault(x =>
            x.Contains("Baseline", StringComparison.OrdinalIgnoreCase));
        if (baselineId is null || migrations[0] != baselineId)
        {
            throw new InvalidOperationException(
                "Migration set tidak mempunyai baseline sebagai migration pertama.");
        }

        var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken))
            .ToList();
        if (applied.Count != 0)
        {
            throw new InvalidOperationException(
                "Database sudah memiliki migration history; adopsi baseline tidak diperlukan.");
        }

        var migrationsAssembly = db.GetService<IMigrationsAssembly>();
        var baselineMigration = migrationsAssembly.CreateMigration(
            migrationsAssembly.Migrations[baselineId],
            db.Database.ProviderName!);
        await VerifySchemaAsync(
            db, baselineMigration.TargetModel, cancellationToken);

        var historyRepository = db.GetService<IHistoryRepository>();
        await using var transaction = await db.Database.BeginTransactionAsync(
            cancellationToken);
        var createHistorySql = historyRepository.GetCreateIfNotExistsScript();
        if (!string.IsNullOrWhiteSpace(createHistorySql))
        {
            await db.Database.ExecuteSqlRawAsync(
                createHistorySql, cancellationToken);
        }

        var migrationId = baselineId;
        var insertSql = historyRepository.GetInsertScript(
            new HistoryRow(migrationId, ProductInfo.GetVersion()));
        await db.Database.ExecuteSqlRawAsync(insertSql, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return migrationId;
    }

    private static async Task VerifySchemaAsync(
        DbContext db,
        IModel baselineModel,
        CancellationToken cancellationToken)
    {
        var providerName = db.Database.ProviderName ?? string.Empty;
        var isPostgreSql = providerName.Contains(
            "Npgsql", StringComparison.OrdinalIgnoreCase);
        var isMySql = providerName.Contains(
            "MySql", StringComparison.OrdinalIgnoreCase);
        if (!isPostgreSql && !isMySql)
        {
            throw new InvalidOperationException(
                $"Provider '{providerName}' tidak mendukung adopsi baseline.");
        }

        var comparer = StringComparer.OrdinalIgnoreCase;
        var expected = new HashSet<string>(comparer);
        foreach (var entityType in baselineModel.GetEntityTypes())
        {
            var tableName = entityType.GetTableName();
            if (string.IsNullOrWhiteSpace(tableName))
            {
                continue;
            }

            var schema = entityType.GetSchema();
            var table = StoreObjectIdentifier.Table(tableName, schema);
            foreach (var property in entityType.GetProperties())
            {
                var columnName = property.GetColumnName(table);
                if (!string.IsNullOrWhiteSpace(columnName))
                {
                    expected.Add(Key(
                        isPostgreSql,
                        schema,
                        tableName,
                        columnName));
                }
            }
        }

        var actual = await ReadColumnsAsync(
            db, isPostgreSql, cancellationToken);
        var missing = expected.Except(actual, comparer)
            .OrderBy(x => x, comparer)
            .ToList();
        if (missing.Count == 0)
        {
            return;
        }

        var sample = string.Join(", ", missing.Take(20));
        var remaining = missing.Count > 20
            ? $" (+{missing.Count - 20} lainnya)"
            : string.Empty;
        throw new InvalidOperationException(
            $"Schema belum identik dengan baseline. Kolom/tabel yang hilang: {sample}{remaining}.");
    }

    private static async Task<HashSet<string>> ReadColumnsAsync(
        DbContext db,
        bool isPostgreSql,
        CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = isPostgreSql
            ? """
              SELECT table_schema, table_name, column_name
              FROM information_schema.columns
              WHERE table_schema = 'public'
              """
            : """
              SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME
              FROM INFORMATION_SCHEMA.COLUMNS
              WHERE TABLE_SCHEMA = DATABASE()
              """;

        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using DbDataReader reader = await command.ExecuteReaderAsync(
            cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add(Key(
                isPostgreSql,
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2)));
        }
        return columns;
    }

    private static string Key(
        bool isPostgreSql,
        string? schema,
        string table,
        string column) =>
        isPostgreSql
            ? $"{schema ?? "public"}.{table}.{column}"
            : $"{table}.{column}";
}
