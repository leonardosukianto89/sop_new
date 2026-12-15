using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Reporting;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Reversing_a_consumed_commitment_from_a_retired_plan_restores_capacity_reservation_in_the_current_plan()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var old=await PublishedBudgetAsync(db,seed,1000);
        var line=await db.BudgetLines.SingleAsync();var service=Budgets(db);
        Assert.True((await service.ReserveAsync(new(line.Id,new(2026,7,10),600,"Spending intent in original plan",Guid.NewGuid()),user)).Succeeded);
        var commitment=await db.BudgetCommitments.SingleAsync();
        var draft=await service.GenerateJournalAsync(new(commitment.Id,commitment.Version,new(2026,7,12),600,seed.CashAccount.Id,"Consume the original commitment",Guid.NewGuid()),user);Assert.True(draft.Succeeded,draft.Error);
        await BudgetPostAsync(db,seed,draft.JournalId!.Value);
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==7);
        var created=await service.CreateAsync(new(seed.Branch.Id,period.FiscalYearId,"Replacement plan",BudgetControlModes.Hard,[new(period.Id,seed.ExpenseAccount.Id,null,2000)],Guid.NewGuid(),old.Id),user);Assert.True(created.Succeeded,created.Error);
        var current=await db.BudgetVersions.SingleAsync(x=>x.Id==created.Id);Assert.True((await service.PublishAsync(new(current.Id,current.Version,Guid.NewGuid()),user)).Succeeded);
        var journal=await db.JournalEntries.SingleAsync(x=>x.Id==draft.JournalId);
        var reversed=await Service(db).ReverseAsync(new(journal.Id,journal.Version,new(2026,7,20),"Correct original revision's expense"),user);Assert.True(reversed.Succeeded,string.Join(" ",reversed.Errors??[]));
        var after=(await service.GetAsync(current.Id,new(2026,7,20),user))!;
        Assert.Equal((0m,600m,1400m),(after.Lines[0].Actual,after.Lines[0].Reserved,after.Lines[0].Available));
        Assert.True((await service.ReleaseAsync(new(commitment.Id,commitment.Version,new(2026,7,20),600,"Cancel restored original spending intent",Guid.NewGuid()),user)).Succeeded);
        Assert.Equal(2000,(await service.GetAsync(current.Id,new(2026,7,20),user))!.Lines[0].Available);
    }

    [Fact]
    public async Task Budget_report_uses_dated_reservation_and_actual_balances_and_retains_numeric_export_values()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);
        var budget=await PublishedBudgetAsync(db,seed,1000);var line=await db.BudgetLines.SingleAsync();var service=Budgets(db);
        var reserve=await service.ReserveAsync(new(line.Id,new(2026,7,10),600,"Dated budget report spending",Guid.NewGuid()),user);Assert.True(reserve.Succeeded,reserve.Error);
        var commitment=await db.BudgetCommitments.SingleAsync();var generated=await service.GenerateJournalAsync(new(commitment.Id,commitment.Version,new(2026,7,12),400,seed.CashAccount.Id,"Partial expense for report",Guid.NewGuid()),user);Assert.True(generated.Succeeded,generated.Error);
        await BudgetPostAsync(db,seed,generated.JournalId!.Value);var reports=new FinancialReports(db,new AllowAllPermissionChecker());
        var early=await reports.RunAsync(new("budget-actual",new(2026,7,1),new(2026,7,11),seed.Branch.Id,null,budget.Id),user);
        Assert.Equal(0m,early.Rows.Single()["Actual"]);Assert.Equal(600m,early.Rows.Single()["Reserved"]);Assert.Equal(400m,early.Rows.Single()["Available"]);
        var posted=await reports.RunAsync(new("budget-actual",new(2026,7,1),new(2026,7,12),seed.Branch.Id,null,budget.Id),user,export:true);
        var row=posted.Rows.Single();Assert.Equal(400m,Assert.IsType<decimal>(row["Actual"]));Assert.Equal(200m,row["Reserved"]);Assert.Equal(400m,row["Available"]);Assert.Equal(40m,row["Actual percent"]);
        Assert.Equal(budget.Id,row["BudgetVersionId"]);Assert.Contains("As Of",posted.Columns);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>reports.RunAsync(new("budget-actual",new(2026,7,1),new(2026,7,12),seed.Branch.Id,seed.Department.Id,budget.Id),user));
    }

    [Fact]
    public async Task Budget_report_can_select_a_retired_revision_without_replacing_its_approved_plan_amount()
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);var user=Principal(seed.User);var original=await PublishedBudgetAsync(db,seed,1000);
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==7);var service=Budgets(db);
        var created=await service.CreateAsync(new(seed.Branch.Id,period.FiscalYearId,"Revised plan",BudgetControlModes.Hard,[new(period.Id,seed.ExpenseAccount.Id,null,2000)],Guid.NewGuid(),original.Id),user);Assert.True(created.Succeeded,created.Error);
        var next=await db.BudgetVersions.SingleAsync(x=>x.Id==created.Id);Assert.True((await service.PublishAsync(new(next.Id,next.Version,Guid.NewGuid()),user)).Succeeded);
        Assert.Equal(BudgetStatuses.Retired,original.Status);
        var reports=new FinancialReports(db,new AllowAllPermissionChecker());
        var old=await reports.RunAsync(new("budget-actual",new(2026,7,1),new(2026,7,12),seed.Branch.Id,null,original.Id),user);
        var current=await reports.RunAsync(new("budget-actual",new(2026,7,1),new(2026,7,12),seed.Branch.Id),user);
        Assert.Equal(1000m,old.Rows.Single()["Planned"]);Assert.Equal(1,old.Rows.Single()["Revision"]);
        Assert.Equal(2000m,current.Rows.Single()["Planned"]);Assert.Equal(2,current.Rows.Single()["Revision"]);
    }
}
