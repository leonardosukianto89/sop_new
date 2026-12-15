using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed partial class AuditChainTransactionTests
{
    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Mixed_audit_batches_follow_persisted_id_order_and_do_not_leave_dirty_hash_fields()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            await using (var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
            {
                for (var batch = 0; batch < 8; batch++)
                {
                    var events = Enumerable.Range(0, 3).Select(index => Event($"Mixed batch {batch}/{index}")).ToArray();
                    events[1].IsSensitive = true;
                    events[2].ActorName = "Posting engine";
                    db.AuditLogs.AddRange(events); await db.SaveChangesAsync();
                    Assert.False(db.ChangeTracker.HasChanges());
                }
                await transaction.CommitAsync();
            }
            db.AuditLogs.Add(Event("Append after mixed batches")); await db.SaveChangesAsync();
            await AssertChainAsync(db, 25);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Audit_hashing_uses_actual_persisted_ids_even_when_added_entries_have_a_different_order()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            db.AuditLogs.Add(Event("Anchor")); await db.SaveChangesAsync();
            var first = Event("Added first / stored last"); first.Id = 1003;
            var second = Event("Added second / stored first"); second.Id = 1001;
            var third = Event("Added third / stored second"); third.Id = 1002;
            db.AuditLogs.AddRange(first, second, third); await db.SaveChangesAsync();
            await AssertChainAsync(db, 4);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Valid_permuted_legacy_batch_is_followed_without_rewriting_its_rows_with_or_without_a_head()
    {
        foreach (var missingHead in new[] { false, true })
        {
            await using var db = SspRelationalTestDatabase.TryCreate()!;
            try
            {
                db.AuditLogs.Add(Event("Legacy anchor")); await db.SaveChangesAsync();
                var anchor = (await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash;
                var a = LegacyEvent("Legacy A", anchor!); var b = LegacyEvent("Legacy B", a.EventHash!); var c = LegacyEvent("Legacy C", b.EventHash!);
                await InsertLegacyAsync(db, a); await InsertLegacyAsync(db, c); await InsertLegacyAsync(db, b);
                if (missingHead) await db.Database.ExecuteSqlRawAsync(db.Database.IsNpgsql() ? "DELETE FROM \"AuditChainHeads\"" : "DELETE FROM `AuditChainHeads`");
                else
                {
                    FormattableString update;
                    if (db.Database.IsNpgsql()) update = $"UPDATE \"AuditChainHeads\" SET \"LastHash\"={c.EventHash},\"Version\"=\"Version\"+1 WHERE \"Id\"=1";
                    else update = $"UPDATE `AuditChainHeads` SET `LastHash`={c.EventHash},`Version`=`Version`+1 WHERE `Id`=1";
                    await db.Database.ExecuteSqlInterpolatedAsync(update);
                }
                var before = await db.AuditLogs.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.EventHash, x.PreviousHash, x.CreatedAt, x.Summary }).ToListAsync();
                var appended = Event("Append after valid permutation"); db.AuditLogs.Add(appended); await db.SaveChangesAsync();
                Assert.Equal(c.EventHash, appended.PreviousHash);
                var retainedMaxId = before.Max(r => r.Id);
                var after = await db.AuditLogs.AsNoTracking().Where(x => x.Id <= retainedMaxId).OrderBy(x => x.Id)
                    .Select(x => new { x.Id, x.EventHash, x.PreviousHash, x.CreatedAt, x.Summary }).ToListAsync();
                Assert.Equal(before, after); await AssertGraphAsync(db, 5);
            }
            finally { await db.Database.EnsureDeletedAsync(); }
        }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Failure_during_hash_initialization_rolls_back_business_rows_audits_and_head()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            db.AuditLogs.Add(Event("Fault anchor")); await db.SaveChangesAsync();
            var hash = (await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash;
            var trigger = db.Database.IsNpgsql()
                ? "CREATE FUNCTION audit_test_reject_hash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.\"Action\"='REJECT_INIT' THEN RAISE EXCEPTION 'Injected audit initialization failure'; END IF; RETURN NEW; END $$; CREATE TRIGGER audit_test_reject_hash BEFORE UPDATE ON \"AuditLogs\" FOR EACH ROW EXECUTE FUNCTION audit_test_reject_hash();"
                : "CREATE TRIGGER audit_test_reject_hash BEFORE UPDATE ON `AuditLogs` FOR EACH ROW BEGIN IF NEW.`Action`='REJECT_INIT' THEN SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT='Injected audit initialization failure'; END IF; END";
            await db.Database.ExecuteSqlRawAsync(trigger);
            await using (var writer = SspRelationalTestDatabase.OpenExisting(db))
            {
                var normal = Event("First initialized row"); normal.Id = 1001;
                var rejected = Event("Fail the second initialization"); rejected.Id = 1002; rejected.Action = "REJECT_INIT";
                writer.AddRange(normal, rejected, new SystemSetting { Module = "AuditTest", SettingKey = "audit.initialization.rollback", Label = "Rollback witness", Value = "Must not commit" });
                await Assert.ThrowsAnyAsync<DbException>(() => writer.SaveChangesAsync());
            }
            Assert.Single(await db.AuditLogs.AsNoTracking().ToListAsync());
            Assert.False(await db.SystemSettings.AnyAsync(x => x.SettingKey == "audit.initialization.rollback"));
            Assert.Equal(hash, (await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);
            db.AuditLogs.Add(Event("Recovery after initialization failure")); await db.SaveChangesAsync(); await AssertChainAsync(db, 2);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Save_without_accepting_changes_initializes_hashes_and_remains_compatible_with_accept_then_append()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var audit = Event("Save false"); db.Add(audit); await db.SaveChangesAsync(false);
            Assert.Equal(EntityState.Added, db.Entry(audit).State); Assert.True(db.Entry(audit).Property(x => x.Id).CurrentValue > 0);
            Assert.Equal(audit.EventHash, (await db.AuditLogs.AsNoTracking().SingleAsync()).EventHash);
            db.ChangeTracker.AcceptAllChanges(); Assert.False(db.ChangeTracker.HasChanges());
            db.AuditLogs.Add(Event("Append after explicit acceptance")); await db.SaveChangesAsync(); await AssertChainAsync(db, 2);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static AuditLog LegacyEvent(string name, string previous)
    {
        var audit = Event(name); audit.CreatedAt = new DateTime(audit.CreatedAt.Ticks - audit.CreatedAt.Ticks % 10, DateTimeKind.Utc);
        audit.PreviousHash = previous; audit.EventHash = Hash(audit); return audit;
    }

    private static Task<int> InsertLegacyAsync(ApplicationDbContext db, AuditLog audit)
    {
        FormattableString sql;
        if (db.Database.IsNpgsql()) sql = $"INSERT INTO \"AuditLogs\" (\"ActorName\",\"Action\",\"Resource\",\"Summary\",\"CorrelationId\",\"CreatedAt\",\"IsSensitive\",\"PreviousHash\",\"EventHash\") VALUES ({audit.ActorName},{audit.Action},{audit.Resource},{audit.Summary},{audit.CorrelationId},{audit.CreatedAt},false,{audit.PreviousHash},{audit.EventHash})";
        else sql = $"INSERT INTO `AuditLogs` (`ActorName`,`Action`,`Resource`,`Summary`,`CorrelationId`,`CreatedAt`,`IsSensitive`,`PreviousHash`,`EventHash`) VALUES ({audit.ActorName},{audit.Action},{audit.Resource},{audit.Summary},{audit.CorrelationId},{audit.CreatedAt},false,{audit.PreviousHash},{audit.EventHash})";
        return db.Database.ExecuteSqlInterpolatedAsync(sql);
    }

    private static async Task AssertGraphAsync(ApplicationDbContext db, int expectedCount)
    {
        var events = await db.AuditLogs.AsNoTracking().ToListAsync(); Assert.Equal(expectedCount, events.Count);
        var current = Assert.Single(events.Where(x => x.PreviousHash is null)); var visited = new HashSet<long>();
        while (true)
        {
            Assert.True(visited.Add(current.Id)); Assert.Equal(Hash(current), current.EventHash);
            var children = events.Where(x => x.PreviousHash == current.EventHash).ToList();
            if (children.Count == 0) break;
            current = Assert.Single(children);
        }
        Assert.Equal(events.Count, visited.Count); Assert.Equal(current.EventHash, (await db.AuditChainHeads.AsNoTracking().SingleAsync()).LastHash);
    }
}
