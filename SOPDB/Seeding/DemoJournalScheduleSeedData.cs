using System.Security.Cryptography;
using System.Text;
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

/// <summary>One-time, zero-posting demo definitions. Existing administrator configuration is never reset.</summary>
public static class DemoJournalScheduleSeedData
{
    public const string UpgradeKey = "demo.journal.schedules.20261105";
    public const string ExpenseAccountCode = "ACC-DEMO-SCHEDULE-EXP";
    public const string AccrualAccountCode = "ACC-DEMO-SCHEDULE-ACCRUAL";
    public const string RecurringCode = "JST-DEMO-RECURRING";
    public const string AccrualCode = "JST-DEMO-ACCRUAL";

    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == UpgradeKey, token)) return;
        var actor = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        var currency = await db.Currencies.SingleOrDefaultAsync(x => x.CurrencyCode == "IDR" && x.IsActive && !x.IsDeleted, token);
        if (actor is null || currency is null) return;
        var branch = await db.Branches.Where(x => x.IsActive && db.Companies.Any(c => c.Id == x.CompanyId && c.Code == "CMP0001" && c.BaseCurrencyId == currency.Id))
            .OrderBy(x => x.Code).FirstOrDefaultAsync(token);
        var expense = await db.FinanceAccountTypes.Where(x => x.SystemType == "Expense" && x.IsActive).OrderBy(x => x.Code).FirstOrDefaultAsync(token);
        var liability = await db.FinanceAccountTypes.Where(x => x.SystemType == "Liability" && x.IsActive).OrderBy(x => x.Code).FirstOrDefaultAsync(token);
        if (actor is null || currency is null || branch is null || expense is null || liability is null) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(token) : null;
        var created = new List<object>();
        async Task<FinanceAccount> Account(string code, string number, string name, FinanceAccountType type)
        {
            var behavior = code == ExpenseAccountCode ? "DEMO_SCHEDULE_EXPENSE" : "DEMO_SCHEDULE_ACCRUAL";
            if (await db.FinanceAccounts.AnyAsync(x => x.Code == code || x.AccountNumber == number, token) || await db.FinanceAccountSubtypes.AnyAsync(x => x.Code == code || x.SystemBehaviorKey == behavior, token))
                throw new InvalidOperationException("Review the existing demo schedule account configuration before applying this upgrade.");
            var subtype = new FinanceAccountSubtype { Code = code, Name = name, SystemBehaviorKey = behavior, AccountTypeId = type.Id, CreatedBy = actor.Id, UpdatedBy = actor.Id };
            var account = new FinanceAccount { Code = code, AccountNumber = number, Name = name, AccountTypeId = type.Id, AccountSubtypeId = subtype.Id,
                NormalBalance = type.NormalBalance, CurrencyId = currency.Id, IsPostable = true, AllowManualJournal = true,
                Status = FinanceAccountStatuses.Active, CreatedBy = actor.Id, UpdatedBy = actor.Id };
            db.AddRange(subtype, account); created.Add(new { Kind = "FinanceAccount", account.Id, account.Code, account.AccountNumber }); return account;
        }
        var debit = await Account(ExpenseAccountCode, "6988", "Demo scheduled operating expense", expense);
        var credit = await Account(AccrualAccountCode, "2388", "Demo accrued operating expense", liability);
        await db.SaveChangesAsync(token);
        var today = await BusinessDateClock.TodayAsync(db, branch.Id, token);
        var anchor = today.AddDays(-2);
        if (!await db.FiscalPeriods.AnyAsync(x => x.StartDate <= anchor && x.EndDate >= anchor && x.Status == FiscalPeriodStatuses.Open &&
            db.FiscalYears.Any(y => y.Id == x.FiscalYearId && y.Status == FiscalYearStatuses.Open), token)) anchor = today;
        foreach (var (code, kind, amount) in new[] { (RecurringCode, JournalScheduleKinds.Recurring, 500000m), (AccrualCode, JournalScheduleKinds.Accrual, 750000m) })
        {
            if (await db.JournalSchedules.AnyAsync(x => x.Code == code, token)) throw new InvalidOperationException("Review the existing demo journal template before applying this upgrade.");
            var schedule = new JournalSchedule { Code = code, Name = kind == JournalScheduleKinds.Recurring ? "Monthly operating expense" : "Reversing operating expense accrual",
                BranchId = branch.Id, CurrencyId = currency.Id, Kind = kind, Frequency = JournalScheduleFrequencies.Monthly,
                StartDate = anchor, EndDate = anchor.AddYears(1).AddDays(-1), ReversalOffsetDays = kind == JournalScheduleKinds.Accrual ? 1 : 0,
                Description = "Demo scheduled operating expense; review the generated Draft before approval and posting.",
                CreateRequestId = Guid.NewGuid(), CreateRequestHash = Hash(code + ":create"), CreatedBy = actor.Id, UpdatedBy = actor.Id };
            schedule.FamilyId = schedule.PublishedKey = schedule.Id;
            var lines = new[] { new JournalScheduleLine { JournalScheduleId = schedule.Id, LineNumber = 1, FinanceAccountId = debit.Id, DebitAmount = amount,
                    Description = "Operating expense recognition" }, new JournalScheduleLine { JournalScheduleId = schedule.Id, LineNumber = 2, FinanceAccountId = credit.Id,
                    CreditAmount = amount, Description = "Accrued operating expense" } };
            db.JournalSchedules.Add(schedule); db.JournalScheduleLines.AddRange(lines); await db.SaveChangesAsync(token);
            schedule.Status = JournalScheduleStatuses.Published; schedule.PublishedKey = Guid.Empty;
            schedule.PublishedSnapshotHash = JournalScheduleSnapshot.Hash(schedule, lines); schedule.PublishRequestId = Guid.NewGuid(); schedule.PublishRequestHash = Hash(code + ":publish");
            schedule.PublishedAt = schedule.UpdatedAt = DateTime.UtcNow; schedule.PublishedBy = schedule.UpdatedBy = actor.Id; schedule.Version++;
            await db.SaveChangesAsync(token); created.Add(new { Kind = "JournalSchedule", schedule.Id, schedule.Code, schedule.StartDate, schedule.PublishedSnapshotHash });
        }
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = UpgradeKey, Label = "Demo journal schedules prepared", Value = "true", IsSystem = true });
        db.AuditLogs.Add(new AuditLog { ActorUserId = actor.Id, ActorName = actor.FullName, Action = "DEMO_JOURNAL_SCHEDULE_CONFIGURATION", Resource = PermissionResources.Setting,
            EntityId = UpgradeKey, Summary = "Prepared two zero-balance accounts and recurring/accrual definitions. No journal was generated or posted; existing financial data is retained.", AfterJson = JsonSerializer.Serialize(created) });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
