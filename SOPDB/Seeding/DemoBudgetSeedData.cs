using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Seeding;

/// <summary>A one-time, zero-posting plan; existing administrator budgets remain authoritative.</summary>
public static class DemoBudgetSeedData
{
    public const string UpgradeKey = "demo.budget.configuration.20261105";
    public const string Code = "BUD-DEMO-OPERATING";
    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == UpgradeKey, token)) return;
        var actor = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        var currency = await db.Currencies.SingleOrDefaultAsync(x => x.CurrencyCode == "IDR" && x.IsActive && !x.IsDeleted, token);
        if (actor is null || currency is null) return;
        var branch = await db.Branches.Where(x => x.IsActive && db.Companies.Any(c => c.Id == x.CompanyId && c.Code == "CMP0001" && c.BaseCurrencyId == currency.Id))
            .OrderBy(x => x.Code).FirstOrDefaultAsync(token);
        var expense = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.Code == DemoJournalScheduleSeedData.ExpenseAccountCode &&
            !x.IsDeleted && x.IsPostable && x.Status == FinanceAccountStatuses.Active, token);
        if (branch is null || expense is null) return;
        var today = await BusinessDateClock.TodayAsync(db, branch.Id, token);
        var period = await db.FiscalPeriods.Where(x => !x.IsDeleted && x.StartDate <= today && x.EndDate >= today && x.Status == FiscalPeriodStatuses.Open &&
            db.FiscalYears.Any(y => y.Id == x.FiscalYearId && y.Status == FiscalYearStatuses.Open))
            .OrderBy(x => x.StartDate).FirstOrDefaultAsync(token);
        if (period is null) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(token) : null;
        var existing = await db.BudgetVersions.AnyAsync(x => x.Code == Code || x.BranchId == branch.Id && x.FiscalYearId == period.FiscalYearId && x.Status == BudgetStatuses.Published, token);
        var state = existing ? "SkippedExistingPlan" : "Prepared";
        BudgetVersion? budget = null;
        if (!existing)
        {
            var line = new BudgetLine { LineNumber = 1, FiscalPeriodId = period.Id, FinanceAccountId = expense.Id, PlannedAmount = 10000000 };
            if (await BudgetService.ActualAsync(db, branch.Id, line, period.StartDate, period.EndDate, token) > line.PlannedAmount) state = "SkippedExistingExpense";
            else
            {
                budget = new BudgetVersion { Code = Code, Name = "Demo operating expense budget", BranchId = branch.Id, FiscalYearId = period.FiscalYearId,
                    CurrencyId = currency.Id, ControlMode = BudgetControlModes.Hard, CreateRequestId = Guid.NewGuid(),
                    CreateRequestHash = BudgetService.Hash(new { UpgradeKey, Branch = branch.Id, Period = period.Id, Expense = expense.Id, Amount = line.PlannedAmount }),
                    CreatedBy = actor.Id, UpdatedBy = actor.Id };
                budget.FamilyId = budget.Id; budget.PublishedKey = budget.Id; line.BudgetVersionId = budget.Id;
                db.AddRange(budget, line); await db.SaveChangesAsync(token);
                budget.Status = BudgetStatuses.Published; budget.PublishedKey = Guid.Empty; budget.PublishedSnapshotHash = BudgetService.DefinitionHash(budget, [line]);
                budget.PublishRequestId = Guid.NewGuid(); budget.PublishRequestHash = BudgetService.Hash(new { UpgradeKey, Budget = budget.Id, budget.PublishedSnapshotHash });
                budget.PublishedAt = DateTime.UtcNow; budget.PublishedBy = actor.Id; budget.Version++;
                await db.SaveChangesAsync(token);
            }
        }
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = UpgradeKey, Label = "Demo budget configuration prepared", Value = state });
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.Id, ActorName = actor.FullName, Resource = PermissionResources.Setting, EntityId = UpgradeKey,
            Action = "DEMO_BUDGET_CONFIGURATION", Summary = state == "Prepared" ? "Added one published operating-expense plan without reservations, journals or financial posting." : "Preserved existing administrator budget configuration or expense history; no replacement plan was created.",
            AfterJson = JsonSerializer.Serialize(new { State = state, BudgetId = budget?.Id, BranchId = branch.Id, FiscalPeriodId = period.Id }) });
        await db.SaveChangesAsync(token); if (transaction is not null) await transaction.CommitAsync(token);
    }
}
