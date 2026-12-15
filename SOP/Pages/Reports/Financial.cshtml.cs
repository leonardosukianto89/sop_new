using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPDB.Reporting;
using SOPDB.Persistence;
using SOPDB.Services;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;

namespace SOP.Pages.Reports;

public sealed class FinancialModel(FinancialReports reports, FinancialReportExports exports, ApplicationDbContext db, IBudgetService? budgets = null) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Report { get; set; } = "trial-balance";
    [BindProperty(SupportsGet = true)] public DateOnly From { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly To { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? BranchId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? DepartmentId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? BudgetVersionId { get; set; }
    public ReportTable? Table { get; private set; }
    public bool CanExport { get; private set; }
    public bool IsReconciliation => Report is "ar-ap-controls" or "ar-ap-sources";
    public bool IsWithholding => Report == "withholding";
    public bool IsBudget => Report == "budget-actual";
    public IReadOnlyList<BudgetSummary> BudgetVersions { get; private set; } = [];
    public string StatusLabel(string value) => value switch
    {
        "NeedsReconciliation" => "Needs reconciliation", "SourceMatches" => "Source matches", "MissingSourcePosting" => "Missing source posting",
        "SourceAmountMismatch" => "Source amount mismatch", "IncompleteHistory" => "Incomplete settlement history",
        "ForeignCarryingValueRequired" => "Foreign currency carrying value required", "CorrectionRequired" => "Correction required",
        "CancellationConfirmed" => "Cancellation confirmed", "AwaitingCertificate" => "Awaiting certificate", _ => value
    };
    public IReadOnlyList<ScopeOption> Branches { get; private set; } = [];
    public IReadOnlyList<ScopeOption> Departments { get; private set; } = [];
    public string BranchLabel => BranchId.HasValue ? Branches.FirstOrDefault(x => x.Id == BranchId)?.Label ?? "Selected branch unavailable" : "All allowed branches";
    public string DepartmentLabel => DepartmentId.HasValue ? Departments.FirstOrDefault(x => x.Id == DepartmentId)?.Label ?? "Selected department unavailable" : "All allowed departments";
    public sealed record ScopeOption(Guid Id, string Label);
    public IReadOnlyList<FinancialReportDefinition> Definitions => FinancialReports.Definitions;
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        Table = null;
        await LoadFiltersAsync(token);
        var today = await BusinessDateClock.CompanyTodayAsync(db, token);
        if (!Request.Query.ContainsKey(nameof(From))) From = new(today.Year, 1, 1);
        if (!Request.Query.ContainsKey(nameof(To))) To = today;
        if (IsReconciliation) From = To;
        if (!ModelState.IsValid) return Page();
        try
        {
            await LoadBudgetVersionsAsync(token);
            Table = await reports.RunAsync(new(Report, From, To, BranchId, DepartmentId, BudgetVersionId), User, token: token);
            var permissions = new SOPDB.Security.PermissionChecker(db);
            CanExport = await permissions.HasPermissionAsync(User, SOPDB.Security.PermissionResources.Reporting, SOPDB.Security.PermissionActions.Export) &&
                await permissions.HasPermissionAsync(User, SOPDB.Security.PermissionResources.GeneralJournal, SOPDB.Security.PermissionActions.Export) &&
                (!(IsReconciliation || IsWithholding || Report == "fx-valuations") || await permissions.HasPermissionAsync(User, SOPDB.Security.PermissionResources.Payment, SOPDB.Security.PermissionActions.Export));
            if (IsReconciliation)
            {
                var visible = Table.Rows.Select(x => x.GetValueOrDefault("BranchId")).OfType<Guid>().ToHashSet();
                Branches = Branches.Where(x => visible.Contains(x.Id)).ToArray();
            }
            return Page();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException exception) { ModelState.AddModelError("", exception.Message); return Page(); }
    }
    public async Task<IActionResult> OnPostExportAsync(string format, CancellationToken token)
    {
        await LoadFiltersAsync(token);
        if (IsReconciliation) From = To;
        if (!ModelState.IsValid || From == default || To == default) return BadRequest();
        if (format is not "CSV" and not "XLSX" and not "PDF") return BadRequest();
        SOPAPPLICATION.Reporting.ReportRunResult result;
        try { await LoadBudgetVersionsAsync(token); result = await exports.QueueAsync(new(Report, From, To, BranchId, DepartmentId, BudgetVersionId), format, User, token); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException exception) { ModelState.AddModelError("", exception.Message); return Page(); }
        if (!result.Succeeded) { ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? [])); return Page(); }
        return RedirectToPage("/Reports/Overview", new { type = "execution", id = result.ExecutionId });
    }

    private async Task LoadBudgetVersionsAsync(CancellationToken token)
    {
        if (!IsBudget) return;
        var reader = budgets ?? new SOPDB.Finance.BudgetService(db, new SOPDB.Security.PermissionChecker(db),
            new SOPDB.Finance.GeneralJournalService(db, new SOPDB.Security.PermissionChecker(db), new TransactionNumberService(db), new AuditService(db)),
            new TransactionNumberService(db), new AuditService(db));
        BudgetVersions = (await reader.ListAsync(User, token)).Where(x => x.Status != SOPMODEL.Entities.Finance.BudgetStatuses.Draft).ToArray();
    }

    private async Task LoadFiltersAsync(CancellationToken token)
    {
        // Initialize scope before querying master options, including invalid requests.
        await db.ConfigureRecordScopeAsync(User, token);
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new ScopeOption(x.Id, x.Code + " · " + x.Name)).ToListAsync(token);
        Departments = await db.Departments.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Code)
            .Select(x => new ScopeOption(x.Id, x.Code + " · " + x.Name)).ToListAsync(token);
        if (BranchId.HasValue && !Branches.Any(x => x.Id == BranchId))
            ModelState.AddModelError(nameof(BranchId), "Selected branch is unavailable in your access scope.");
        if (DepartmentId.HasValue && !Departments.Any(x => x.Id == DepartmentId))
            ModelState.AddModelError(nameof(DepartmentId), "Selected department is unavailable in your access scope.");
    }
}
