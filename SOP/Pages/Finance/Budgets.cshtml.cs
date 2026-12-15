using SOP.Services;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Finance;

public sealed class BudgetsModel(IBudgetService budgets, ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? FromRevision { get; set; }
    [BindProperty(SupportsGet = true)] public bool Create { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly AsOf { get; set; }
    [BindProperty] public BudgetInput Input { get; set; } = new();
    public BudgetView? Document { get; private set; }
    public IReadOnlyList<BudgetSummary> Items { get; private set; } = [];
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Years { get; private set; } = [];
    public IReadOnlyList<Option> Accounts { get; private set; } = [];
    public IReadOnlyList<Option> Departments { get; private set; } = [];
    public IReadOnlyList<Option> CounterAccounts { get; private set; } = [];
    public IReadOnlyList<PeriodOption> Periods { get; private set; } = [];
    public bool CanConfigure { get; private set; }
    public bool CanGenerate { get; private set; }
    public bool CanRelease { get; private set; }
    public DateOnly Today { get; private set; }
    public string Text(string id, string en) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id" ? id : en;
    public string Label(string value) => value switch
    {
        "Published" => Text("Dipublikasikan", "Published"), "Retired" => Text("Dinonaktifkan", "Retired"),
        "Hard" => Text("Blokir jika melebihi", "Block overspending"), "Warn" => Text("Izinkan dengan peringatan", "Allow with warning"),
        "Reserved" => Text("Direservasi", "Reserved"), "Consumed" => Text("Direalisasikan", "Consumed"),
        "Released" => Text("Dilepas", "Released"), "Restored" => Text("Dikembalikan ke reservasi", "Restored"),
        "PendingApproval" => Text("Menunggu persetujuan", "Pending approval"), "Approved" => Text("Disetujui", "Approved"),
        "Posted" => Text("Diposting", "Posted"), "Reversed" => Text("Direversal", "Reversed"), "Cancelled" => Text("Dibatalkan", "Cancelled"), _ => value
    };
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        try
        {
            await LoadAsync(token);
            if (Id.HasValue && Document is null) return NotFound();
            if (Create)
            {
                if (!CanConfigure) return Forbid();
                if (FromRevision.HasValue)
                {
                    var source = await budgets.GetAsync(FromRevision.Value, AsOf, User, token);
                    if (source is null || source.Header.Status == BudgetStatuses.Draft) return NotFound();
                    var row = await db.BudgetVersions.AsNoTracking().SingleAsync(x => x.Id == source.Header.Id, token);
                    Input = new() { BranchId = row.BranchId, FiscalYearId = row.FiscalYearId, Name = row.Name, ControlMode = row.ControlMode,
                        PreviousRevisionId = row.Id, Lines = source.Lines.Select(x => new LineInput { FiscalPeriodId = x.FiscalPeriodId,
                            FinanceAccountId = x.FinanceAccountId, DepartmentId = x.DepartmentId, PlannedAmount = x.Planned }).ToList() };
                }
                else Input = new() { BranchId = (await db.ReadTransactionDefaultsAsync(User, token))?.BranchId ?? Guid.Empty, FiscalYearId = Periods.FirstOrDefault(x => x.From <= Today && x.To >= Today)?.FiscalYearId ?? Years.FirstOrDefault()?.Id ?? Guid.Empty,
                    Lines = [new() { FiscalPeriodId = Periods.FirstOrDefault(x => x.From <= Today && x.To >= Today)?.Id ?? Periods.FirstOrDefault()?.Id ?? Guid.Empty }] };
            }
            return Page();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException exception) { ModelState.AddModelError("", SOP.Localization.UiText.Message(exception.Message)); return Page(); }
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken token)
    {
        Create = true;
        try
        {
            await LoadAsync(token); if (!CanConfigure) return Forbid(); if (!ModelState.IsValid) return Page();
            var result = await budgets.CreateAsync(new(Input.BranchId, Input.FiscalYearId, Input.Name, Input.ControlMode,
                Input.Lines.Select(x => new BudgetLineInput(x.FiscalPeriodId, x.FinanceAccountId, x.DepartmentId, x.PlannedAmount)).ToArray(), Input.RequestId, Input.PreviousRevisionId), User, token);
            if (!result.Succeeded) { ModelState.AddModelError("", SOP.Localization.UiText.Message(result.Error ?? "The budget could not be saved.")); return Page(); }
            return await this.ToTransactionAsync<SOPMODEL.Entities.Finance.BudgetVersion>(db, result.Id, "/Finance/Budgets", "/Finance/Budgets");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    public Task<IActionResult> OnPostPublishAsync(long baseVersion, Guid requestId, CancellationToken token) => ExecuteAsync(
        () => budgets.PublishAsync(new(Id ?? Guid.Empty, baseVersion, requestId), User, token), false, token);
    public Task<IActionResult> OnPostReserveAsync(Guid budgetLineId, DateOnly date, decimal amount, string purpose, Guid requestId, CancellationToken token) => ExecuteAsync(async () =>
    {
        var view = await budgets.GetAsync(Id ?? Guid.Empty, await BusinessDateClock.CompanyTodayAsync(db, token), User, token);
        return view?.Lines.Any(x => x.Id == budgetLineId) == true ? await budgets.ReserveAsync(new(budgetLineId, date, amount, purpose ?? "", requestId), User, token) : BudgetResult.Failure("The budget line is unavailable for this document.");
    }, false, token);
    public Task<IActionResult> OnPostGenerateAsync(Guid commitmentId, long baseVersion, DateOnly date, decimal amount, Guid counterAccountId,
        string description, Guid requestId, CancellationToken token) => CommitmentCommandAsync(commitmentId,
        () => budgets.GenerateJournalAsync(new(commitmentId, baseVersion, date, amount, counterAccountId, description ?? "", requestId), User, token), true, token);
    public Task<IActionResult> OnPostReleaseAsync(Guid commitmentId, long baseVersion, DateOnly date, decimal amount, string reason,
        Guid requestId, CancellationToken token) => CommitmentCommandAsync(commitmentId,
        () => budgets.ReleaseAsync(new(commitmentId, baseVersion, date, amount, reason ?? "", requestId), User, token), false, token);
    private Task<IActionResult> CommitmentCommandAsync(Guid commitmentId, Func<Task<BudgetResult>> action, bool journal, CancellationToken token) => ExecuteAsync(async () =>
    {
        var view = await budgets.GetAsync(Id ?? Guid.Empty, await BusinessDateClock.CompanyTodayAsync(db, token), User, token);
        return view?.Commitments.Any(x => x.Id == commitmentId) == true ? await action() : BudgetResult.Failure("The commitment is unavailable for this budget.");
    }, journal, token);
    private async Task<IActionResult> ExecuteAsync(Func<Task<BudgetResult>> action, bool openJournal, CancellationToken token)
    {
        foreach (var key in ModelState.Keys.Where(x => x == nameof(Input) || x.StartsWith(nameof(Input) + ".", StringComparison.Ordinal)).ToArray()) ModelState.Remove(key);
        ModelState.Remove(nameof(BudgetInput.Name));
        if (!ModelState.IsValid || !Id.HasValue) return BadRequest();
        try
        {
            var result = await action();
            if (!result.Succeeded) { ModelState.AddModelError("", SOP.Localization.UiText.Message(result.Error ?? "The budget command failed.")); await LoadAsync(token); return Page(); }
            if (result.Warning is not null) TempData["BudgetWarning"] = result.Warning;
            return openJournal && result.JournalId.HasValue ? RedirectToPage("/GeneralJournals/Overview", new { id = result.JournalId }) : RedirectToPage(new { id = Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task LoadAsync(CancellationToken token)
    {
        Today = await BusinessDateClock.CompanyTodayAsync(db, token); if (AsOf == default) AsOf = Today;
        Items = await budgets.ListAsync(User, token); Document = Id.HasValue ? await budgets.GetAsync(Id.Value, AsOf, User, token) : null;
        if (Document is not null) Today = await BusinessDateClock.TodayAsync(db, Document.Header.BranchId, token);
        CanConfigure = await permissions.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.Edit) &&
            await permissions.HasPermissionAsync(User, PermissionResources.GeneralJournal, Create ? PermissionActions.Create : PermissionActions.Edit);
        if (CanConfigure && await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.GeneralJournal, token))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.GeneralJournal, cancellationToken: token);
            CanConfigure = BudgetService.RequiredFieldKeys.All(policy.CanEdit);
        }
        CanRelease = AsOf == Today && await permissions.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.Edit);
        CanGenerate = CanRelease && await permissions.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.Create);
        if (Document is not null && CanGenerate)
        {
            var currency = await db.BudgetVersions.Where(x => x.Id == Document.Header.Id).Select(x => x.CurrencyId).SingleAsync(token);
            CounterAccounts = await db.FinanceAccounts.AsNoTracking().Where(x => x.Status == FinanceAccountStatuses.Active && !x.IsDeleted && x.IsPostable && x.AllowManualJournal && !x.IsControlAccount && (!x.CurrencyId.HasValue || x.CurrencyId == currency))
                .OrderBy(x => x.AccountNumber).Select(x => new Option(x.Id, x.AccountNumber + " · " + x.Name)).ToArrayAsync(token);
        }
        if (!Create || !CanConfigure) return;
        using var entry = Create ? db.BeginTransactionEntry() : null;
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToArrayAsync(token);
        Years = await db.FiscalYears.AsNoTracking().Where(x => x.Status == FiscalYearStatuses.Open).OrderByDescending(x => x.StartDate).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToArrayAsync(token);
        Periods = await db.FiscalPeriods.AsNoTracking().Where(x => !x.IsDeleted && db.FiscalYears.Any(y => y.Id == x.FiscalYearId && y.Status == FiscalYearStatuses.Open)).OrderBy(x => x.StartDate)
            .Select(x => new PeriodOption(x.Id, x.FiscalYearId, x.Name, x.StartDate, x.EndDate)).ToArrayAsync(token);
        Accounts = await (from a in db.FinanceAccounts.AsNoTracking() join t in db.FinanceAccountTypes.AsNoTracking() on a.AccountTypeId equals t.Id
            where a.Status == FinanceAccountStatuses.Active && !a.IsDeleted && a.IsPostable && t.SystemType == "Expense" orderby a.AccountNumber
            select new Option(a.Id, a.AccountNumber + " · " + a.Name)).ToArrayAsync(token);
        if (await permissions.HasPermissionAsync(User, PermissionResources.Department, PermissionActions.View))
            Departments = await db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToArrayAsync(token);
    }
    public sealed record Option(Guid Id, string Label);
    public sealed record PeriodOption(Guid Id, Guid FiscalYearId, string Name, DateOnly From, DateOnly To);
    public sealed class BudgetInput
    {
        public Guid BranchId { get; set; }
        public Guid FiscalYearId { get; set; }
        [Required, StringLength(150)] public string Name { get; set; } = "";
        public string ControlMode { get; set; } = BudgetControlModes.Hard;
        public Guid RequestId { get; set; } = Guid.NewGuid();
        public Guid? PreviousRevisionId { get; set; }
        public List<LineInput> Lines { get; set; } = [new()];
    }
    public sealed class LineInput
    {
        public Guid FiscalPeriodId { get; set; }
        public Guid FinanceAccountId { get; set; }
        public Guid? DepartmentId { get; set; }
        [Range(typeof(decimal), "0", "999999999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] public decimal PlannedAmount { get; set; }
    }
}
