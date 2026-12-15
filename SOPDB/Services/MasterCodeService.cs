using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOPDB.Services;

public sealed class MasterCodeService(ApplicationDbContext db)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();

    public Task<string> PeekRoleCodeAsync()
        => PeekCodeAsync("ROLE", "RL", 4);

    public Task<string> NextRoleCodeAsync()
        => NextCodeAsync("ROLE", "RL", 4);

    public async Task<string> PeekCodeAsync(
        string entityType,
        string fallbackPrefix,
        int fallbackNumericLength)
    {
        var sequence = await GetSequenceAsync(
            entityType, fallbackPrefix, fallbackNumericLength);
        return Format(sequence);
    }

    public async Task<string> NextCodeAsync(
        string entityType,
        string fallbackPrefix,
        int fallbackNumericLength)
    {
        // The enclosing domain transaction already owns database locks. Holding
        // a CLR semaphore while it waits for another transaction's predicate or
        // sequence lock can create a cycle that the database cannot detect.
        // Let the domain's serializable/concurrency retry arbitrate these writes.
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is not null)
            return await AllocateAsync(entityType, fallbackPrefix, fallbackNumericLength);
        var gate = Locks.GetOrAdd(entityType, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            return await AllocateAsync(entityType, fallbackPrefix, fallbackNumericLength);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<string> AllocateAsync(string entityType, string fallbackPrefix, int fallbackNumericLength)
    {
        var sequence = await GetSequenceAsync(entityType, fallbackPrefix, fallbackNumericLength);
        var result = Format(sequence);
        sequence.NextNumber++;
        sequence.LastGeneratedAt = DateTime.UtcNow;
        sequence.UpdatedAt = DateTime.UtcNow;
        sequence.Version++;
        await db.SaveChangesAsync();
        return result;
    }

    private async Task<CodeSequence> GetSequenceAsync(
        string entityType,
        string fallbackPrefix,
        int fallbackNumericLength)
    {
        var sequence = await db.CodeSequences.SingleOrDefaultAsync(
            x => x.EntityType == entityType);
        if (sequence is not null)
        {
            return sequence;
        }

        sequence = new CodeSequence
        {
            EntityType = entityType,
            Prefix = fallbackPrefix,
            NumericLength = fallbackNumericLength
        };
        db.CodeSequences.Add(sequence);
        await db.SaveChangesAsync();
        return sequence;
    }

    private static string Format(CodeSequence sequence)
    {
        var limit = (long)Math.Pow(10, sequence.NumericLength) - 1;
        if (sequence.NextNumber > limit)
        {
            throw new InvalidOperationException(
                $"Sequence {sequence.EntityType} telah mencapai batas {sequence.NumericLength} digit.");
        }

        return $"{sequence.Prefix}{sequence.NextNumber.ToString($"D{sequence.NumericLength}")}";
    }
}
