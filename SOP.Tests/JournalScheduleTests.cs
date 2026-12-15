using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public void Schedule_fingerprint_ignores_database_decimal_scale_and_keeps_json_numbers()
    {
        var schedule=new JournalSchedule { FamilyId=Guid.NewGuid(),Code="SCALE",Name="Numeric snapshot",RevisionNo=1,BranchId=Guid.NewGuid(),CurrencyId=Guid.NewGuid(),
            StartDate=new(2026,7,10),EndDate=new(2026,12,10),Description="Stable numeric values",ReversalOffsetDays=0 };
        var account=Guid.NewGuid();
        var original=new JournalScheduleLine { LineNumber=1,FinanceAccountId=account,DebitAmount=100m,CreditAmount=0m,ExchangeRateSnapshot=1m };
        var restored=new JournalScheduleLine { LineNumber=1,FinanceAccountId=account,DebitAmount=100.0000m,CreditAmount=0.0000m,ExchangeRateSnapshot=1.00000000m };
        Assert.Equal(JournalScheduleSnapshot.Hash(schedule,[original]),JournalScheduleSnapshot.Hash(schedule,[restored]));
        using var json=System.Text.Json.JsonDocument.Parse(JournalScheduleSnapshot.Serialize(schedule,[restored]));
        Assert.Equal(System.Text.Json.JsonValueKind.Number,json.RootElement.GetProperty("Lines")[0].GetProperty("DebitAmount").ValueKind);
    }
    [Theory]
    [InlineData("Monthly", "2026-01-31", 1, "2026-02-28")]
    [InlineData("Monthly", "2026-01-31", 2, "2026-03-31")]
    [InlineData("Quarterly", "2026-01-31", 1, "2026-04-30")]
    [InlineData("Annual", "2024-02-29", 1, "2025-02-28")]
    [InlineData("Annual", "2024-02-29", 4, "2028-02-29")]
    [InlineData("Weekly", "2026-07-10", 3, "2026-07-31")]
    public void Schedule_calendar_preserves_its_original_anchor(string frequency, string start, int index, string expected)
    {
        var anchor = DateOnly.Parse(start);var date = JournalScheduleCalendar.Occurrence(anchor, frequency, index);
        Assert.Equal(DateOnly.Parse(expected), date);
        Assert.True(JournalScheduleCalendar.IsDue(anchor, new(2030,12,31), frequency, date));
        Assert.False(JournalScheduleCalendar.IsDue(anchor, new(2030,12,31), frequency, date.AddDays(1)));
    }

    [Theory]
    [InlineData(JournalScheduleKinds.Recurring)]
    [InlineData(JournalScheduleKinds.Accrual)]
    public async Task Schedule_generation_remains_draft_until_approval_and_retains_its_dated_correction(string kind)
    {
        await using var db = CreateDatabase();var seed = await SeedAsync(db);seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();
        var user=Principal(seed.User);var service=Schedules(db);var create=ScheduleCommand(seed,kind);
        var created=await service.CreateAsync(create,user);Assert.True(created.Succeeded,created.Error);
        Assert.Equal(created,await service.CreateAsync(create,user));Assert.Empty(await db.JournalEntries.ToArrayAsync());
        var header=await db.JournalSchedules.SingleAsync();var publish=new PublishJournalScheduleCommand(header.Id,header.Version,Guid.NewGuid());
        Assert.True((await service.PublishAsync(publish,user)).Succeeded);Assert.True((await service.PublishAsync(publish,user)).Succeeded);
        var command=new GenerateScheduledJournalCommand(header.Id,header.Version,new(2026,7,10),Guid.NewGuid());
        var generated=await service.GenerateAsync(command,user);Assert.True(generated.Succeeded,generated.Error);
        Assert.Equal(generated,await service.GenerateAsync(command,user));
        Assert.Equal(generated,await service.GenerateAsync(command with { RequestId=Guid.NewGuid() },user));
        var occurrence=await db.JournalScheduleOccurrences.SingleAsync();var journal=await db.JournalEntries.SingleAsync();
        Assert.Equal(JournalEntryStatuses.Draft,journal.Status);Assert.Null(journal.PostedAt);Assert.Equal(occurrence.Id,journal.SourceId);
        Assert.Equal(2,await db.JournalEntryLines.CountAsync());Assert.Equal(100,journal.TotalDebit);Assert.Equal(100,journal.TotalCredit);
        Assert.Equal(kind==JournalScheduleKinds.Accrual?new DateOnly(2026,7,11):null,occurrence.ReversalDueDate);
        var normal=Service(db);Assert.True((await normal.SubmitAsync(journal.Id,journal.Version,user)).Succeeded);
        Assert.True((await normal.ApproveAsync(journal.Id,journal.Version,user)).Succeeded);Assert.Null(journal.PostedAt);
        Assert.True((await normal.PostAsync(journal.Id,journal.Version,user)).Succeeded);Assert.NotNull(journal.PostedAt);
        if(kind==JournalScheduleKinds.Accrual)
        {
            var reverse=new ReverseScheduledAccrualCommand(occurrence.Id,occurrence.Version,"Recognize the scheduled accrual correction",Guid.NewGuid());
            var reversed=await service.ReverseAccrualAsync(reverse,user);Assert.True(reversed.Succeeded,reversed.Error);
            Assert.Equal(reversed,await service.ReverseAccrualAsync(reverse,user));
            var correction=await db.JournalEntries.SingleAsync(x=>x.Id==reversed.JournalId);
            Assert.Equal(new DateOnly(2026,7,11),correction.PostingDate);Assert.Equal(journal.Id,correction.ReversalOfJournalEntryId);
            Assert.Equal(JournalEntryStatuses.Reversed,journal.Status);Assert.Equal(0,await db.JournalEntryLines.SumAsync(x=>x.BaseDebitAmount-x.BaseCreditAmount));
        }
        var view=await service.GetAsync(header.Id,user);Assert.NotNull(view);Assert.Single(view.Occurrences);
        Assert.Equal(header.PublishedSnapshotHash,JournalScheduleSnapshotHashFromOccurrence(occurrence));
    }

    [Fact]
    public async Task Schedule_draft_edit_archives_old_lines_and_published_revision_cannot_repeat_a_generated_day()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();
        var user=Principal(seed.User);var service=Schedules(db);var create=ScheduleCommand(seed,JournalScheduleKinds.Recurring);
        Assert.True((await service.CreateAsync(create,user)).Succeeded);var first=await db.JournalSchedules.SingleAsync();
        var update=new UpdateJournalScheduleCommand(first.Id,first.Version,first.CurrencyId,"Updated recurring definition",first.Kind,first.Frequency,
            first.StartDate,first.EndDate,first.ReversalOffsetDays,first.Description,create.Lines.Select(x=>x with { DebitAmount=x.DebitAmount*2,CreditAmount=x.CreditAmount*2 }).ToArray());
        Assert.True((await service.UpdateAsync(update,user)).Succeeded);Assert.Equal(4,await db.JournalScheduleLines.CountAsync());Assert.Equal(2,await db.JournalScheduleLines.CountAsync(x=>x.IsDeleted));
        Assert.False((await service.UpdateAsync(update,user)).Succeeded);
        Assert.True((await service.PublishAsync(new(first.Id,first.Version,Guid.NewGuid()),user)).Succeeded);
        var generated=await service.GenerateAsync(new(first.Id,first.Version,new(2026,7,10),Guid.NewGuid()),user);Assert.True(generated.Succeeded,generated.Error);
        var revised=await service.CreateAsync(create with { RequestId=Guid.NewGuid(), PreviousRevisionId=first.Id,Name="Second revision" },user);Assert.True(revised.Succeeded,revised.Error);
        var second=await db.JournalSchedules.SingleAsync(x=>x.Id==revised.Id);Assert.True((await service.PublishAsync(new(second.Id,second.Version,Guid.NewGuid()),user)).Succeeded);
        Assert.Equal(JournalScheduleStatuses.Retired,first.Status);Assert.Equal(2,second.RevisionNo);
        var repeated=await service.GenerateAsync(new(second.Id,second.Version,new(2026,7,10),Guid.NewGuid()),user);
        Assert.Equal(generated.JournalId,repeated.JournalId);Assert.Single(await db.JournalScheduleOccurrences.ToArrayAsync());Assert.Single(await db.JournalEntries.ToArrayAsync());
        var line=await db.JournalScheduleLines.SingleAsync(x=>x.JournalScheduleId==second.Id&&!x.IsDeleted&&x.LineNumber==1);line.DebitAmount=999;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }

    [Fact]
    public async Task Schedule_rejects_unbalanced_control_account_and_future_generation_before_creating_a_journal()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();
        var user=Principal(seed.User);var service=Schedules(db);var create=ScheduleCommand(seed,JournalScheduleKinds.Accrual);
        Assert.False((await service.CreateAsync(create with { Lines=[create.Lines[0],create.Lines[1] with { CreditAmount=99 }] },user)).Succeeded);
        Assert.Empty(await db.JournalSchedules.ToArrayAsync());
        var control=new FinanceAccount { Code="SCH-CONTROL",AccountNumber="1198",Name="Source-controlled test account",
            AccountTypeId=seed.ExpenseAccount.AccountTypeId,AccountSubtypeId=seed.ExpenseAccount.AccountSubtypeId,
            NormalBalance=seed.ExpenseAccount.NormalBalance,CurrencyId=seed.Currency.Id,IsPostable=true,
            IsControlAccount=true,AllowManualJournal=false,Status=FinanceAccountStatuses.Active,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id };
        db.FinanceAccounts.Add(control);await db.SaveChangesAsync();
        Assert.False((await service.CreateAsync(create with { Lines=[create.Lines[0] with { FinanceAccountId=control.Id },create.Lines[1]] },user)).Succeeded);
        var future=create with { StartDate=new(2030,7,10),EndDate=new(2030,12,10),RequestId=Guid.NewGuid() };
        Assert.True((await service.CreateAsync(future,user)).Succeeded);var header=await db.JournalSchedules.SingleAsync();
        Assert.True((await service.PublishAsync(new(header.Id,header.Version,Guid.NewGuid()),user)).Succeeded);
        Assert.False((await service.GenerateAsync(new(header.Id,header.Version,future.StartDate,Guid.NewGuid()),user)).Succeeded);
        Assert.Empty(await db.JournalEntries.ToArrayAsync());Assert.Empty(await db.JournalScheduleOccurrences.ToArrayAsync());
    }

    [Fact]
    public async Task Schedule_accrual_retains_its_planned_date_when_a_closed_period_requires_a_later_correction()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();
        var year=await db.FiscalYears.SingleAsync();
        db.FiscalPeriods.AddRange(new FiscalPeriod { FiscalYearId=year.Id,PeriodNo=8,Name="August closed",StartDate=new(2026,8,1),EndDate=new(2026,8,31),
                Status=FiscalPeriodStatuses.HardClosed,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id,HardClosedBy=seed.User.Id,HardClosedAt=DateTime.UtcNow },
            new FiscalPeriod { FiscalYearId=year.Id,PeriodNo=9,Name="September open",StartDate=new(2026,9,1),EndDate=new(2026,9,30),Status=FiscalPeriodStatuses.Open,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id });
        await db.SaveChangesAsync();var user=Principal(seed.User);var service=Schedules(db);
        var create=ScheduleCommand(seed,JournalScheduleKinds.Accrual) with { EndDate=new(2026,7,10),ReversalOffsetDays=23 };
        Assert.True((await service.CreateAsync(create,user)).Succeeded);var header=await db.JournalSchedules.SingleAsync();
        Assert.True((await service.PublishAsync(new(header.Id,header.Version,Guid.NewGuid()),user)).Succeeded);
        var generated=await service.GenerateAsync(new(header.Id,header.Version,create.StartDate,Guid.NewGuid()),user);Assert.True(generated.Succeeded,generated.Error);
        var journal=await db.JournalEntries.SingleAsync();var normal=Service(db);
        Assert.True((await normal.SubmitAsync(journal.Id,journal.Version,user)).Succeeded);Assert.True((await normal.ApproveAsync(journal.Id,journal.Version,user)).Succeeded);
        Assert.True((await normal.PostAsync(journal.Id,journal.Version,user)).Succeeded);var occurrence=await db.JournalScheduleOccurrences.SingleAsync();
        Assert.Equal(new DateOnly(2026,8,2),occurrence.ReversalDueDate);
        var command=new ReverseScheduledAccrualCommand(occurrence.Id,occurrence.Version,"Use the next authorized open accounting period",Guid.NewGuid());
        Assert.False((await service.ReverseAccrualAsync(command,user)).Succeeded);Assert.Single(await db.JournalEntries.ToArrayAsync());
        var corrected=await service.ReverseAccrualAsync(command with { RequestId=Guid.NewGuid(),ReversalDate=new(2026,9,1) },user);
        Assert.True(corrected.Succeeded,corrected.Error);Assert.Equal(new DateOnly(2026,8,2),occurrence.ReversalDueDate);
        Assert.Equal(new DateOnly(2026,9,1),(await db.JournalEntries.SingleAsync(x=>x.Id==corrected.JournalId)).PostingDate);
    }

    [ScratchDatabaseFact, Trait("Category","Relational")]
    public async Task Schedule_native_generation_rolls_back_a_late_audit_failure_and_competing_requests_create_one_draft()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await SeedAsync(db);seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();var user=Principal(seed.User);
            var service=DomainIntegrationEventAssertions.Atomic<IJournalScheduleService>(db,Schedules(db));
            var created=await service.CreateAsync(ScheduleCommand(seed,JournalScheduleKinds.Accrual),user);Assert.True(created.Succeeded,created.Error);
            var header=await db.JournalSchedules.SingleAsync();Assert.True((await service.PublishAsync(new(header.Id,header.Version,Guid.NewGuid()),user)).Succeeded);
            var auditCount=await db.AuditLogs.CountAsync();var headerId=header.Id;var headerVersion=header.Version;
            await using(var failing=SspRelationalTestDatabase.OpenExisting(db,new FailScheduledGenerationAudit()))
                await Assert.ThrowsAsync<InvalidOperationException>(()=>DomainIntegrationEventAssertions.Atomic<IJournalScheduleService>(failing,Schedules(failing))
                    .GenerateAsync(new(headerId,headerVersion,new(2026,7,10),Guid.NewGuid()),user));
            db.ChangeTracker.Clear();Assert.Empty(await db.JournalEntries.ToArrayAsync());Assert.Empty(await db.JournalEntryLines.ToArrayAsync());
            Assert.Empty(await db.JournalScheduleOccurrences.ToArrayAsync());Assert.Equal(auditCount,await db.AuditLogs.CountAsync());
            await using var one=SspRelationalTestDatabase.OpenExisting(db);await using var two=SspRelationalTestDatabase.OpenExisting(db);
            var results=await Task.WhenAll(DomainIntegrationEventAssertions.Atomic<IJournalScheduleService>(one,Schedules(one)).GenerateAsync(new(headerId,headerVersion,new(2026,7,10),Guid.NewGuid()),user),
                DomainIntegrationEventAssertions.Atomic<IJournalScheduleService>(two,Schedules(two)).GenerateAsync(new(headerId,headerVersion,new(2026,7,10),Guid.NewGuid()),user));
            Assert.All(results,x=>Assert.True(x.Succeeded,x.Error));Assert.Equal(results[0].JournalId,results[1].JournalId);
            Assert.Single(await db.JournalScheduleOccurrences.ToArrayAsync());var journal=await db.JournalEntries.SingleAsync();
            Assert.Equal("GL00001",journal.Number);Assert.Equal(JournalEntryStatuses.Draft,journal.Status);Assert.Null(journal.PostedAt);
            Assert.Equal(2,await db.JournalEntryLines.CountAsync());Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.Action=="GENERATE_SCHEDULED_JOURNAL"));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category","Relational")]
    public async Task Schedule_native_demo_definitions_add_only_zero_posting_configuration_once_and_preserve_retirement()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await SeedAsync(db);seed.User.IsBuiltinAdmin=true;
            var company=await db.Companies.SingleAsync();company.Code="CMP0001";
            db.FinanceAccountTypes.Add(new FinanceAccountType { Code="SCH-LIABILITY",Name="Liabilities",SystemType="Liability",NormalBalance="Credit",IsActive=true,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id });
            db.FinanceAccountSubtypes.Add(new FinanceAccountSubtype { Code="SCH-LEGACY-EMPTY",Name="Legacy empty behavior",AccountTypeId=seed.ExpenseAccount.AccountTypeId,SystemBehaviorKey="",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id });
            db.SystemSettings.Add(new SystemSetting { Module="Setup",SettingKey="setup.mode",Label="Demo mode",Value="Demo" });
            await db.SaveChangesAsync();var before=await db.FinanceAccounts.CountAsync();
            await SOPDB.Seeding.DemoJournalScheduleSeedData.EnsureAsync(db);
            Assert.Equal(before+2,await db.FinanceAccounts.CountAsync());Assert.Equal(2,await db.JournalSchedules.CountAsync(x=>x.Status==JournalScheduleStatuses.Published));
            Assert.Equal(4,await db.JournalScheduleLines.CountAsync());Assert.Empty(await db.JournalEntries.ToArrayAsync());Assert.Empty(await db.JournalScheduleOccurrences.ToArrayAsync());
            Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.Action=="DEMO_JOURNAL_SCHEDULE_CONFIGURATION"));
            var template=await db.JournalSchedules.FirstAsync();var user=Principal(seed.User);
            Assert.True((await Schedules(db).RetireAsync(new(template.Id,template.Version,"Administrator intentionally retired this example"),user)).Succeeded);
            await SOPDB.Seeding.DemoJournalScheduleSeedData.EnsureAsync(db);
            Assert.Equal(before+2,await db.FinanceAccounts.CountAsync());Assert.Equal(2,await db.JournalSchedules.CountAsync());Assert.Equal(JournalScheduleStatuses.Retired,template.Status);
            Assert.Empty(await db.JournalEntries.ToArrayAsync());Assert.Equal(1,await db.AuditLogs.CountAsync(x=>x.Action=="DEMO_JOURNAL_SCHEDULE_CONFIGURATION"));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class FailScheduledGenerationAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
        {
            if(eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action=="GENERATE_SCHEDULED_JOURNAL"))
                throw new InvalidOperationException("Injected scheduled journal generation audit failure");
            return ValueTask.FromResult(result);
        }
    }

    private static JournalScheduleService Schedules(ApplicationDbContext db) => new(db,new AllowAllPermissionChecker(),Service(db),new TransactionNumberService(db),new AuditService(db));
    private static CreateJournalScheduleCommand ScheduleCommand(SeedState seed,string kind) => new(seed.Branch.Id,seed.Currency.Id,
        "Scheduled operating expense",kind,JournalScheduleFrequencies.Monthly,new(2026,7,10),new(2026,12,10),1,"Recurring or reversing operating expense",
        [new(seed.ExpenseAccount.Id,null,100,0,1,"Expense recognition"),new(seed.CashAccount.Id,null,0,100,1,"Offset")],Guid.NewGuid());
    private static string JournalScheduleSnapshotHashFromOccurrence(JournalScheduleOccurrence occurrence) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(occurrence.DefinitionSnapshotJson)));
}
