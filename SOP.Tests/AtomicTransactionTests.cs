using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Tests;

public interface IDemoAtomicTestCommand { Task<AtomicCheckResult> WriteAsync(string key, bool fail); }
public sealed record AtomicCheckResult(bool Succeeded)
{
    public static AtomicCheckResult Failure(params string[] errors) => new(false);
}

[Collection("ScratchRelational")]
public sealed class AtomicTransactionTests
{
    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Failed_command_rolls_back_all_saves_and_audit_and_retry_has_one_effect()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        var command = Wrap(db, new ScratchCommand(db));
        Assert.False((await command.WriteAsync("atomic.failure", true)).Succeeded);
        Assert.False(await db.SystemSettings.AnyAsync(x => x.SettingKey == "atomic.failure"));
        Assert.Empty(await db.AuditLogs.ToListAsync());
        Assert.True((await command.WriteAsync("atomic.success", false)).Succeeded);
        Assert.True((await command.WriteAsync("atomic.success", false)).Succeeded);
        Assert.Single(await db.SystemSettings.Where(x => x.SettingKey == "atomic.success").ToListAsync());
        Assert.Single(await db.AuditLogs.ToListAsync());
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Serializable_conflict_retries_the_whole_command_and_preserves_both_updates()
    {
        await using var schema = SspRelationalTestDatabase.TryCreate()!;
        schema.SystemSettings.Add(new SystemSetting { SettingKey = "atomic.counter", Value = "0" });
        await schema.SaveChangesAsync();
        await using var first = SspRelationalTestDatabase.OpenExisting(schema);
        await using var second = SspRelationalTestDatabase.OpenExisting(schema);
        var barrier = new CounterBarrier();
        var commands = new[] { Wrap(first, new CounterCommand(first, barrier)), Wrap(second, new CounterCommand(second, barrier)) };
        var results = await Task.WhenAll(commands.Select(x => x.WriteAsync("atomic.counter", false)));
        Assert.All(results, result => Assert.True(result.Succeeded));
        schema.ChangeTracker.Clear();
        Assert.Equal("2", (await schema.SystemSettings.SingleAsync()).Value);
    }

    private static IDemoAtomicTestCommand Wrap(ApplicationDbContext db, IDemoAtomicTestCommand target)
    {
        var command = DispatchProxy.Create<IDemoAtomicTestCommand, AtomicDomainService<IDemoAtomicTestCommand>>();
        var proxy = (AtomicDomainService<IDemoAtomicTestCommand>)(object)command;
        proxy.Database = db; proxy.Target = target;
        return command;
    }
    private sealed class ScratchCommand(ApplicationDbContext db) : IDemoAtomicTestCommand
    {
        public async Task<AtomicCheckResult> WriteAsync(string key, bool fail)
        {
            if (await db.SystemSettings.AnyAsync(x => x.SettingKey == key)) return new(true);
            db.SystemSettings.Add(new SystemSetting { SettingKey = key, Value = "written" });
            await db.SaveChangesAsync();
            db.AuditLogs.Add(new AuditLog { ActorName = "Atomic test", Action = "TEST", Resource = "SETTING", Summary = key });
            await db.SaveChangesAsync();
            return new(!fail);
        }
    }
    private sealed class CounterBarrier
    {
        public int Entered;
        public TaskCompletionSource<bool> Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    private sealed class CounterCommand(ApplicationDbContext db, CounterBarrier barrier) : IDemoAtomicTestCommand
    {
        public async Task<AtomicCheckResult> WriteAsync(string key, bool fail)
        {
            var setting = await db.SystemSettings.SingleAsync(x => x.SettingKey == key);
            var entered = Interlocked.Increment(ref barrier.Entered);
            if (entered == 2) barrier.Ready.TrySetResult(true);
            if (entered <= 2) await barrier.Ready.Task.WaitAsync(TimeSpan.FromSeconds(20));
            setting.Value = (int.Parse(setting.Value!) + 1).ToString(); setting.Version++;
            await db.SaveChangesAsync();
            return new(true);
        }
    }
}
