using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class JournalScheduleService
{
    private static readonly string[] JournalFields = ["schedule.definition", "number", "description", "branchId", "currencyId",
        "documentDate", "postingDate", "line.financeAccountId", "line.departmentId", "line.debitAmount", "line.creditAmount", "line.exchangeRateSnapshot"];
    public static IReadOnlyList<string> RequiredFieldKeys { get; } = Array.AsReadOnly(JournalFields);

    public async Task<IReadOnlyList<JournalScheduleSummary>> ListAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        return await (from s in db.JournalSchedules.AsNoTracking() join branch in db.Branches.AsNoTracking() on s.BranchId equals branch.Id
            orderby s.Code, s.RevisionNo descending
            select new JournalScheduleSummary(s.Id, s.Code, s.Name, s.RevisionNo, s.Kind, s.Frequency, s.Status,
                branch.Code + " · " + branch.Name, s.StartDate, s.EndDate, s.Version)).Take(200).ToArrayAsync(token);
    }

    public async Task<JournalScheduleView?> GetAsync(Guid id, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        var header = await db.JournalSchedules.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token);
        if (header is null) return null;
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == header.BranchId, token);
        var currency = await db.Currencies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == header.CurrencyId, token);
        if (branch is null || currency is null) return null;
        var rawLines = await LinesAsync(id, token);
        if (rawLines.Any(x => x.DepartmentId.HasValue))
        {
            if (!await permissions.HasPermissionAsync(user, PermissionResources.Department, PermissionActions.View)) throw new UnauthorizedAccessException();
            await CheckFieldsAsync(user, PermissionResources.Department, ["code", "name"], token);
        }
        var lines = await (from line in db.JournalScheduleLines.AsNoTracking()
            join account in db.FinanceAccounts.AsNoTracking() on line.FinanceAccountId equals account.Id
            join department in db.Departments.AsNoTracking() on line.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            where line.JournalScheduleId == id && !line.IsDeleted
            orderby line.LineNumber
            select new JournalScheduleLineView(line.LineNumber, line.FinanceAccountId, line.DepartmentId,
                account.AccountNumber + " · " + account.Name, department == null ? null : department.Code + " · " + department.Name,
                line.DebitAmount, line.CreditAmount, line.ExchangeRateSnapshot, line.Description)).ToArrayAsync(token);
        // Missing scoped dimensions must not silently turn a balanced template into a partial view.
        if (lines.Length != rawLines.Length || lines.Any(x => x.DepartmentId.HasValue && x.Department is null)) throw new UnauthorizedAccessException();
        var history = await (from occurrence in db.JournalScheduleOccurrences.AsNoTracking()
            join journal in db.JournalEntries.AsNoTracking() on occurrence.JournalEntryId equals journal.Id
            where occurrence.FamilyId == header.FamilyId
            orderby occurrence.DueDate descending
            select new ScheduledJournalView(occurrence.Id, occurrence.DueDate, occurrence.ReversalDueDate, journal.Id, journal.Number,
                journal.Status, journal.ReversalJournalEntryId, occurrence.Version)).Take(200).ToArrayAsync(token);
        var latest = await db.JournalScheduleOccurrences.IgnoreQueryFilters().Where(x => x.FamilyId == header.FamilyId)
            .Select(x => (DateOnly?)x.DueDate).MaxAsync(token);
        var today = await BusinessDateClock.TodayAsync(db, header.BranchId, token);
        var from = latest.HasValue && latest < DateOnly.MaxValue ? latest.Value.AddDays(1) : header.StartDate;
        var to = today.Year < 9999 ? today.AddMonths(3) : header.EndDate;
        var dates = from <= header.EndDate && from <= to ? JournalScheduleCalendar.Between(header.StartDate, header.EndDate, header.Frequency, from, to) : [];
        var configure = await permissions.HasPermissionAsync(user, PermissionResources.Setting, PermissionActions.Edit) &&
            await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Edit) &&
            await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Edit, header.BranchId, ownerId: header.CreatedBy, token: token);
        var generate = header.Status == JournalScheduleStatuses.Published && await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Create) &&
            await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Edit) &&
            await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Create, header.BranchId, ownerId: Actor(user), token: token);
        return new(new(header.Id, header.Code, header.Name, header.RevisionNo, header.Kind, header.Frequency, header.Status,
            branch.Code + " · " + branch.Name, header.StartDate, header.EndDate, header.Version), header.BranchId, header.CurrencyId,
            currency.CurrencyCode, header.Description, lines.Sum(x => x.Debit), lines.Sum(x => x.Credit), configure, generate, lines, history, dates);
    }

    private async Task AccessAsync(ClaimsPrincipal user, string action, bool configuring, CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, action) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Branch, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Currency, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.FinanceAccount, PermissionActions.View) ||
            configuring && !await permissions.HasPermissionAsync(user, PermissionResources.Setting, PermissionActions.Edit))
            throw new UnauthorizedAccessException("Journal schedules require scoped journal access; their configuration requires administrator setting access.");
        await db.ConfigureRecordScopeAsync(user, token); db.ScopeCommandResource = PermissionResources.GeneralJournal; db.ScopeCommandAction = action;
        await CheckFieldsAsync(user, PermissionResources.GeneralJournal, JournalFields, token, configuring);
        await CheckFieldsAsync(user, PermissionResources.FinanceAccount, ["accountNumber", "name"], token);
        await CheckFieldsAsync(user, PermissionResources.Branch, ["code", "name"], token);
        await CheckFieldsAsync(user, PermissionResources.Currency, ["currencyCode"], token);
    }

    private async Task CheckFieldsAsync(ClaimsPrincipal user, string resource, string[] fields, CancellationToken token, bool editing = false)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token)) return;
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        foreach (var field in fields)
            if (!policy.Rules.TryGetValue(field, out var rule) || !rule.FormVisible || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked ||
                editing && !policy.CanEdit(field)) throw new UnauthorizedAccessException("Journal schedules require access to their definition, dimensions, amounts and exchange rates.");
    }

    private async Task<string?> ValidateDefinitionAsync(Guid branch, Guid currency, string name, string kind, string frequency,
        DateOnly start, DateOnly end, int reversalDays, string description, IReadOnlyList<JournalScheduleLineInput> lines, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 150 || string.IsNullOrWhiteSpace(description) || description.Trim().Length > 500)
            return "Give the template a name and a description within their length limits.";
        if (!JournalScheduleKinds.All.Contains(kind) || !JournalScheduleFrequencies.All.Contains(frequency) ||
            start == default || end == default || start > end || end.DayNumber - start.DayNumber > 36600)
            return "Choose a valid recurrence kind, frequency and calendar of no more than 100 years.";
        if (kind == JournalScheduleKinds.Accrual && (reversalDays is < 1 or > 366 || end.DayNumber + reversalDays > DateOnly.MaxValue.DayNumber))
            return "Accrual reversal must be between one and 366 days after recognition.";
        if (!await db.Branches.AnyAsync(x => x.Id == branch && x.IsActive, token) || !await db.Currencies.AnyAsync(x => x.Id == currency && x.IsActive && !x.IsDeleted, token))
            return "Select an active branch and currency within your access scope.";
        if (lines is null || lines.Count is < 2 or > 100) return "A template needs between two and 100 journal lines.";
        const decimal maximum = 999999999999999.9999m;
        foreach (var line in lines)
        {
            if (line.DebitAmount < 0 || line.CreditAmount < 0 || line.DebitAmount > maximum || line.CreditAmount > maximum ||
                (line.DebitAmount == 0) == (line.CreditAmount == 0) || decimal.Round(line.DebitAmount, 4) != line.DebitAmount || decimal.Round(line.CreditAmount, 4) != line.CreditAmount ||
                line.ExchangeRateSnapshot <= 0 || line.ExchangeRateSnapshot > 99999999999.99999999m || decimal.Round(line.ExchangeRateSnapshot, 8) != line.ExchangeRateSnapshot ||
                line.Description?.Length > 500) return "Each line needs one positive debit or credit, a valid rate and a bounded description.";
            var account = await db.FinanceAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == line.FinanceAccountId && !x.IsDeleted && x.IsPostable && x.Status == FinanceAccountStatuses.Active, token);
            if (account is null || !account.AllowManualJournal || account.IsControlAccount || account.CurrencyId.HasValue && account.CurrencyId != currency)
                return "Template accounts must be active, postable manual-journal accounts in the selected currency; control accounts use their source workflows.";
            if (line.DepartmentId.HasValue && !await db.Departments.AnyAsync(x => x.Id == line.DepartmentId && x.BranchId == branch && x.IsActive, token))
                return "A template department is unavailable or belongs to another branch.";
        }
        try
        {
            var debit = lines.Sum(x => x.DebitAmount); var credit = lines.Sum(x => x.CreditAmount);
            var baseDebit = lines.Sum(x => decimal.Round(x.DebitAmount * x.ExchangeRateSnapshot, 2, MidpointRounding.AwayFromZero));
            var baseCredit = lines.Sum(x => decimal.Round(x.CreditAmount * x.ExchangeRateSnapshot, 2, MidpointRounding.AwayFromZero));
            if (debit <= 0 || debit != credit || baseDebit != baseCredit || debit > maximum || baseDebit > maximum)
                return "Template debit and credit must balance in both document and base currency.";
        }
        catch (OverflowException) { return "The converted template amount exceeds supported journal precision."; }
        return null;
    }

    private async Task<JournalSchedule?> LockAsync(Guid id, CancellationToken token)
    {
        var query = db.JournalSchedules.AsQueryable();
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is not null) query = db.Database.IsNpgsql()
            ? db.JournalSchedules.FromSqlInterpolated($"SELECT * FROM \"JournalSchedules\" WHERE \"Id\"={id} FOR UPDATE")
            : db.JournalSchedules.FromSqlInterpolated($"SELECT * FROM `JournalSchedules` WHERE `Id`={id} FOR UPDATE");
        return await query.SingleOrDefaultAsync(x => x.Id == id, token);
    }

    private Task<JournalScheduleLine[]> LinesAsync(Guid id, CancellationToken token) => db.JournalScheduleLines.AsNoTracking()
        .Where(x => x.JournalScheduleId == id && !x.IsDeleted).OrderBy(x => x.LineNumber).ToArrayAsync(token);

    private async Task<JournalScheduleOccurrence?> OccurrenceForUpdateAsync(Guid id, CancellationToken token)
    {
        var query = db.JournalScheduleOccurrences.AsQueryable();
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is not null) query = db.Database.IsNpgsql()
            ? db.JournalScheduleOccurrences.FromSqlInterpolated($"SELECT * FROM \"JournalScheduleOccurrences\" WHERE \"Id\"={id} FOR UPDATE")
            : db.JournalScheduleOccurrences.FromSqlInterpolated($"SELECT * FROM `JournalScheduleOccurrences` WHERE `Id`={id} FOR UPDATE");
        return await query.SingleOrDefaultAsync(x => x.Id == id, token);
    }

    private void AddLines(Guid id, IReadOnlyList<JournalScheduleLineInput> lines)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index]; db.JournalScheduleLines.Add(new JournalScheduleLine { JournalScheduleId = id, LineNumber = index + 1,
                FinanceAccountId = line.FinanceAccountId, DepartmentId = line.DepartmentId, DebitAmount = line.DebitAmount,
                CreditAmount = line.CreditAmount, ExchangeRateSnapshot = line.ExchangeRateSnapshot, Description = line.Description?.Trim() });
        }
    }

    private static JournalScheduleLineInput[] Inputs(JournalScheduleLine[] lines) => lines.Select(x =>
        new JournalScheduleLineInput(x.FinanceAccountId, x.DepartmentId, x.DebitAmount, x.CreditAmount, x.ExchangeRateSnapshot, x.Description)).ToArray();
    private static object Definition(JournalSchedule s, JournalScheduleLine[] lines) => JournalScheduleSnapshot.Definition(s, lines);
    private async Task<object> SnapshotAsync(JournalSchedule schedule, CancellationToken token) => new { schedule.Id, schedule.Status, schedule.Version,
        schedule.PublishedSnapshotHash, Definition = Definition(schedule, await LinesAsync(schedule.Id, token)) };
    private static string Serialize(object value) => JournalScheduleSnapshot.Serialize(value);
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Serialize(value))));
    private static Guid Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty ? id : throw new UnauthorizedAccessException();
}
