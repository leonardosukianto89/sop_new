using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class BudgetService(ApplicationDbContext db, IPermissionChecker permissions,
    IGeneralJournalService journals, TransactionNumberService numbers, AuditService audit) : IBudgetService
{
    public async Task<BudgetResult> CreateAsync(CreateBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, true, token);
        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, user, PermissionResources.GeneralJournal, token);
        if (entryBranch == Guid.Empty)
            return BudgetResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };
        var actor = Actor(user); var hash = Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return BudgetResult.Failure("A budget request identifier is required.");
        var replay = await db.BudgetVersions.SingleOrDefaultAsync(x => x.CreateRequestId == command.RequestId, token);
        if (replay is not null) return replay.CreateRequestHash == hash ? BudgetResult.Success(replay.Id) : BudgetResult.Failure("This budget request was already used with different values.");
        var branch = await db.Branches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.BranchId && x.IsActive, token);
        var currency = branch is null ? null : await db.Companies.Where(x => x.Id == branch.CompanyId).Select(x => (Guid?)x.BaseCurrencyId).SingleOrDefaultAsync(token);
        if (branch is null || !currency.HasValue || !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Create, branch.Id, ownerId: actor, token: token))
            return BudgetResult.Failure("Select an active branch within your create scope.");
        if (!await db.FiscalYears.AnyAsync(x => x.Id == command.FiscalYearId && x.Status == FiscalYearStatuses.Open, token))
            return BudgetResult.Failure("Select an open fiscal year.");
        if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 150 || command.ControlMode is not (BudgetControlModes.Hard or BudgetControlModes.Warn))
            return BudgetResult.Failure("Give the budget a name and select Hard or Warn control.");
        if (command.Lines is null || command.Lines.Count is < 1 or > 500) return BudgetResult.Failure("A budget requires between one and 500 lines.");
        var keys = command.Lines.GroupBy(x => new { x.FiscalPeriodId, x.FinanceAccountId });
        if (keys.Any(g => g.Select(x => x.DepartmentId).Distinct().Count() != g.Count() || g.Count() > 1 && g.Any(x => !x.DepartmentId.HasValue)))
            return BudgetResult.Failure("Use either one whole-branch line or distinct departments for each account and period.");
        foreach (var line in command.Lines)
        {
            if (!Money(line.PlannedAmount, false) || !await db.FiscalPeriods.AnyAsync(x => x.Id == line.FiscalPeriodId && x.FiscalYearId == command.FiscalYearId && !x.IsDeleted, token))
                return BudgetResult.Failure("Use valid fiscal periods and nonnegative base-currency amounts with at most two decimals.");
            if (!await (from a in db.FinanceAccounts join t in db.FinanceAccountTypes on a.AccountTypeId equals t.Id
                        where a.Id == line.FinanceAccountId && a.IsPostable && a.Status == FinanceAccountStatuses.Active && !a.IsDeleted && t.SystemType == "Expense"
                        select a.Id).AnyAsync(token)) return BudgetResult.Failure("Budget lines require active postable expense accounts.");
            if (line.DepartmentId.HasValue && (!await permissions.HasPermissionAsync(user, PermissionResources.Department, PermissionActions.View) ||
                !await db.Departments.AnyAsync(x => x.Id == line.DepartmentId && x.BranchId == branch.Id && x.IsActive, token)))
                return BudgetResult.Failure("Select an accessible active department in the budget branch.");
        }
        BudgetVersion? previous = null;
        if (command.PreviousRevisionId.HasValue)
        {
            previous = await db.BudgetVersions.SingleOrDefaultAsync(x => x.Id == command.PreviousRevisionId, token);
            if (previous is null || previous.Status == BudgetStatuses.Draft || previous.BranchId != branch.Id || previous.FiscalYearId != command.FiscalYearId)
                return BudgetResult.Failure("Select a published or retired revision for the same branch and fiscal year.");
        }
        var budget = new BudgetVersion { BranchId = branch.Id, FiscalYearId = command.FiscalYearId, CurrencyId = currency.Value,
            Name = command.Name.Trim(), ControlMode = command.ControlMode, Code = previous?.Code ?? await numbers.NextAsync("BUDGET", "BUD", 5),
            FamilyId = previous?.FamilyId ?? Guid.Empty, RevisionNo = previous is null ? 1 : await db.BudgetVersions.IgnoreQueryFilters().Where(x => x.FamilyId == previous.FamilyId).MaxAsync(x => x.RevisionNo, token) + 1,
            CreateRequestId = command.RequestId, CreateRequestHash = hash, CreatedBy = actor, UpdatedBy = actor };
        if (budget.FamilyId == Guid.Empty) budget.FamilyId = budget.Id;
        budget.PublishedKey = budget.Id; db.BudgetVersions.Add(budget);
        for (var i = 0; i < command.Lines.Count; i++)
        {
            var line = command.Lines[i]; db.BudgetLines.Add(new BudgetLine { BudgetVersionId = budget.Id, LineNumber = i + 1,
                FiscalPeriodId = line.FiscalPeriodId, FinanceAccountId = line.FinanceAccountId, DepartmentId = line.DepartmentId,
                DepartmentKey = line.DepartmentId ?? Guid.Empty, PlannedAmount = line.PlannedAmount });
        }
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "CREATE_BUDGET", PermissionResources.GeneralJournal, budget.Id.ToString(), "Created Draft budget " + budget.Code,
            after: command, cancellationToken: token);
        return BudgetResult.Success(budget.Id);
    }

    public async Task<BudgetResult> PublishAsync(PublishBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token);
        var budget = await db.BudgetVersions.SingleOrDefaultAsync(x => x.Id == command.BudgetVersionId, token);
        var hash = Hash(new { Actor = Actor(user), Command = command });
        if (budget?.PublishRequestId == command.RequestId && command.RequestId != Guid.Empty)
            return budget.PublishRequestHash == hash ? BudgetResult.Success(budget.Id) : BudgetResult.Failure("This publication request was already used with different values.");
        if (budget is null || budget.Version != command.BaseVersion || budget.Status != BudgetStatuses.Draft || command.RequestId == Guid.Empty)
            return BudgetResult.Failure("Publish the latest Draft budget version with a request identifier.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Edit, budget.BranchId, ownerId: budget.CreatedBy, token: token)) throw new UnauthorizedAccessException();
        await RequireCompleteActualScopeAsync(budget.BranchId, token);
        var prior = await db.BudgetVersions.IgnoreQueryFilters().Where(x => x.BranchId == budget.BranchId && x.FiscalYearId == budget.FiscalYearId && x.Status == BudgetStatuses.Published).ToArrayAsync(token);
        foreach (var previous in prior)
        {
            var ids = await db.BudgetCommitments.IgnoreQueryFilters().Where(c => db.BudgetLines.IgnoreQueryFilters().Any(l => l.Id == c.BudgetLineId && l.BudgetVersionId == previous.Id)).Select(x => x.Id).ToArrayAsync(token);
            if (await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(x => ids.Contains(x.BudgetCommitmentId)).GroupBy(x => x.BudgetCommitmentId).AnyAsync(g => g.Sum(x => x.ReservedDelta) != 0, token) ||
                await PendingApplications(ids).AnyAsync(token)) return BudgetResult.Failure("Release existing commitments and finish or cancel pending Drafts before replacing the published budget.");
            previous.Status = BudgetStatuses.Retired; previous.PublishedKey = previous.Id; previous.Version++;
            previous.UpdatedBy = Actor(user); previous.UpdatedAt = DateTime.UtcNow;
        }
        if (prior.Length > 0) await db.SaveChangesAsync(token);
        var lines = await db.BudgetLines.Where(x => x.BudgetVersionId == budget.Id).OrderBy(x => x.LineNumber).ToArrayAsync(token);
        foreach (var line in lines)
        {
            var period = await db.FiscalPeriods.SingleAsync(x => x.Id == line.FiscalPeriodId, token);
            var actual = await ActualAsync(db, budget.BranchId, line, period.StartDate, period.EndDate, token);
            if (budget.ControlMode == BudgetControlModes.Hard && actual > line.PlannedAmount)
                return BudgetResult.Failure("A Hard budget cannot be published below already posted actual spending. Increase the plan or use Warn control.");
        }
        budget.Status = BudgetStatuses.Published; budget.PublishedKey = Guid.Empty; budget.PublishedSnapshotHash = DefinitionHash(budget, lines);
        budget.PublishRequestId = command.RequestId; budget.PublishRequestHash = hash; budget.PublishedBy = Actor(user); budget.PublishedAt = DateTime.UtcNow;
        budget.UpdatedBy = Actor(user); budget.UpdatedAt = DateTime.UtcNow; budget.Version++;
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "PUBLISH_BUDGET", PermissionResources.GeneralJournal, budget.Id.ToString(), "Published budget " + budget.Code,
            after: new { budget.RevisionNo, budget.ControlMode, budget.PublishedSnapshotHash }, cancellationToken: token);
        return BudgetResult.Success(budget.Id);
    }

    public async Task<BudgetResult> ReserveAsync(ReserveBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, false, token);
        var hash = Hash(new { Actor = Actor(user), Command = command });
        var replay = await db.BudgetCommitments.SingleOrDefaultAsync(x => x.RequestId == command.RequestId, token);
        if (replay is not null) return replay.RequestHash == hash ? BudgetResult.Success(replay.Id) : BudgetResult.Failure("This reservation request was already used with different values.");
        var line = await LockLineAsync(db, command.BudgetLineId, token);
        var budget = line is null ? null : await db.BudgetVersions.SingleOrDefaultAsync(x => x.Id == line.BudgetVersionId, token);
        if (line is null || budget is null || budget.Status != BudgetStatuses.Published || command.RequestId == Guid.Empty || !Money(command.Amount) || string.IsNullOrWhiteSpace(command.Purpose) || command.Purpose.Trim().Length > 500)
            return BudgetResult.Failure("Reserve a positive amount against an accessible published budget and describe its purpose.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Create, budget.BranchId, ownerId: Actor(user), token: token)) throw new UnauthorizedAccessException();
        var period = await db.FiscalPeriods.SingleAsync(x => x.Id == line!.FiscalPeriodId, token);
        var today = await BusinessDateClock.TodayAsync(db, budget.BranchId, token);
        if (command.Date < period.StartDate || command.Date > period.EndDate || command.Date > today || period.Status != FiscalPeriodStatuses.Open)
            return BudgetResult.Failure("Reserve on a current or past date inside the budget's open fiscal period.");
        // New history cannot be inserted before later budget events or posted spending.
        if (await HasLaterHistoryAsync(line, budget.BranchId, period.StartDate, period.EndDate, command.Date, token))
            return BudgetResult.Failure("Use a date on or after the latest budget reservation or actual posting.");
        await RequireCompleteActualScopeAsync(budget.BranchId, token);
        var actual = await ActualAsync(db, budget.BranchId, line, period.StartDate, period.EndDate, token);
        var held = await ReservedAsync(db, line.Id, DateOnly.MaxValue, token, includeOtherVersions: true);
        var exceeded = actual + held + command.Amount > line.PlannedAmount;
        if (exceeded && budget.ControlMode == BudgetControlModes.Hard) return BudgetResult.Failure("Insufficient budget. Reduce the reservation, release unused commitments or ask an administrator to publish a revised plan.");
        var commitment = new BudgetCommitment { BudgetLineId = line.Id, Number = await numbers.NextAsync("BUDGET_COMMITMENT", "BC", 5),
            ReservationDate = command.Date, Amount = command.Amount, Purpose = command.Purpose.Trim(), RequestId = command.RequestId, RequestHash = hash, CreatedBy = Actor(user) };
        db.BudgetCommitments.Add(commitment);
        db.BudgetCommitmentEvents.Add(new BudgetCommitmentEvent { BudgetCommitmentId = commitment.Id, Kind = BudgetEventKinds.Reserved,
            EffectiveDate = command.Date, ReservedDelta = command.Amount, RequestId = command.RequestId, RequestHash = hash, Reason = commitment.Purpose, CreatedBy = Actor(user) });
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "RESERVE_BUDGET", PermissionResources.GeneralJournal, commitment.Id.ToString(), "Reserved budget " + commitment.Number,
            after: new { commitment.Amount, commitment.ReservationDate, Exceeded = exceeded, budget.ControlMode }, cancellationToken: token);
        return BudgetResult.Success(commitment.Id, warning: exceeded ? "This reservation exceeds the published Warn budget. Review the budget-versus-actual balance." : null);
    }

    public async Task<BudgetResult> ReleaseAsync(ReleaseBudgetCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, false, token);
        var commitment = await db.BudgetCommitments.SingleOrDefaultAsync(x => x.Id == command.CommitmentId, token);
        if (commitment is null) return BudgetResult.Failure("The commitment is unavailable in your access scope.");
        var line = await LockLineAsync(db, commitment.BudgetLineId, token); if (line is null) return BudgetResult.Failure("The budget line is unavailable.");
        var hash = Hash(new { Actor = Actor(user), Command = command });
        var replay = await db.BudgetCommitmentEvents.SingleOrDefaultAsync(x => x.RequestId == command.RequestId, token);
        if (replay is not null) return replay.RequestHash == hash ? BudgetResult.Success(commitment.Id) : BudgetResult.Failure("This release request was already used with different values.");
        if (command.RequestId == Guid.Empty || command.BaseVersion != commitment.Version || !Money(command.Amount) || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length is < 8 or > 500)
            return BudgetResult.Failure("Reload the commitment and provide a positive release amount and a reason of 8–500 characters.");
        var budget = await db.BudgetVersions.SingleAsync(x => x.Id == line.BudgetVersionId, token);
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.GeneralJournal, PermissionActions.Edit, budget.BranchId, ownerId: commitment.CreatedBy, token: token)) throw new UnauthorizedAccessException();
        var today = await BusinessDateClock.TodayAsync(db, budget.BranchId, token);
        var latest = await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(x => x.BudgetCommitmentId == commitment.Id).MaxAsync(x => x.EffectiveDate, token);
        if (command.Date < latest || command.Date > today) return BudgetResult.Failure("Release on or after the commitment's latest event, no later than today.");
        var held = await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(x => x.BudgetCommitmentId == commitment.Id).SumAsync(x => (decimal?)x.ReservedDelta, token) ?? 0;
        var pending = await PendingApplications([commitment.Id]).SumAsync(x => (decimal?)x.Amount, token) ?? 0;
        if (command.Amount > held - pending) return BudgetResult.Failure("The release exceeds unclaimed reserved funds. Finish or cancel pending journal Drafts first.");
        db.BudgetCommitmentEvents.Add(new BudgetCommitmentEvent { BudgetCommitmentId = commitment.Id, Kind = BudgetEventKinds.Released,
            EffectiveDate = command.Date, ReservedDelta = -command.Amount, RequestId = command.RequestId, RequestHash = hash, Reason = command.Reason.Trim(), CreatedBy = Actor(user) });
        commitment.Version++; await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "RELEASE_BUDGET", PermissionResources.GeneralJournal, commitment.Id.ToString(), "Released unused budget " + commitment.Number,
            after: new { command.Date, command.Amount, command.Reason }, cancellationToken: token);
        return BudgetResult.Success(commitment.Id);
    }

    public async Task<BudgetResult> GenerateJournalAsync(GenerateBudgetJournalCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Create, false, token);
        if (!await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Edit)) throw new UnauthorizedAccessException();
        var hash = Hash(new { Actor = Actor(user), Command = command });
        var replay = await db.BudgetJournalApplications.SingleOrDefaultAsync(x => x.RequestId == command.RequestId, token);
        if (replay is not null) return replay.RequestHash == hash ? BudgetResult.Success(replay.Id, replay.JournalEntryId) : BudgetResult.Failure("This Draft request was already used with different values.");
        var commitment = await db.BudgetCommitments.SingleOrDefaultAsync(x => x.Id == command.CommitmentId, token);
        if (commitment is null) return BudgetResult.Failure("The commitment is unavailable in your access scope.");
        var line = await LockLineAsync(db, commitment.BudgetLineId, token);
        var budget = line is null ? null : await db.BudgetVersions.SingleOrDefaultAsync(x => x.Id == line.BudgetVersionId, token);
        if (line is null || budget is null || budget.Status != BudgetStatuses.Published || commitment.Version != command.BaseVersion || command.RequestId == Guid.Empty || !Money(command.Amount) ||
            string.IsNullOrWhiteSpace(command.Description) || command.Description.Trim().Length > 500) return BudgetResult.Failure("Generate from the latest published commitment with a positive amount and a description.");
        var period = await db.FiscalPeriods.SingleAsync(x => x.Id == line!.FiscalPeriodId, token);
        if (command.Date < commitment.ReservationDate || command.Date < period.StartDate || command.Date > period.EndDate || command.Date > await BusinessDateClock.TodayAsync(db, budget.BranchId, token))
            return BudgetResult.Failure("Use a current or past date within the commitment's budget period.");
        var held = await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(x => x.BudgetCommitmentId == commitment.Id).SumAsync(x => (decimal?)x.ReservedDelta, token) ?? 0;
        var pending = await PendingApplications([commitment.Id]).SumAsync(x => (decimal?)x.Amount, token) ?? 0;
        if (command.Amount > held - pending) return BudgetResult.Failure("This Draft exceeds the unclaimed commitment balance. Finish or cancel other Drafts first.");
        var account = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.Id == line.FinanceAccountId && x.IsPostable && x.AllowManualJournal && !x.IsControlAccount && x.Status == FinanceAccountStatuses.Active && !x.IsDeleted, token);
        var counter = await db.FinanceAccounts.SingleOrDefaultAsync(x => x.Id == command.CounterAccountId && x.IsPostable && x.AllowManualJournal && !x.IsControlAccount && x.Status == FinanceAccountStatuses.Active && !x.IsDeleted, token);
        if (account is null || counter is null || account.Id == counter.Id || counter.CurrencyId.HasValue && counter.CurrencyId != budget.CurrencyId || account.CurrencyId.HasValue && account.CurrencyId != budget.CurrencyId)
            return BudgetResult.Failure("Use distinct active manual expense and counter accounts in the branch base currency.");
        var created = await journals.CreateAsync(new(budget.BranchId, command.Date, command.Date, budget.CurrencyId,
            commitment.Number, command.Description.Trim(), "budget:" + command.RequestId.ToString("N")), user, token);
        if (!created.Succeeded) return BudgetResult.Failure(string.Join(" ", created.Errors ?? []));
        foreach (var input in new[] { new AddJournalEntryLineCommand(created.Id!.Value, account.Id, line.DepartmentId, null, null, budget.CurrencyId, command.Amount, 0, 1, command.Description),
            new AddJournalEntryLineCommand(created.Id!.Value, counter.Id, line.DepartmentId, null, null, budget.CurrencyId, 0, command.Amount, 1, command.Description) })
        {
            var added = await journals.AddLineAsync(input, user, token); if (!added.Succeeded) return BudgetResult.Failure(string.Join(" ", added.Errors ?? []));
        }
        var application = new BudgetJournalApplication { BudgetCommitmentId = commitment.Id, JournalEntryId = created.Id!.Value, Amount = command.Amount,
            RequestId = command.RequestId, RequestHash = hash, CreatedBy = Actor(user) };
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id, token); journal.SourceId = application.Id; journal.SourceNumber = commitment.Number;
        db.BudgetJournalApplications.Add(application); commitment.Version++; await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "GENERATE_BUDGET_JOURNAL", PermissionResources.GeneralJournal, application.Id.ToString(), "Generated Draft " + journal.Number + " from " + commitment.Number,
            after: new { application.Amount, application.JournalEntryId, application.BudgetCommitmentId }, cancellationToken: token);
        return BudgetResult.Success(application.Id, journal.Id);
    }

    private IQueryable<BudgetJournalApplication> PendingApplications(Guid[] commitments) => db.BudgetJournalApplications.IgnoreQueryFilters().Where(a => commitments.Contains(a.BudgetCommitmentId) &&
        db.JournalEntries.IgnoreQueryFilters().Any(j => j.Id == a.JournalEntryId && (j.Status == JournalEntryStatuses.Draft || j.Status == JournalEntryStatuses.PendingApproval || j.Status == JournalEntryStatuses.Approved)));

    internal static bool Money(decimal amount, bool positive = true) => amount >= (positive ? 0.01m : 0) && amount <= 999999999999999.99m && decimal.Round(amount, 2) == amount;
    internal static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JournalScheduleSnapshot.Serialize(value))));
    internal static string DefinitionHash(BudgetVersion budget, IReadOnlyList<BudgetLine> lines) => Hash(new { budget.FamilyId, budget.Code, budget.RevisionNo,
        budget.Name, budget.BranchId, budget.FiscalYearId, budget.CurrencyId, budget.ControlMode,
        Lines = lines.OrderBy(x => x.LineNumber).Select(x => new { x.LineNumber, x.FiscalPeriodId, x.FinanceAccountId, x.DepartmentId, x.PlannedAmount }).ToArray() });
    private static Guid Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty ? id : throw new UnauthorizedAccessException();

    internal static async Task<BudgetLine?> LockLineAsync(ApplicationDbContext db, Guid id, CancellationToken token, bool unrestricted = false)
    {
        var query = db.BudgetLines.AsQueryable();
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is not null) query = db.Database.IsNpgsql()
            ? db.BudgetLines.FromSqlInterpolated($"SELECT * FROM \"BudgetLines\" WHERE \"Id\"={id} FOR UPDATE")
            : db.BudgetLines.FromSqlInterpolated($"SELECT * FROM `BudgetLines` WHERE `Id`={id} FOR UPDATE");
        if (unrestricted) query = query.IgnoreQueryFilters();
        return await query.SingleOrDefaultAsync(x => x.Id == id, token);
    }

    internal static async Task<decimal> ActualAsync(ApplicationDbContext db, Guid branch, BudgetLine line, DateOnly periodFrom, DateOnly periodTo, CancellationToken token) =>
        await (from row in db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking() join journal in db.JournalEntries.IgnoreQueryFilters().AsNoTracking() on row.JournalEntryId equals journal.Id
         where journal.BranchId == branch && (journal.Status == JournalEntryStatuses.Posted || journal.Status == JournalEntryStatuses.Reversed) && journal.PostingDate >= periodFrom && journal.PostingDate <= periodTo &&
            row.FinanceAccountId == line.FinanceAccountId && (!line.DepartmentId.HasValue || row.DepartmentId == line.DepartmentId)
         select (decimal?)(row.BaseDebitAmount - row.BaseCreditAmount)).SumAsync(token) ?? 0;

    internal static async Task<decimal> ReservedAsync(ApplicationDbContext db, Guid lineId, DateOnly asOf, CancellationToken token, bool includeOtherVersions = false)
    {
        var ids = await ReservationLineIdsAsync(db, lineId, includeOtherVersions, token);
        return await db.BudgetCommitmentEvents.IgnoreQueryFilters().Where(e => e.EffectiveDate <= asOf && db.BudgetCommitments.IgnoreQueryFilters().Any(c => c.Id == e.BudgetCommitmentId && ids.Contains(c.BudgetLineId))).SumAsync(x => (decimal?)x.ReservedDelta, token) ?? 0;
    }

    internal static async Task<Guid[]> ReservationLineIdsAsync(ApplicationDbContext db, Guid lineId, bool includeOtherVersions, CancellationToken token)
    {
        if (!includeOtherVersions) return [lineId];
        var line = await db.BudgetLines.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == lineId, token);
        var branch = await db.BudgetVersions.IgnoreQueryFilters().Where(x => x.Id == line.BudgetVersionId).Select(x => x.BranchId).SingleAsync(token);
        // Reversing an expense from a retired revision restores its original
        // spending intent. A replacement plan must still account for that hold.
        return await db.BudgetLines.IgnoreQueryFilters().Where(x => x.FiscalPeriodId == line.FiscalPeriodId && x.FinanceAccountId == line.FinanceAccountId &&
            (!line.DepartmentId.HasValue || x.DepartmentId == line.DepartmentId) &&
            db.BudgetVersions.IgnoreQueryFilters().Any(v => v.Id == x.BudgetVersionId && v.BranchId == branch)).Select(x => x.Id).ToArrayAsync(token);
    }

    private async Task<bool> HasLaterHistoryAsync(BudgetLine line, Guid branch, DateOnly periodFrom, DateOnly periodTo, DateOnly date, CancellationToken token) =>
        await db.BudgetCommitmentEvents.IgnoreQueryFilters().AnyAsync(e => e.EffectiveDate > date && db.BudgetCommitments.IgnoreQueryFilters().Any(c => c.Id == e.BudgetCommitmentId && c.BudgetLineId == line.Id), token)
            || await (from l in db.JournalEntryLines.IgnoreQueryFilters() join j in db.JournalEntries.IgnoreQueryFilters() on l.JournalEntryId equals j.Id
                where j.BranchId == branch && j.PostingDate >= periodFrom && j.PostingDate <= periodTo && j.PostingDate > date &&
                    (j.Status == JournalEntryStatuses.Posted || j.Status == JournalEntryStatuses.Reversed) && l.FinanceAccountId == line.FinanceAccountId && (!line.DepartmentId.HasValue || l.DepartmentId == line.DepartmentId)
                select l.Id).AnyAsync(token);
}
