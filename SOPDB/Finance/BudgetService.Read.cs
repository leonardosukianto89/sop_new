using System.Security.Claims;
using System.Data;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed partial class BudgetService
{
    public static IReadOnlyList<string> RequiredFieldKeys { get; } = Array.AsReadOnly(new[] { "budget.definition", "number", "description", "branchId", "fiscalPeriodId",
        "currencyId", "postingDate", "line.financeAccountId", "line.departmentId", "line.debitAmount", "line.creditAmount", "line.exchangeRateSnapshot" });

    public async Task<IReadOnlyList<BudgetSummary>> ListAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        return await Summaries().Take(200).ToArrayAsync(token);
    }
    private IQueryable<BudgetSummary> Summaries(Guid? id = null) =>
        from b in db.BudgetVersions.AsNoTracking() join branch in db.Branches.AsNoTracking() on b.BranchId equals branch.Id
            join year in db.FiscalYears.AsNoTracking() on b.FiscalYearId equals year.Id join currency in db.Currencies.AsNoTracking() on b.CurrencyId equals currency.Id
            where !id.HasValue || b.Id == id
            orderby b.Code, b.RevisionNo descending
            select new BudgetSummary(b.Id, b.Code, b.Name, b.RevisionNo, b.BranchId, branch.Code + " · " + branch.Name,
                year.Name, currency.CurrencyCode, b.Status, b.ControlMode, b.Version);

    public async Task<BudgetView?> GetAsync(Guid id, DateOnly asOf, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (asOf == default) throw new ArgumentException("Choose a budget cutoff date.");
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        await AccessAsync(user, PermissionActions.View, false, token);
        var header = await Summaries(id).SingleOrDefaultAsync(token);
        if (header is null) return null;
        await RequireCompleteActualScopeAsync(header.BranchId, token);
        var definitions = await (from l in db.BudgetLines.AsNoTracking() join a in db.FinanceAccounts.AsNoTracking() on l.FinanceAccountId equals a.Id
            join p in db.FiscalPeriods.AsNoTracking() on l.FiscalPeriodId equals p.Id join d in db.Departments.AsNoTracking() on l.DepartmentId equals d.Id into departments
            from d in departments.DefaultIfEmpty() where l.BudgetVersionId == id orderby l.LineNumber
            select new { Line = l, Period = p, Account = a.AccountNumber + " · " + a.Name, Department = d == null ? null : d.Code + " · " + d.Name }).ToArrayAsync(token);
        if (definitions.Length != await db.BudgetLines.CountAsync(x => x.BudgetVersionId == id, token) || definitions.Any(x => x.Line.DepartmentId.HasValue && x.Department is null)) throw new UnauthorizedAccessException();
        if (definitions.Any(x => x.Line.DepartmentId.HasValue))
        {
            if (!await permissions.HasPermissionAsync(user, PermissionResources.Department, PermissionActions.View)) throw new UnauthorizedAccessException();
            await FieldsAsync(user, PermissionResources.Department, ["code", "name"], false, token);
        }
        var balances = new List<BudgetLineBalance>();
        foreach (var item in definitions)
        {
            var to = asOf < item.Period.EndDate ? asOf : item.Period.EndDate;
            var actual = to < item.Period.StartDate ? 0 : await ActualAsync(db, header.BranchId, item.Line, item.Period.StartDate, to, token);
            var reserved = await ReservedAsync(db, item.Line.Id, asOf, token, includeOtherVersions: header.Status == BudgetStatuses.Published);
            balances.Add(new(item.Line.Id, item.Line.LineNumber, item.Period.Id, item.Period.Name, item.Period.StartDate, item.Period.EndDate,
                item.Line.FinanceAccountId, item.Account, item.Line.DepartmentId, item.Department, item.Line.PlannedAmount, actual, reserved, item.Line.PlannedAmount - actual - reserved));
        }
        var lineIds = balances.Select(x => x.Id).ToArray();
        var commitments = await db.BudgetCommitments.AsNoTracking().Where(x => lineIds.Contains(x.BudgetLineId) && x.ReservationDate <= asOf).OrderBy(x => x.Number).Take(2001).ToArrayAsync(token);
        if (commitments.Length > 2000) throw new InvalidOperationException("More than 2,000 commitments. Narrow the budget version.");
        var ids = commitments.Select(x => x.Id).ToArray();
        var events = await db.BudgetCommitmentEvents.AsNoTracking().Where(x => ids.Contains(x.BudgetCommitmentId) && x.EffectiveDate <= asOf).OrderBy(x => x.EffectiveDate).ThenBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(10001).ToArrayAsync(token);
        if (events.Length > 10000) throw new InvalidOperationException("More than 10,000 commitment events. Narrow the cutoff date.");
        var applications = await (from a in db.BudgetJournalApplications.AsNoTracking() join j in db.JournalEntries.AsNoTracking() on a.JournalEntryId equals j.Id
            join c in db.BudgetCommitments.AsNoTracking() on a.BudgetCommitmentId equals c.Id where ids.Contains(c.Id) && j.PostingDate <= asOf orderby j.PostingDate, j.Number
            select new BudgetJournalView(a.Id, c.Id, c.Number, j.Id, j.Number, j.Status, j.PostingDate, a.Amount)).Take(2001).ToArrayAsync(token);
        if (applications.Length > 2000) throw new InvalidOperationException("More than 2,000 budget journal applications. Narrow the cutoff date.");
        var commitmentViews = commitments.Select(c => new BudgetCommitmentView(c.Id, c.BudgetLineId, c.Number, c.Purpose, c.ReservationDate, c.Amount,
            events.Where(x => x.BudgetCommitmentId == c.Id).Sum(x => x.ReservedDelta),
            applications.Where(x => x.CommitmentId == c.Id && x.Status is JournalEntryStatuses.Draft or JournalEntryStatuses.PendingApproval or JournalEntryStatuses.Approved).Sum(x => x.Amount), c.Version)).ToArray();
        var lookup = commitments.ToDictionary(x => x.Id, x => x.Number);
        var configure = await permissions.HasPermissionAsync(user, PermissionResources.Setting, PermissionActions.Edit) && await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Edit);
        var reserve = header.Status == BudgetStatuses.Published && await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Create) &&
            await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Create, header.BranchId, ownerId: Actor(user), token: token);
        return new(header, asOf, configure, reserve, balances, commitmentViews, applications,
            events.Select(e => new BudgetEventView(e.Id, e.BudgetCommitmentId, lookup[e.BudgetCommitmentId], e.Kind, e.EffectiveDate, e.ReservedDelta, e.JournalEntryId, e.Reason)).ToArray());
    }

    private async Task AccessAsync(ClaimsPrincipal user, string action, bool configuring, CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, action) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Branch, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Currency, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.FinanceAccount, PermissionActions.View) ||
            configuring && !await permissions.HasPermissionAsync(user, PermissionResources.Setting, PermissionActions.Edit)) throw new UnauthorizedAccessException("Budget configuration requires administrator settings access; operations require scoped journal permissions.");
        await db.ConfigureRecordScopeAsync(user, token); db.ScopeCommandResource = PermissionResources.GeneralJournal; db.ScopeCommandAction = action;
        await FieldsAsync(user, PermissionResources.GeneralJournal, RequiredFieldKeys, configuring, token);
        await FieldsAsync(user, PermissionResources.FinanceAccount, ["accountNumber", "name"], false, token);
        await FieldsAsync(user, PermissionResources.Branch, ["code", "name"], false, token);
        await FieldsAsync(user, PermissionResources.Currency, ["currencyCode"], false, token);
    }

    private async Task FieldsAsync(ClaimsPrincipal user, string resource, IReadOnlyList<string> fields, bool editing, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token)) return;
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        if (fields.Any(key => !policy.Rules.TryGetValue(key, out var rule) || !rule.FormVisible || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked || editing && !policy.CanEdit(key)))
            throw new UnauthorizedAccessException("Budget operations require access to their definition, dimensions and unmasked source amounts.");
    }

    internal async Task RequireCompleteActualScopeAsync(Guid branch, CancellationToken token, string action = PermissionActions.View)
    {
        // Invariants use the complete branch ledger. Reports must not disguise an
        // owner-filtered subset as a full budget-versus-actual balance.
        using var scope = new RecordCommandScope(db, PermissionResources.GeneralJournal, action);
        // Resolve visible IDs in separate queries: embedding IgnoreQueryFilters
        // in a composed query could disable the visibility filters of its subquery.
        var visible = await db.JournalEntries.Where(j => j.BranchId == branch && (j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed))
            .OrderBy(j => j.Id).Select(j => j.Id).Take(100001).ToArrayAsync(token);
        if (visible.Length > 100000) throw new InvalidOperationException("Budget controls support up to 100,000 posted journals per branch.");
        var visibleLines = await db.JournalEntryLines.Where(l => visible.Contains(l.JournalEntryId)).OrderBy(l => l.Id).Select(l => l.Id).Take(100001).ToArrayAsync(token);
        if (visibleLines.Length > 100000) throw new InvalidOperationException("Budget controls support up to 100,000 posted journal lines per branch.");
        var all = db.JournalEntries.IgnoreQueryFilters().Where(j => j.BranchId == branch && (j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed));
        if (await all.AnyAsync(j => !visible.Contains(j.Id), token) ||
            await db.JournalEntryLines.IgnoreQueryFilters().AnyAsync(l => all.Any(j => j.Id == l.JournalEntryId) && !visibleLines.Contains(l.Id), token))
            throw new UnauthorizedAccessException("Budget totals require access to the complete branch ledger. Ask an administrator to align your journal scope.");
    }
}
