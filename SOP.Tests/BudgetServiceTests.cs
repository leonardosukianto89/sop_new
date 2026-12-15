using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities;
using Microsoft.AspNetCore.Identity;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Budget_native_competing_unlinked_postings_cannot_spend_the_same_remaining_capacity()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var budget=await PublishedBudgetAsync(db,seed,1000);var line=await db.BudgetLines.SingleAsync();
            var budgetService=DomainIntegrationEventAssertions.Atomic<IBudgetService>(db,Budgets(db));
            Assert.True((await budgetService.ReserveAsync(new(line.Id,new(2026,7,10),300,"Reserved intent protects remaining capacity",Guid.NewGuid()),user)).Succeeded);
            var first=await BudgetExpenseAsync(db,seed,400,new(2026,7,12));var second=await BudgetExpenseAsync(db,seed,400,new(2026,7,12));
            await using var one=SspRelationalTestDatabase.OpenExisting(db);await using var two=SspRelationalTestDatabase.OpenExisting(db);
            var results=await Task.WhenAll(DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(one,Service(one)).PostAsync(first.Id,first.Version,user),
                DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(two,Service(two)).PostAsync(second.Id,second.Version,user));
            Assert.Equal(1,results.Count(x=>x.Succeeded));Assert.Contains("budget",results.Single(x=>!x.Succeeded).Errors!.Single(),StringComparison.OrdinalIgnoreCase);
            db.ChangeTracker.Clear();
            Assert.Equal(1,await db.JournalEntries.CountAsync(x=>x.Status==JournalEntryStatuses.Posted));
            Assert.Equal(1,await db.JournalEntries.CountAsync(x=>x.Status==JournalEntryStatuses.Approved));
            Assert.Single(await db.BudgetPostingChecks.ToArrayAsync());
            Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.Action=="POST"&&x.Resource=="GENERAL_JOURNAL"));
            var state=(await budgetService.GetAsync(budget.Id,new(2026,7,12),user))!;
            Assert.Equal((400m,300m,300m),(state.Lines[0].Actual,state.Lines[0].Reserved,state.Lines[0].Available));
        }
        finally {await db.Database.EnsureDeletedAsync();}
    }

    [Fact]
    public async Task Budget_rejects_an_understated_actual_total_when_the_reader_has_only_owner_journal_scope()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var admin=Principal(seed.User);
        var hidden=await BudgetExpenseAsync(db,seed,400,new(2026,7,10));Assert.True((await Service(db).PostAsync(hidden.Id,hidden.Version,admin)).Succeeded);
        var owner=new ApplicationUser { Id=Guid.NewGuid(),UserName="budget.owner",NormalizedUserName="BUDGET.OWNER",FullName="Budget owner",Email="budget.owner@example.test",EmailCanonical="budget.owner@example.test",Status=UserStatuses.Active };
        var role=new ApplicationRole { Id=Guid.NewGuid(),Code="BUD-OWNER",Name="BUD-OWNER",NormalizedName="BUD-OWNER" };
        var master=new ApplicationRole { Id=Guid.NewGuid(),Code="BUD-MASTER",Name="BUD-MASTER",NormalizedName="BUD-MASTER" };
        db.AddRange(owner,role,master);db.UserRoles.AddRange(new IdentityUserRole<Guid> {UserId=owner.Id,RoleId=role.Id},new IdentityUserRole<Guid> {UserId=owner.Id,RoleId=master.Id});
        foreach(var action in new[]{"VIEW","CREATE","EDIT"})db.RolePermissions.Add(new RolePermission {RoleId=role.Id,Resource="GENERAL_JOURNAL",Action=action,IsAllowed=true});
        db.RolePermissions.Add(new RolePermission {RoleId=master.Id,Resource="BRANCH",Action="VIEW",IsAllowed=true});
        foreach(var r in new[]{role,master})foreach(var dimension in ScopeDimensions.All)
            db.UserRoleScopePolicies.Add(new UserRoleScopePolicy {UserId=owner.Id,RoleId=r.Id,DimensionType=dimension,
                ScopeMode=r.Id==role.Id&&dimension==ScopeDimensions.Ownership?ScopeModes.Own:ScopeModes.All});
        await db.SaveChangesAsync();var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==7);var service=Budgets(db);var reader=Principal(owner);
        var created=await service.CreateAsync(new(seed.Branch.Id,period.FiscalYearId,"Owner-readable plan",BudgetControlModes.Hard,[new(period.Id,seed.ExpenseAccount.Id,null,1000)],Guid.NewGuid()),reader);Assert.True(created.Succeeded,created.Error);
        var budget=await db.BudgetVersions.SingleAsync(x=>x.Id==created.Id);var published=await service.PublishAsync(new(budget.Id,budget.Version,Guid.NewGuid()),admin);Assert.True(published.Succeeded,published.Error);
        Assert.Single(await service.ListAsync(reader));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>service.GetAsync(budget.Id,new(2026,7,10),reader));
        Assert.Equal(400,(await service.GetAsync(budget.Id,new(2026,7,10),admin))!.Lines[0].Actual);
    }

    [ScratchDatabaseFact, Trait("Category","Relational")]
    public async Task Budget_native_racing_reservations_and_late_posting_fault_preserve_capacity_and_source_journal()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var budget=await PublishedBudgetAsync(db,seed,1000);var line=await db.BudgetLines.SingleAsync();
            Assert.Equal(budget.Id,(await Budgets(db).ListAsync(user)).Single().Id);
            await using var one=SspRelationalTestDatabase.OpenExisting(db);await using var two=SspRelationalTestDatabase.OpenExisting(db);
            var requests=new[]{new ReserveBudgetCommand(line.Id,new(2026,7,10),600,"Competing budget reservation one",Guid.NewGuid()),new ReserveBudgetCommand(line.Id,new(2026,7,10),600,"Competing budget reservation two",Guid.NewGuid())};
            var raced=await Task.WhenAll(DomainIntegrationEventAssertions.Atomic<IBudgetService>(one,Budgets(one)).ReserveAsync(requests[0],user),DomainIntegrationEventAssertions.Atomic<IBudgetService>(two,Budgets(two)).ReserveAsync(requests[1],user));
            Assert.Equal(1,raced.Count(x=>x.Succeeded));db.ChangeTracker.Clear();Assert.Single(await db.BudgetCommitments.ToArrayAsync());Assert.Single(await db.BudgetCommitmentEvents.ToArrayAsync());
            var commitment=await db.BudgetCommitments.SingleAsync();var service=DomainIntegrationEventAssertions.Atomic<IBudgetService>(db,Budgets(db));
            var generated=await service.GenerateJournalAsync(new(commitment.Id,commitment.Version,new(2026,7,12),400,seed.CashAccount.Id,"Approved partial budget realization",Guid.NewGuid()),user);Assert.True(generated.Succeeded,generated.Error);
            var journals=DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(db,Service(db));var journal=await db.JournalEntries.SingleAsync(x=>x.Id==generated.JournalId);
            Assert.True((await journals.SubmitAsync(journal.Id,journal.Version,user)).Succeeded);Assert.True((await journals.ApproveAsync(journal.Id,journal.Version,user)).Succeeded);
            var id=journal.Id;var version=journal.Version;var auditCount=await db.AuditLogs.CountAsync();
            await using(var failing=SspRelationalTestDatabase.OpenExisting(db,new FailBudgetPostingAudit()))
                await Assert.ThrowsAsync<InvalidOperationException>(()=>DomainIntegrationEventAssertions.Atomic<IGeneralJournalService>(failing,Service(failing)).PostAsync(id,version,user));
            db.ChangeTracker.Clear();Assert.Equal(JournalEntryStatuses.Approved,(await db.JournalEntries.SingleAsync(x=>x.Id==id)).Status);
            Assert.Equal(600,await db.BudgetCommitmentEvents.SumAsync(x=>x.ReservedDelta));Assert.Empty(await db.BudgetPostingChecks.ToArrayAsync());Assert.Equal(auditCount,await db.AuditLogs.CountAsync());
            Assert.True((await journals.PostAsync(id,version,user)).Succeeded);
            var view=(await service.GetAsync(budget.Id,new(2026,7,12),user))!;Assert.Equal((400m,200m,400m),(view.Lines[0].Actual,view.Lines[0].Reserved,view.Lines[0].Available));
            Assert.Single(await db.BudgetPostingChecks.ToArrayAsync());Assert.Equal(1,await db.BudgetCommitmentEvents.CountAsync(x=>x.Kind==BudgetEventKinds.Consumed));
            var snapshot=await db.BudgetPostingChecks.SingleAsync();snapshot.Planned=9000;await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class FailBudgetPostingAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
        {
            if(eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action=="POST"&&x.Entity.Resource=="GENERAL_JOURNAL"))
                throw new InvalidOperationException("Injected late budget journal audit failure");
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Budget_reservation_draft_posting_reversal_and_release_reconcile_at_each_cutoff()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var service=Budgets(db);
        var budget=await PublishedBudgetAsync(db,seed,1000);var line=await db.BudgetLines.SingleAsync();
        var reserve=new ReserveBudgetCommand(line.Id,new(2026,7,10),600,"Planned local operating expense",Guid.NewGuid());
        var held=await service.ReserveAsync(reserve,user);Assert.True(held.Succeeded,held.Error);Assert.Equal(held,await service.ReserveAsync(reserve,user));
        Assert.False((await service.ReserveAsync(reserve with {Amount=500,RequestId=Guid.NewGuid()},user)).Succeeded);
        var commitment=await db.BudgetCommitments.SingleAsync();
        var generate=new GenerateBudgetJournalCommand(commitment.Id,commitment.Version,new(2026,7,12),400,seed.CashAccount.Id,"Realize part of the commitment",Guid.NewGuid());
        var draft=await service.GenerateJournalAsync(generate,user);Assert.True(draft.Succeeded,draft.Error);Assert.Equal(draft,await service.GenerateJournalAsync(generate,user));
        Assert.False((await service.GenerateJournalAsync(generate with {BaseVersion=commitment.Version,Amount=250,RequestId=Guid.NewGuid()},user)).Succeeded);
        Assert.False((await service.ReleaseAsync(new(commitment.Id,commitment.Version,new(2026,7,12),300,"Cannot release funds claimed by a Draft",Guid.NewGuid()),user)).Succeeded);
        var before=(await service.GetAsync(budget.Id,new(2026,7,12),user))!;
        Assert.Equal((0m,600m,400m),(before.Lines[0].Actual,before.Lines[0].Reserved,before.Commitments[0].PendingDraftAmount));
        await BudgetPostAsync(db,seed,draft.JournalId!.Value);
        var posted=(await service.GetAsync(budget.Id,new(2026,7,12),user))!;
        Assert.Equal((400m,200m,400m),(posted.Lines[0].Actual,posted.Lines[0].Reserved,posted.Lines[0].Available));
        Assert.Equal(2,await db.BudgetCommitmentEvents.CountAsync());Assert.Single(await db.BudgetPostingChecks.ToArrayAsync());
        var journal=await db.JournalEntries.SingleAsync(x=>x.Id==draft.JournalId);
        var reversal=await Service(db).ReverseAsync(new(journal.Id,journal.Version,new(2026,7,20),"Restore the reservation after correction"),user);Assert.True(reversal.Succeeded,string.Join(" ",reversal.Errors??[]));
        var corrected=(await service.GetAsync(budget.Id,new(2026,7,20),user))!;
        Assert.Equal((0m,600m,400m),(corrected.Lines[0].Actual,corrected.Lines[0].Reserved,corrected.Lines[0].Available));
        Assert.Equal(400,(await service.GetAsync(budget.Id,new(2026,7,19),user))!.Lines[0].Actual);
        Assert.Equal(200,(await service.GetAsync(budget.Id,new(2026,7,19),user))!.Lines[0].Reserved);
        var release=await service.ReleaseAsync(new(commitment.Id,commitment.Version,new(2026,7,20),600,"Cancel the remaining spending intent",Guid.NewGuid()),user);Assert.True(release.Succeeded,release.Error);
        var final=(await service.GetAsync(budget.Id,new(2026,7,20),user))!;Assert.Equal((0m,0m,1000m),(final.Lines[0].Actual,final.Lines[0].Reserved,final.Lines[0].Available));
        Assert.Equal(4,await db.BudgetCommitmentEvents.CountAsync());Assert.Equal(2,await db.BudgetPostingChecks.CountAsync());
    }

    [Theory]
    [InlineData(BudgetControlModes.Hard)]
    [InlineData(BudgetControlModes.Warn)]
    public async Task Budget_control_applies_to_an_unlinked_journal_and_records_warn_exceptions(string mode)
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var budget=await PublishedBudgetAsync(db,seed,1000,mode);
        var line=await db.BudgetLines.SingleAsync();Assert.True((await Budgets(db).ReserveAsync(new(line.Id,new(2026,7,10),600,"Reserved spending intent",Guid.NewGuid()),user)).Succeeded);
        var draft=await BudgetExpenseAsync(db,seed,500,new(2026,7,12));
        if(mode==BudgetControlModes.Hard)
        {
            await Assert.ThrowsAsync<OperationalPostingException>(()=>Service(db).PostAsync(draft.Id,draft.Version,user));
            Assert.Equal(JournalEntryStatuses.Approved,(await db.JournalEntries.AsNoTracking().SingleAsync(x=>x.Id==draft.Id)).Status);
            Assert.Empty(await db.BudgetPostingChecks.AsNoTracking().ToArrayAsync());
        }
        else
        {
            Assert.True((await Service(db).PostAsync(draft.Id,draft.Version,user)).Succeeded);
            var check=await db.BudgetPostingChecks.SingleAsync();Assert.True(check.Exceeded);Assert.Equal(-100,check.AvailableAfter);
            Assert.Equal(500,(await Budgets(db).GetAsync(budget.Id,new(2026,7,12),user))!.Lines[0].Actual);
        }
    }

    [Fact]
    public async Task Budget_revision_cannot_hide_open_commitments_and_published_lines_are_immutable()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var service=Budgets(db);var old=await PublishedBudgetAsync(db,seed,1000);
        var line=await db.BudgetLines.SingleAsync();Assert.True((await service.ReserveAsync(new(line.Id,new(2026,7,10),500,"Keep this intent reserved",Guid.NewGuid()),user)).Succeeded);
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==7);var revised=await service.CreateAsync(new(seed.Branch.Id,period.FiscalYearId,"Revised operating plan",BudgetControlModes.Hard,
            [new(period.Id,seed.ExpenseAccount.Id,null,2000)],Guid.NewGuid(),old.Id),user);Assert.True(revised.Succeeded,revised.Error);
        var next=await db.BudgetVersions.SingleAsync(x=>x.Id==revised.Id);Assert.False((await service.PublishAsync(new(next.Id,next.Version,Guid.NewGuid()),user)).Succeeded);
        Assert.Equal(BudgetStatuses.Published,old.Status);Assert.Equal(BudgetStatuses.Draft,next.Status);
        line.PlannedAmount=9999;await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }

    [Fact]
    public async Task Budget_rejects_backdated_reservations_and_invalid_overlapping_dimensions()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var service=Budgets(db);var budget=await PublishedBudgetAsync(db,seed,1000);
        var line=await db.BudgetLines.SingleAsync();Assert.True((await service.ReserveAsync(new(line.Id,new(2026,7,15),100,"Later dated spending intent",Guid.NewGuid()),user)).Succeeded);
        Assert.False((await service.ReserveAsync(new(line.Id,new(2026,7,14),100,"Earlier spending intent",Guid.NewGuid()),user)).Succeeded);
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==7);
        var invalid=await service.CreateAsync(new(seed.Branch.Id,period.FiscalYearId,"Overlapping departments",BudgetControlModes.Hard,
            [new(period.Id,seed.ExpenseAccount.Id,null,1000),new(period.Id,seed.ExpenseAccount.Id,seed.Department.Id,1000)],Guid.NewGuid()),user);
        Assert.False(invalid.Succeeded);Assert.Single(await db.BudgetVersions.ToArrayAsync());
    }

    private static BudgetService Budgets(ApplicationDbContext db) => new(db,new AllowAllPermissionChecker(),Service(db),new TransactionNumberService(db),new AuditService(db));
    private static async Task<SeedState> BudgetSeedAsync(ApplicationDbContext db)
    {
        var seed=await SeedAsync(db);seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();return seed;
    }
    private static async Task<BudgetVersion> PublishedBudgetAsync(ApplicationDbContext db,SeedState seed,decimal amount,string mode=BudgetControlModes.Hard)
    {
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==7);var service=Budgets(db);var user=Principal(seed.User);
        var created=await service.CreateAsync(new(seed.Branch.Id,period.FiscalYearId,"Operating expense budget",mode,[new(period.Id,seed.ExpenseAccount.Id,null,amount)],Guid.NewGuid()),user);Assert.True(created.Succeeded,created.Error);
        var budget=await db.BudgetVersions.SingleAsync(x=>x.Id==created.Id);var result=await service.PublishAsync(new(budget.Id,budget.Version,Guid.NewGuid()),user);Assert.True(result.Succeeded,result.Error);return budget;
    }
    private static async Task BudgetPostAsync(ApplicationDbContext db,SeedState seed,Guid id)
    {
        var service=Service(db);var user=Principal(seed.User);var journal=await db.JournalEntries.SingleAsync(x=>x.Id==id);
        Assert.True((await service.SubmitAsync(id,journal.Version,user)).Succeeded);Assert.True((await service.ApproveAsync(id,journal.Version,user)).Succeeded);Assert.True((await service.PostAsync(id,journal.Version,user)).Succeeded);
    }
    private static async Task<JournalEntry> BudgetExpenseAsync(ApplicationDbContext db,SeedState seed,decimal amount,DateOnly date)
    {
        var service=Service(db);var user=Principal(seed.User);var draft=await service.CreateAsync(new(seed.Branch.Id,date,date,seed.Currency.Id,"Unlinked budget check","Expense outside a commitment",Guid.NewGuid().ToString()),user);
        Assert.True(draft.Succeeded);Assert.True((await service.AddLineAsync(new(draft.Id!.Value,seed.ExpenseAccount.Id,null,null,null,seed.Currency.Id,amount,0,1,"Expense"),user)).Succeeded);
        Assert.True((await service.AddLineAsync(new(draft.Id.Value,seed.CashAccount.Id,null,null,null,seed.Currency.Id,0,amount,1,"Cash"),user)).Succeeded);
        var journal=await db.JournalEntries.SingleAsync(x=>x.Id==draft.Id);Assert.True((await service.SubmitAsync(journal.Id,journal.Version,user)).Succeeded);Assert.True((await service.ApproveAsync(journal.Id,journal.Version,user)).Succeeded);return journal;
    }
}
