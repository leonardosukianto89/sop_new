using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed partial class AuditChainTransactionTests
{
    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Concurrent_standalone_audit_saves_share_one_committed_hash_chain()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var tasks=Enumerable.Range(0,12).Select(async index=>
            {
                await using var writer=SspRelationalTestDatabase.OpenExisting(db);
                writer.AuditLogs.Add(Event("Writer "+index));await start.Task;await writer.SaveChangesAsync();
            }).ToArray();start.SetResult();await Task.WhenAll(tasks);
            await AssertChainAsync(db,12);Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.PreviousHash==null));
            Assert.Equal(12,(await db.AuditChainHeads.AsNoTracking().SingleAsync()).Version);
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Audit_head_and_events_roll_back_with_outer_transaction_and_standalone_save_fault()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            db.AuditLogs.Add(Event("Committed anchor"));await db.SaveChangesAsync();var anchor=(await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash;
            await using(var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
            {db.AuditLogs.Add(Event("Rolled back first save"));await db.SaveChangesAsync();db.AuditLogs.Add(Event("Rolled back second save"));await db.SaveChangesAsync();await transaction.RollbackAsync();}
            db.ChangeTracker.Clear();Assert.Equal(anchor,(await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);Assert.Single(await db.AuditLogs.ToListAsync());
            await using(var failed=SspRelationalTestDatabase.OpenExisting(db,new RejectAuditSave()))
            {failed.AuditLogs.Add(Event("Injected failure"));await Assert.ThrowsAsync<InvalidOperationException>(()=>failed.SaveChangesAsync());}
            Assert.Equal(anchor,(await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);Assert.Single(await db.AuditLogs.ToListAsync());
            db.AuditLogs.AddRange(Event("After rollback one"),Event("After rollback two"));await db.SaveChangesAsync();await AssertChainAsync(db,3);
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Audit_head_additive_migration_keeps_existing_events_and_initializes_from_the_retained_tail()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            db.AuditLogs.Add(Event("Legacy tail"));await db.SaveChangesAsync();var legacy=await db.AuditLogs.AsNoTracking().SingleAsync();
            await db.Database.OpenConnectionAsync();var postgres=db.Database.IsNpgsql();
            await db.Database.ExecuteSqlRawAsync(postgres?"DROP TABLE \"AuditChainHeads\";":"DROP TABLE `AuditChainHeads`;");
            if(postgres)
            {await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS infra;");await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS infra.\"__EFMigrationsHistory\" (\"MigrationId\" varchar(150) NOT NULL PRIMARY KEY,\"ProductVersion\" varchar(32) NOT NULL);");}
            else await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS __EFMigrationsHistory (MigrationId varchar(150) NOT NULL PRIMARY KEY,ProductVersion varchar(32) NOT NULL);");
            var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../artifacts/chrome-audit-20261029/audit-head-"+(postgres?"postgresql":"mysql")+"-migration.sql"));
            var sql=await File.ReadAllTextAsync(path);Assert.Contains("AuditChainHead20261102",sql);Assert.DoesNotContain("UPDATE \"AuditLogs\"",sql);Assert.DoesNotContain("UPDATE `AuditLogs`",sql);
            foreach(var statement in sql.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))await db.Database.ExecuteSqlRawAsync(statement);
            db.ChangeTracker.Clear();var retained=await db.AuditLogs.AsNoTracking().SingleAsync();Assert.Equal(legacy.EventHash,retained.EventHash);Assert.Equal(legacy.CreatedAt,retained.CreatedAt);Assert.Empty(await db.AuditChainHeads.ToListAsync());
            db.AuditLogs.Add(Event("New append after upgrade"));await db.SaveChangesAsync();await AssertChainAsync(db,2);Assert.Equal(legacy.EventHash,(await db.AuditLogs.AsNoTracking().OrderByDescending(x=>x.Id).FirstAsync()).PreviousHash);
        }
        finally{await db.Database.CloseConnectionAsync();await db.Database.EnsureDeletedAsync();}
    }

    private static AuditLog Event(string name)=>new(){Action="TEST",Resource="AUDIT_COORDINATION",Summary=name,CreatedAt=new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc).AddTicks(1234567)};
    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Legacy_writer_suffix_is_retained_but_a_missing_checkpoint_is_rejected()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            db.AuditLogs.Add(Event("Coordinator anchor"));await db.SaveChangesAsync();var anchor=(await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash;
            var legacy=Event("Legacy writer after application rollback");legacy.ActorName="Legacy writer";legacy.CreatedAt=new DateTime(legacy.CreatedAt.Ticks-legacy.CreatedAt.Ticks%10,DateTimeKind.Utc);legacy.PreviousHash=anchor;legacy.EventHash=Hash(legacy);
            FormattableString insert;
            if(db.Database.IsNpgsql()) insert=$"INSERT INTO \"AuditLogs\" (\"ActorName\",\"Action\",\"Resource\",\"Summary\",\"CorrelationId\",\"CreatedAt\",\"IsSensitive\",\"PreviousHash\",\"EventHash\") VALUES ({legacy.ActorName},{legacy.Action},{legacy.Resource},{legacy.Summary},{legacy.CorrelationId},{legacy.CreatedAt},false,{legacy.PreviousHash},{legacy.EventHash})";
            else insert=$"INSERT INTO `AuditLogs` (`ActorName`,`Action`,`Resource`,`Summary`,`CorrelationId`,`CreatedAt`,`IsSensitive`,`PreviousHash`,`EventHash`) VALUES ({legacy.ActorName},{legacy.Action},{legacy.Resource},{legacy.Summary},{legacy.CorrelationId},{legacy.CreatedAt},false,{legacy.PreviousHash},{legacy.EventHash})";
            await db.Database.ExecuteSqlInterpolatedAsync(insert);Assert.Equal(anchor,(await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);
            db.AuditLogs.Add(Event("New writer resumed"));await db.SaveChangesAsync();await AssertChainAsync(db,3);
            var retained=await db.AuditLogs.AsNoTracking().SingleAsync(x=>x.CorrelationId==legacy.CorrelationId);Assert.Equal(legacy.EventHash,retained.EventHash);Assert.Equal(anchor,retained.PreviousHash);
            FormattableString corrupt;
            if(db.Database.IsNpgsql()) corrupt=$"UPDATE \"AuditChainHeads\" SET \"LastHash\"={new string('A',64)} WHERE \"Id\"=1";
            else corrupt=$"UPDATE `AuditChainHeads` SET `LastHash`={new string('A',64)} WHERE `Id`=1";
            await db.Database.ExecuteSqlInterpolatedAsync(corrupt);db.AuditLogs.Add(Event("Must not fork"));var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());Assert.Contains("retained history",error.Message);Assert.Equal(3,await db.AuditLogs.CountAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    private static string Hash(AuditLog entry)
    {
        var utc=DateTime.SpecifyKind(entry.CreatedAt,DateTimeKind.Utc);
        var canonical=string.Join('\u001f',entry.PreviousHash??"",entry.ActorUserId?.ToString()??"",entry.ActorName,entry.Action,entry.Resource,entry.EntityId??"",entry.Summary,entry.BeforeJson??"",entry.AfterJson??"",entry.CorrelationId,utc.ToString("O"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
    internal static async Task AssertChainAsync(ApplicationDbContext db,int count)
    {
        var events=await db.AuditLogs.AsNoTracking().OrderBy(x=>x.Id).ToListAsync();Assert.Equal(count,events.Count);string? previous=null;
        foreach(var entry in events)
        {
            Assert.Equal(previous,entry.PreviousHash);Assert.Equal(Hash(entry),entry.EventHash);previous=entry.EventHash;
        }
        Assert.Equal(previous,(await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);
    }
    private sealed class RejectAuditSave:SaveChangesInterceptor
    {public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default){if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Summary=="Injected failure"))throw new InvalidOperationException("Injected audit write failure");return ValueTask.FromResult(result);}}
}
