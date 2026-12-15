using SOP.Services;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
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

public sealed class JournalSchedulesModel(IJournalScheduleService schedules, ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty(SupportsGet = true)] public bool Create { get; set; }
    [BindProperty(SupportsGet = true)] public bool Edit { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? FromRevision { get; set; }
    [BindProperty] public ScheduleInput Input { get; set; } = new();
    public JournalScheduleView? Document { get; private set; }
    public IReadOnlyList<JournalScheduleSummary> Items { get; private set; } = [];
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];
    public IReadOnlyList<Option> Accounts { get; private set; } = [];
    public IReadOnlyList<Option> Departments { get; private set; } = [];
    public bool CanConfigure { get; private set; }
    public bool CanReverse { get; private set; }
    public bool ShowForm => Create || Edit;
    public DateOnly Today { get; private set; }
    public string Text(string id, string en) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id" ? id : en;
    public string Label(string value) => value switch
    {
        "Recurring" => Text("Berulang", "Recurring"), "Accrual" => Text("Accrual", "Accrual"),
        "Daily" => Text("Harian", "Daily"), "Weekly" => Text("Mingguan", "Weekly"), "Monthly" => Text("Bulanan", "Monthly"),
        "Quarterly" => Text("Triwulanan", "Quarterly"), "Annual" => Text("Tahunan", "Annual"),
        "Published" => Text("Dipublikasikan", "Published"), "Retired" => Text("Dinonaktifkan", "Retired"),
        "PendingApproval" => Text("Menunggu persetujuan", "Pending approval"), "Approved" => Text("Disetujui", "Approved"),
        "Posted" => Text("Diposting", "Posted"), "Reversed" => Text("Direversal", "Reversed"), "Cancelled" => Text("Dibatalkan", "Cancelled"), _ => value
    };

    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        try
        {
            await LoadAsync(token);
            if (Id.HasValue && Document is null) return NotFound();
            if (ShowForm)
            {
                if (!CanConfigure || Edit && (Document is null || Document.Header.Status != JournalScheduleStatuses.Draft)) return Forbid();
                var source = FromRevision.HasValue ? await schedules.GetAsync(FromRevision.Value, User, token) : Document;
                if (FromRevision.HasValue && (source is null || source.Header.Status == JournalScheduleStatuses.Draft)) return NotFound();
                if (source is not null)
                {
                    var row = await db.JournalSchedules.AsNoTracking().SingleAsync(x => x.Id == source.Header.Id, token);
                    Input = new() { BranchId = source.BranchId, CurrencyId = source.CurrencyId, Name = source.Header.Name,
                        Kind = source.Header.Kind, Frequency = source.Header.Frequency, StartDate = source.Header.StartDate,
                        EndDate = source.Header.EndDate, ReversalOffsetDays = row.ReversalOffsetDays, Description = source.Description,
                        PreviousRevisionId = FromRevision, BaseVersion = source.Header.Version,
                        Lines = source.Lines.Select(x => new LineInput { FinanceAccountId = x.FinanceAccountId, DepartmentId = x.DepartmentId,
                            DebitAmount = x.Debit, CreditAmount = x.Credit, ExchangeRateSnapshot = x.ExchangeRate, Description = x.Description }).ToList() };
                }
                else
                {
                    var defaults = await db.ReadTransactionDefaultsAsync(User, token);
                    Input = new() { StartDate = Today, EndDate = Today.AddYears(1).AddDays(-1),
                        BranchId = defaults?.BranchId ?? Guid.Empty, CurrencyId = defaults?.CurrencyId ?? Guid.Empty };
                }
            }
            return Page();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken token)
    {
        Create = !Id.HasValue; Edit = Id.HasValue;
        try
        {
            await LoadAsync(token);
            if (!CanConfigure || Edit && Document?.Header.Status != JournalScheduleStatuses.Draft) return Forbid();
            if (!ModelState.IsValid) return Page();
            var lines = Input.Lines.Select(x => new JournalScheduleLineInput(x.FinanceAccountId, x.DepartmentId,
                x.DebitAmount, x.CreditAmount, x.ExchangeRateSnapshot, x.Description)).ToArray();
            var result = Id.HasValue
                ? await schedules.UpdateAsync(new(Id.Value, Input.BaseVersion, Input.CurrencyId, Input.Name, Input.Kind, Input.Frequency,
                    Input.StartDate, Input.EndDate, Input.ReversalOffsetDays, Input.Description, lines), User, token)
                : await schedules.CreateAsync(new(Input.BranchId, Input.CurrencyId, Input.Name, Input.Kind, Input.Frequency,
                    Input.StartDate, Input.EndDate, Input.ReversalOffsetDays, Input.Description, lines, Input.RequestId, Input.PreviousRevisionId), User, token);
            if (!result.Succeeded) { ModelState.AddModelError("", SOP.Localization.UiText.Message(result.Error ?? "The template could not be saved.")); return Page(); }
            return await this.ToTransactionAsync<SOPMODEL.Entities.Finance.JournalSchedule>(db, result.Id, "/Finance/JournalSchedules", "/Finance/JournalSchedules");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    public Task<IActionResult> OnPostPublishAsync(long baseVersion, Guid requestId, CancellationToken token) => ExecuteAsync(
        () => schedules.PublishAsync(new(Id ?? Guid.Empty, baseVersion, requestId), User, token), false, token);
    public Task<IActionResult> OnPostRetireAsync(long baseVersion, string reason, CancellationToken token) => ExecuteAsync(
        () => schedules.RetireAsync(new(Id ?? Guid.Empty, baseVersion, reason ?? ""), User, token), false, token);
    public Task<IActionResult> OnPostGenerateAsync(long baseVersion, DateOnly dueDate, Guid requestId, CancellationToken token) => ExecuteAsync(
        () => schedules.GenerateAsync(new(Id ?? Guid.Empty, baseVersion, dueDate, requestId), User, token), true, token);

    public async Task<IActionResult> OnPostReverseAsync(Guid occurrenceId, long occurrenceVersion, string reason, Guid requestId, DateOnly? reversalDate, CancellationToken token)
    {
        try
        {
            if (!Id.HasValue) return BadRequest();
            var view = await schedules.GetAsync(Id.Value, User, token);
            if (view is null || !view.Occurrences.Any(x => x.Id == occurrenceId)) return NotFound();
            return await ExecuteAsync(() => schedules.ReverseAccrualAsync(new(occurrenceId, occurrenceVersion, reason ?? "", requestId, reversalDate), User, token), true, token);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task<IActionResult> ExecuteAsync(Func<Task<JournalScheduleResult>> operation, bool openJournal, CancellationToken token)
    {
        foreach (var key in ModelState.Keys.Where(x => x == nameof(Input) || x.StartsWith(nameof(Input) + ".", StringComparison.Ordinal)).ToArray()) ModelState.Remove(key);
        // When no Input.* field is posted, Razor's complex binder can fall back
        // to unprefixed names for this unrelated configuration form.
        ModelState.Remove(nameof(ScheduleInput.Name));
        ModelState.Remove(nameof(ScheduleInput.Description));
        if (!ModelState.IsValid || !Id.HasValue) return BadRequest();
        try
        {
            var result = await operation();
            if (!result.Succeeded) { ModelState.AddModelError("", SOP.Localization.UiText.Message(result.Error ?? "The operation could not be completed.")); await LoadAsync(token); return Page(); }
            return openJournal && result.JournalId.HasValue ? RedirectToPage("/GeneralJournals/Overview", new { id = result.JournalId }) : RedirectToPage(new { id = Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    private async Task LoadAsync(CancellationToken token)
    {
        Items = await schedules.ListAsync(User, token);
        Document = Id.HasValue ? await schedules.GetAsync(Id.Value, User, token) : null;
        Today = Document is null ? await BusinessDateClock.CompanyTodayAsync(db, token) : await BusinessDateClock.TodayAsync(db, Document.BranchId, token);
        CanReverse = await permissions.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.Reverse);
        var action = Edit || Id.HasValue ? PermissionActions.Edit : PermissionActions.Create;
        CanConfigure = await permissions.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.Edit) &&
            await permissions.HasPermissionAsync(User, PermissionResources.GeneralJournal, action);
        if (CanConfigure && await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.GeneralJournal, token))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(User, PermissionResources.GeneralJournal, cancellationToken: token);
            CanConfigure = JournalScheduleService.RequiredFieldKeys.All(policy.CanEdit);
        }
        if (!ShowForm || !CanConfigure) return;
        using var entry = ShowForm && !Edit ? db.BeginTransactionEntry() : null;
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code, x.Code + " · " + x.Name)).ToArrayAsync(token);
        Currencies = await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted).OrderBy(x => x.CurrencyCode).Select(x => new Option(x.Id, x.CurrencyCode, x.CurrencyCode)).ToArrayAsync(token);
        Accounts = await db.FinanceAccounts.AsNoTracking().Where(x => x.IsPostable && x.AllowManualJournal && !x.IsControlAccount && !x.IsDeleted && x.Status == FinanceAccountStatuses.Active)
            .OrderBy(x => x.AccountNumber).Select(x => new Option(x.Id, x.Code, x.AccountNumber + " · " + x.Name)).ToArrayAsync(token);
        if (await permissions.HasPermissionAsync(User, PermissionResources.Department, PermissionActions.View))
            Departments = await db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code, x.Code + " · " + x.Name)).ToArrayAsync(token);
    }

    public sealed record Option(Guid Id, string Code, string Label);
    public sealed class ScheduleInput
    {
        [Required, StringLength(150)] public string Name { get; set; } = "";
        public Guid BranchId { get; set; }
        public Guid CurrencyId { get; set; }
        public string Kind { get; set; } = JournalScheduleKinds.Recurring;
        public string Frequency { get; set; } = JournalScheduleFrequencies.Monthly;
        [DataType(DataType.Date)] public DateOnly StartDate { get; set; }
        [DataType(DataType.Date)] public DateOnly EndDate { get; set; }
        [Range(0, 366)] public int ReversalOffsetDays { get; set; } = 1;
        [Required, StringLength(500)] public string Description { get; set; } = "";
        public Guid RequestId { get; set; } = Guid.NewGuid();
        public Guid? PreviousRevisionId { get; set; }
        public long BaseVersion { get; set; }
        public List<LineInput> Lines { get; set; } = [new(), new()];
    }
    public sealed class LineInput
    {
        public Guid FinanceAccountId { get; set; }
        public Guid? DepartmentId { get; set; }
        [Range(typeof(decimal), "0", "999999999999999.9999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] public decimal DebitAmount { get; set; }
        [Range(typeof(decimal), "0", "999999999999999.9999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] public decimal CreditAmount { get; set; }
        [Range(typeof(decimal), "0.00000001", "99999999999.99999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)] public decimal ExchangeRateSnapshot { get; set; } = 1;
        [StringLength(500)] public string? Description { get; set; }
    }
}
