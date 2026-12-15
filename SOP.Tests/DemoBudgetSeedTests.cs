using Microsoft.EntityFrameworkCore;
using SOPDB.Seeding;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Budget_demo_configuration_is_once_only_has_no_posting_and_preserves_an_existing_administrator_plan(bool existing)
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var company=await db.Companies.SingleAsync();company.Code="CMP0001";
        seed.ExpenseAccount.Code=DemoJournalScheduleSeedData.ExpenseAccountCode;
        var today=await BusinessDateClock.TodayAsync(db,seed.Branch.Id);
        var year=await db.FiscalYears.SingleAsync();var start=new DateOnly(today.Year,today.Month,1);
        if(!await db.FiscalPeriods.AnyAsync(x=>x.StartDate<=today&&x.EndDate>=today))
            db.FiscalPeriods.Add(new FiscalPeriod {FiscalYearId=year.Id,PeriodNo=today.Month,Name="Active demo month",StartDate=start,EndDate=start.AddMonths(1).AddDays(-1),
                Status=FiscalPeriodStatuses.Open,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id});
        db.SystemSettings.Add(new SystemSetting {Module="Setup",SettingKey="setup.mode",Label="Demo",Value="Demo"});await db.SaveChangesAsync();
        Guid? original=null;if(existing)original=(await PublishedBudgetAsync(db,seed,1000)).Id;
        await DemoBudgetSeedData.EnsureAsync(db);await DemoBudgetSeedData.EnsureAsync(db);
        var budget=await db.BudgetVersions.SingleAsync();Assert.Equal(BudgetStatuses.Published,budget.Status);
        Assert.Equal(existing?1000m:10000000m,(await db.BudgetLines.SingleAsync()).PlannedAmount);
        if(existing)Assert.Equal(original,budget.Id);else Assert.Equal(DemoBudgetSeedData.Code,budget.Code);
        Assert.Single(await db.AuditLogs.Where(x=>x.Action=="DEMO_BUDGET_CONFIGURATION").ToArrayAsync());
        Assert.Equal(existing?"SkippedExistingPlan":"Prepared",(await db.SystemSettings.SingleAsync(x=>x.SettingKey==DemoBudgetSeedData.UpgradeKey)).Value);
        Assert.Empty(await db.JournalEntries.ToArrayAsync());Assert.Empty(await db.BudgetCommitments.ToArrayAsync());Assert.Empty(await db.BudgetCommitmentEvents.ToArrayAsync());
    }
}
