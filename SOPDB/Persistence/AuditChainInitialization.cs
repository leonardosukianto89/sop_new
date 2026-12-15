using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SOPMODEL.Entities;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task InitializeNewAuditHashAsync(AuditLog audit, long persistedId, bool postgres, bool accepted, CancellationToken token)
    {
        await using var command = Database.GetDbConnection().CreateCommand();
        command.Transaction = Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = postgres
            ? "UPDATE \"AuditLogs\" SET \"PreviousHash\"=@previous,\"EventHash\"=@hash WHERE \"Id\"=@id AND \"PreviousHash\" IS NULL AND \"EventHash\" IS NULL"
            : "UPDATE `AuditLogs` SET `PreviousHash`=@previous,`EventHash`=@hash WHERE `Id`=@id AND `PreviousHash` IS NULL AND `EventHash` IS NULL";
        AddAuditParameter(command, "@previous", DbType.String, audit.PreviousHash);
        AddAuditParameter(command, "@hash", DbType.String, audit.EventHash);
        AddAuditParameter(command, "@id", DbType.Int64, persistedId);
        if (await command.ExecuteNonQueryAsync(token) != 1)
            throw new InvalidOperationException("Only a new, uncommitted audit row can have its hash initialized.");
        if (accepted)
        {
            Entry(audit).OriginalValues[nameof(AuditLog.PreviousHash)] = audit.PreviousHash;
            Entry(audit).OriginalValues[nameof(AuditLog.EventHash)] = audit.EventHash;
        }
    }

    private static void AddAuditParameter(System.Data.Common.DbCommand command, string name, DbType type, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name; parameter.DbType = type; parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private async Task<string?> ResolveRetainedAuditTailAsync(string? checkpoint, bool initializing, CancellationToken token)
    {
        var tail = await AuditLogs.AsNoTracking().OrderByDescending(x => x.Id)
            .Select(x => new { x.Id, x.EventHash }).FirstOrDefaultAsync(token);
        const string mismatch = "Audit chain coordination does not match retained history. Administrator reconciliation is required.";
        if (tail is null)
        {
            if (!initializing && !string.IsNullOrWhiteSpace(checkpoint)) throw new InvalidOperationException(mismatch);
            return null;
        }
        if (!initializing && string.IsNullOrWhiteSpace(checkpoint)) throw new InvalidOperationException(mismatch);
        if (!initializing && checkpoint == tail.EventHash) return checkpoint;

        // Inspect a bounded recent window only on initialization or an unexpected
        // tail. Ordinary writes retain the indexed, constant-sized fast path.
        var recent = await AuditLogs.AsNoTracking().OrderByDescending(x => x.Id).Take(10001)
            .Select(x => new { x.Id, x.PreviousHash, x.EventHash }).ToListAsync(token);
        var hashed = recent.Where(x => !string.IsNullOrWhiteSpace(x.EventHash)).ToDictionary(x => x.EventHash!, StringComparer.Ordinal);
        if (initializing && hashed.Count == 0) return null; // Preserve a pre-hash legacy prefix.
        if (initializing)
        {
            var parents = recent.Where(x => x.PreviousHash is not null).Select(x => x.PreviousHash!).ToHashSet(StringComparer.Ordinal);
            var tips = hashed.Values.Where(x => !parents.Contains(x.EventHash!)).ToList();
            if (tips.Count != 1) throw new InvalidOperationException("Retained audit history does not have one continuous tail. Administrator reconciliation is required.");
            checkpoint = tips[0].EventHash;
        }
        if (checkpoint is null || !hashed.TryGetValue(checkpoint, out var anchor)) throw new InvalidOperationException(mismatch);
        var ancestors = new HashSet<string>(StringComparer.Ordinal);
        var current = anchor;
        while (true)
        {
            if (!ancestors.Add(current.EventHash!)) throw new InvalidOperationException("Retained audit history contains a cycle.");
            if (current.PreviousHash is null) break;
            if (!hashed.TryGetValue(current.PreviousHash, out var parent))
            {
                // A valid ancestor may be older than this bounded window. A
                // missing predecessor within retained history must still fail.
                var firstId = recent.Min(x => x.Id);
                if (!await AuditLogs.AsNoTracking().AnyAsync(x => x.EventHash == current.PreviousHash && x.Id < firstId, token))
                    throw new InvalidOperationException("Retained audit history has a missing predecessor. Administrator reconciliation is required.");
                break;
            }
            current = parent;
        }
        if (initializing)
        {
            if (ancestors.Count != hashed.Count || recent.Any(x => x.EventHash is null && x.Id >= hashed.Values.Min(h => h.Id)))
                throw new InvalidOperationException("Retained audit history is not continuous. Administrator reconciliation is required.");
            return checkpoint;
        }
        // Older EF batches can have a valid logical head whose ID is lower than
        // an ancestor. Recognize those existing links without changing any row;
        // every newer row must then form one non-forking suffix from that head.
        var suffix = recent.Where(x => x.Id > anchor.Id && !ancestors.Contains(x.EventHash ?? "")).ToList();
        var expected = checkpoint;
        while (suffix.Count > 0)
        {
            var children = suffix.Where(x => x.PreviousHash == expected).ToList();
            if (children.Count != 1 || string.IsNullOrWhiteSpace(children[0].EventHash))
                throw new InvalidOperationException("Audit history after the retained checkpoint is not continuous. Administrator reconciliation is required.");
            expected = children[0].EventHash!;
            suffix.Remove(children[0]);
        }
        return expected;
    }
}
