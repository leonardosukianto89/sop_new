using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Seeding;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Fx_demo_seeding_creates_only_Draft_sources_and_preserves_later_cancellation()
    {
        await using var db=CreateDatabase();var seed=await FxSeedAsync(db,configure:false);var today=await BusinessDateClock.TodayAsync(db,seed.Core.Branch.Id);
        var year=await db.FiscalYears.SingleAsync();var start=new DateOnly(today.Year,today.Month,1);
        db.FiscalPeriods.Add(new(){FiscalYearId=year.Id,PeriodNo=today.Month,Name="Current demo month",StartDate=start,EndDate=start.AddMonths(1).AddDays(-1),
            Status=FiscalPeriodStatuses.Open,CreatedBy=seed.Core.User.Id,UpdatedBy=seed.Core.User.Id});
        db.SystemSettings.Add(new SystemSetting{Module="Setup",SettingKey="setup.mode",Label="Demo",Value="Demo"});await db.SaveChangesAsync();
        await DemoFxSeedData.EnsureAsync(db);await DemoFxSeedData.EnsureAsync(db);
        var sources=await db.ForeignCurrencyOpenings.OrderBy(x=>x.Side).ToArrayAsync();Assert.Equal(2,sources.Length);
        Assert.Empty(await db.OpenItems.ToArrayAsync());Assert.Empty(await db.OpenItemSettlementEvents.ToArrayAsync());
        Assert.All(await db.JournalEntries.ToArrayAsync(),x=>Assert.Equal(JournalEntryStatuses.Draft,x.Status));
        Assert.Single(await db.FxFinanceConfigurations.ToArrayAsync());Assert.Single(await db.AuditLogs.Where(x=>x.Action=="DEMO_FX_CONFIGURATION").ToArrayAsync());
        var journal=await db.JournalEntries.SingleAsync(x=>x.Id==sources[0].JournalEntryId);
        Assert.True((await Service(db).CancelAsync(journal.Id,journal.Version,Principal(seed.Core.User))).Succeeded);
        await DemoFxSeedData.EnsureAsync(db);Assert.Equal(JournalEntryStatuses.Cancelled,(await db.JournalEntries.SingleAsync(x=>x.Id==journal.Id)).Status);
        Assert.Equal(2,await db.JournalEntries.CountAsync());Assert.Empty(await db.OpenItems.ToArrayAsync());
    }

    [Fact]
    public async Task Fx_snapshot_cannot_post_after_a_settlement_changes_its_exposure()
    {
        await using var db=CreateDatabase();var seed=await FxSeedAsync(db);var user=Principal(seed.Core.User);var fx=Fx(db);
        var opening=await fx.CreateOpeningAsync(new(seed.Core.Branch.Id,seed.Core.Partner.Id,"AR",seed.Foreign.Id,new(2026,7,10),new(2026,7,30),100,seed.InitialRate.Id,"Monetary exposure used by stale preview test",Guid.NewGuid()),user);
        Assert.True(opening.Succeeded,opening.Error);await FxPostAsync(db,opening.JournalId!.Value,seed.Core.User);
        var preview=await fx.PreviewAsync(new(seed.Core.Branch.Id,seed.Foreign.Id,new(2026,7,11),seed.ClosingRate.Id,Guid.NewGuid()),user);Assert.True(preview.Succeeded,preview.Error);
        var run=await db.FxValuationRuns.SingleAsync();var draft=await fx.GenerateJournalAsync(new(run.Id,run.Version,Guid.NewGuid()),user);Assert.True(draft.Succeeded,draft.Error);
        var journal=await db.JournalEntries.SingleAsync(x=>x.Id==draft.JournalId);var journals=Service(db);
        Assert.True((await journals.SubmitAsync(journal.Id,journal.Version,user)).Succeeded);Assert.True((await journals.ApproveAsync(journal.Id,journal.Version,user)).Succeeded);
        var payments=FxPayments(db);var created=await payments.CreateAsync(new(PaymentDirections.Inbound,seed.Core.Branch.Id,seed.Core.Partner.Id,seed.Foreign.Id,seed.Method.Id,seed.ForeignCash.Id,null,
            new(2026,7,11),new(2026,7,11),20,16000,null,null,"stale-fx-cash"),user);Assert.True(created.Succeeded,string.Join(";",created.Errors!));
        var payment=await db.Payments.SingleAsync();var item=await db.OpenItems.SingleAsync();
        Assert.True((await payments.AddAllocationAsync(new(payment.Id,item.Id,20,0,0,0,16000,null,BaseVersion:payment.Version),user)).Succeeded);
        Assert.True((await payments.SubmitAsync(payment.Id,payment.Version,user)).Succeeded);Assert.True((await payments.ApproveAsync(payment.Id,payment.Version,user)).Succeeded);
        Assert.True((await payments.PostAsync(payment.Id,payment.Version,user)).Succeeded);
        var error=await Assert.ThrowsAsync<OperationalPostingException>(()=>journals.PostAsync(journal.Id,journal.Version,user));Assert.Contains("changed after",error.Message);
    }

    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Fx_native_competing_snapshots_and_late_audit_fault_do_not_duplicate_or_partially_post()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await FxSeedAsync(db);var user=Principal(seed.Core.User);var fx=DomainIntegrationEventAssertions.Atomic<IFxValuationService>(db,Fx(db));
            var opening=await fx.CreateOpeningAsync(new(seed.Core.Branch.Id,seed.Core.Partner.Id,"AR",seed.Foreign.Id,new(2026,7,10),new(2026,7,30),100,seed.InitialRate.Id,"Native monetary source rollback test",Guid.NewGuid()),user);Assert.True(opening.Succeeded,opening.Error);
            var journal=await db.JournalEntries.SingleAsync(x=>x.Id==opening.JournalId);var journals=DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(db,Service(db));
            Assert.True((await journals.SubmitAsync(journal.Id,journal.Version,user)).Succeeded);Assert.True((await journals.ApproveAsync(journal.Id,journal.Version,user)).Succeeded);
            var version=journal.Version;var auditCount=await db.AuditLogs.CountAsync();
            await using(var failing=SspRelationalTestDatabase.OpenExisting(db,new FailFxSourceAudit()))
                await Assert.ThrowsAsync<InvalidOperationException>(()=>DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(failing,Service(failing)).PostAsync(journal.Id,version,user));
            db.ChangeTracker.Clear();Assert.Empty(await db.OpenItems.ToArrayAsync());Assert.Equal(JournalEntryStatuses.Approved,(await db.JournalEntries.SingleAsync(x=>x.Id==journal.Id)).Status);Assert.Equal(auditCount,await db.AuditLogs.CountAsync());
            Assert.True((await journals.PostAsync(journal.Id,version,user)).Succeeded);
            var drafts=new List<JournalEntry>();
            for(var i=0;i<2;i++)
            {
                var preview=await fx.PreviewAsync(new(seed.Core.Branch.Id,seed.Foreign.Id,new(2026,7,11),seed.ClosingRate.Id,Guid.NewGuid()),user);Assert.True(preview.Succeeded,preview.Error);
                var run=await db.FxValuationRuns.SingleAsync(x=>x.Id==preview.Id);var generated=await fx.GenerateJournalAsync(new(run.Id,run.Version,Guid.NewGuid()),user);Assert.True(generated.Succeeded,generated.Error);
                var entry=await db.JournalEntries.SingleAsync(x=>x.Id==generated.JournalId);Assert.True((await journals.SubmitAsync(entry.Id,entry.Version,user)).Succeeded);Assert.True((await journals.ApproveAsync(entry.Id,entry.Version,user)).Succeeded);drafts.Add(entry);
            }
            await using var one=SspRelationalTestDatabase.OpenExisting(db);await using var two=SspRelationalTestDatabase.OpenExisting(db);
            var results=await Task.WhenAll(DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(one,Service(one)).PostAsync(drafts[0].Id,drafts[0].Version,user),
                DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(two,Service(two)).PostAsync(drafts[1].Id,drafts[1].Version,user));
            Assert.Equal(1,results.Count(x=>x.Succeeded));Assert.Contains("changed after",results.Single(x=>!x.Succeeded).Errors!.Single());
            db.ChangeTracker.Clear();Assert.Equal(1650000,await FxControlAsync(db,(await db.ForeignCurrencyOpenings.SingleAsync()).ControlAccountId,"AR",new(2026,7,11)));
            Assert.Equal(1,await db.JournalEntries.CountAsync(x=>x.SourceType==JournalEntrySources.Operational&&x.Status==JournalEntryStatuses.Posted));
            Assert.Equal(1,await db.JournalEntries.CountAsync(x=>x.SourceType==JournalEntrySources.Operational&&x.Status==JournalEntryStatuses.Approved));
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }
    private sealed class FailFxSourceAudit:SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default)
        {
            if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action=="POST_MONETARY_OPENING"))throw new InvalidOperationException("Injected late monetary opening audit failure");
            return ValueTask.FromResult(result);
        }
    }
}
