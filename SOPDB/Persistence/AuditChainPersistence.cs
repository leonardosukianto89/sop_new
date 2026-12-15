using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SOPMODEL.Entities;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task<int> SaveAuditedRelationalAsync(IReadOnlyList<AuditLog> pending,
        bool acceptAllChangesOnSuccess, CancellationToken token)
    {
        var postgres = Database.IsNpgsql();
        if (!postgres && !Database.IsMySql()) throw new InvalidOperationException("Audit chaining requires PostgreSQL or MySQL.");
        await using var owned = Database.CurrentTransaction is null
            ? await Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token) : null;
        // A database row lock lives until the enclosing transaction commits/rolls back.
        // Unlike a process mutex held during SQL writes, the database can detect cycles
        // with other posting locks and the domain transaction can safely retry them.
        var head = await ReadAuditHeadAsync(postgres, token);
        if (!head.Exists)
        {
            var initialize = postgres
                ? "INSERT INTO \"AuditChainHeads\" (\"Id\",\"LastHash\",\"Version\") VALUES (1,NULL,0) ON CONFLICT (\"Id\") DO NOTHING;"
                : "INSERT INTO `AuditChainHeads` (`Id`,`LastHash`,`Version`) VALUES (1,NULL,0) ON DUPLICATE KEY UPDATE `Id`=`Id`;";
            await Database.ExecuteSqlRawAsync(initialize, token);
            head = await ReadAuditHeadAsync(postgres, token);
            if (!head.Exists) throw new InvalidOperationException("Audit chain head could not be initialized.");
        }
        var previous = await ResolveRetainedAuditTailAsync(head.Hash, head.Version == 0, token);
        foreach (var audit in pending)
        {
            // Both supported databases persist microseconds. Hash the same timestamp
            // that can later be read back, preserving all prior audit events unchanged.
            var utc = audit.CreatedAt.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(audit.CreatedAt, DateTimeKind.Utc) : audit.CreatedAt.ToUniversalTime();
            audit.CreatedAt = new DateTime(utc.Ticks - utc.Ticks % 10, DateTimeKind.Utc);
            audit.PreviousHash = null;
            audit.EventHash = null;
        }
        // EF can reorder inserts within a mixed batch. Hash the actual generated
        // ID order while the newly inserted rows are still uncommitted. The head
        // lock and this transaction cover business data, hashes and the new head.
        var accepted = owned is null && acceptAllChangesOnSuccess;
        var saved = await base.SaveChangesAsync(accepted, token);
        foreach (var row in pending.Select(audit => new { Audit = audit, Id = Entry(audit).Property(x => x.Id).CurrentValue }).OrderBy(x => x.Id))
        {
            var audit = row.Audit;
            if (row.Id <= 0) throw new InvalidOperationException("A persisted audit identifier is required before hashing.");
            audit.PreviousHash = string.IsNullOrWhiteSpace(previous) ? null : previous;
            audit.EventHash = CalculateAuditHash(audit);
            await InitializeNewAuditHashAsync(audit, row.Id, postgres, accepted, token);
            previous = audit.EventHash;
        }
        await using (var update = Database.GetDbConnection().CreateCommand())
        {
            update.Transaction = Database.CurrentTransaction!.GetDbTransaction();
            update.CommandText = postgres
                ? "UPDATE \"AuditChainHeads\" SET \"LastHash\"=@hash,\"Version\"=\"Version\"+1 WHERE \"Id\"=1"
                : "UPDATE `AuditChainHeads` SET `LastHash`=@hash,`Version`=`Version`+1 WHERE `Id`=1";
            var parameter = update.CreateParameter(); parameter.ParameterName = "@hash"; parameter.Value = previous!; update.Parameters.Add(parameter);
            if (await update.ExecuteNonQueryAsync(token) != 1) throw new InvalidOperationException("Audit chain head changed unexpectedly.");
        }
        // A standalone SaveChanges owns its transaction and accepts changes only after
        // commit. Domain transactions keep their existing rollback/reload retry policy.
        if (owned is not null)
        {
            await owned.CommitAsync(token);
            if (acceptAllChangesOnSuccess) ChangeTracker.AcceptAllChanges();
        }
        return saved;
    }

    private async Task<(bool Exists, string? Hash, long Version)> ReadAuditHeadAsync(bool postgres, CancellationToken token)
    {
        await using var command = Database.GetDbConnection().CreateCommand();
        command.Transaction = Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = postgres
            ? "SELECT \"LastHash\",\"Version\" FROM \"AuditChainHeads\" WHERE \"Id\"=1 FOR UPDATE"
            : "SELECT `LastHash`,`Version` FROM `AuditChainHeads` WHERE `Id`=1 FOR UPDATE";
        await using var reader = await command.ExecuteReaderAsync(token);
        return await reader.ReadAsync(token) ? (true, reader.IsDBNull(0) ? null : reader.GetString(0), reader.GetInt64(1)) : (false, null, 0);
    }
}
