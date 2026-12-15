using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.FiscalCalendar;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IFiscalCalendarService service,
    IPermissionChecker permissions,
    UiPreferenceService preferences) : PageModel
{
    public FiscalYear FiscalYear { get; private set; } = null!;
    public IReadOnlyList<PeriodRow> Periods { get; private set; } = [];
    public IReadOnlyList<TaskRow> ClosingTasks { get; private set; } = [];
    public IReadOnlyList<ReopenRow> ReopenHistory { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanCreate { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanClose { get; private set; }
    public bool CanDelete { get; private set; }
    public int PageSize { get; private set; } = 10;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanAsync(PermissionActions.View)) return Forbid();
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostOpenAsync(
        Guid id,
        long version,
        CancellationToken cancellationToken)
    {
        var result = await service.OpenYearAsync(
            User, id, version, cancellationToken);
        SetResult(result, "Fiscal Year berhasil dibuka.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostCloseYearAsync(
        Guid id,
        long version,
        string reason,
        CancellationToken cancellationToken)
    {
        var result = await service.CloseYearAsync(
            User,
            new CloseFiscalYearCommand(id, version, reason),
            cancellationToken);
        SetResult(result, "Fiscal Year berhasil ditutup.");
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAddPeriodAsync(
        Guid id,
        long version,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken cancellationToken)
    {
        var result = await service.CreatePeriodAsync(
            User,
            new CreateFiscalPeriodCommand(
                id, version, name, startDate, endDate),
            cancellationToken);
        SetResult(result, "Fiscal Period berhasil ditambahkan.");
        return RedirectToPage(null, null, new { id }, "period");
    }

    public async Task<IActionResult> OnPostDeletePeriodAsync(
        Guid id,
        Guid periodId,
        long version,
        CancellationToken cancellationToken)
    {
        var result = await service.DeletePeriodAsync(
            User,
            new DeleteFiscalPeriodCommand(periodId, version),
            cancellationToken);
        SetResult(result, "Fiscal Period berhasil dihapus.");
        return RedirectToPage(null, null, new { id }, "period");
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        FiscalYear = await db.FiscalYears.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted) ?? null!;
        if (FiscalYear is null) return false;

        var periods = await db.FiscalPeriods.AsNoTracking()
            .Where(x => x.FiscalYearId == id)
            .OrderBy(x => x.PeriodNo)
            .ToListAsync();
        var periodIds = periods.Select(x => x.Id).ToArray();
        var locks = await db.FiscalPeriodModuleLocks.AsNoTracking()
            .Where(x => periodIds.Contains(x.FiscalPeriodId))
            .ToListAsync();
        Periods = periods.Select(period =>
        {
            var periodLocks = locks
                .Where(x => x.FiscalPeriodId == period.Id)
                .ToList();
            return new PeriodRow(
                period.Id,
                period.PeriodNo,
                PeriodCode(FiscalYear.Code, period.PeriodNo),
                period.Name,
                period.StartDate,
                period.EndDate,
                period.Status,
                period.Version,
                periodLocks.Count(x => x.Status == FiscalPeriodStatuses.Open),
                periodLocks.Count(x => x.Status == FiscalPeriodStatuses.SoftClosed),
                periodLocks.Count(x => x.Status == FiscalPeriodStatuses.HardClosed));
        }).ToList();

        ClosingTasks = await db.WorkTasks.AsNoTracking()
            .Where(x => x.Resource == PermissionResources.FiscalPeriod &&
                        x.EntityId != null &&
                        periodIds.Contains(x.EntityId.Value))
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new TaskRow(
                x.Id,
                x.Number,
                x.Title,
                x.Status,
                x.DueAt,
                x.EntityId!.Value))
            .ToListAsync();

        ReopenHistory = await (
            from request in db.FiscalPeriodReopenRequests.AsNoTracking()
            join item in db.FiscalPeriodModuleLocks.AsNoTracking()
                on request.FiscalPeriodModuleLockId equals item.Id
            join period in db.FiscalPeriods.AsNoTracking()
                on item.FiscalPeriodId equals period.Id
            where period.FiscalYearId == id
            orderby request.RequestedAt descending
            select new ReopenRow(
                request.Id,
                PeriodCode(FiscalYear.Code, period.PeriodNo),
                item.Module,
                request.FromStatus,
                request.TargetStatus,
                request.Status,
                request.RequestedAt,
                request.DecidedAt,
                request.Reason))
            .ToListAsync();

        CanEdit = await CanAsync(PermissionActions.Edit);
        CanCreate = await CanAsync(PermissionActions.Create);
        CanSubmit = await CanAsync(PermissionActions.Submit);
        CanClose = await CanAsync(PermissionActions.Post);
        CanDelete = await CanAsync(PermissionActions.Delete);
        PageSize = await preferences.GetListPageSizeAsync();
        return true;
    }

    private Task<bool> CanAsync(string action) => permissions.HasPermissionAsync(
        User, PermissionResources.FiscalPeriod, action);

    private void SetResult(MasterMutationResult result, string success)
    {
        if (result.Succeeded) TempData["Success"] = success;
        else TempData["Error"] = result.Error;
    }

    private static string PeriodCode(string yearCode, int periodNo) =>
        $"{yearCode}-P{periodNo:00}";

    public sealed record PeriodRow(
        Guid Id,
        int PeriodNo,
        string Code,
        string Name,
        DateOnly StartDate,
        DateOnly EndDate,
        string Status,
        long Version,
        int OpenLocks,
        int SoftClosedLocks,
        int HardClosedLocks);

    public sealed record TaskRow(
        Guid Id,
        string Number,
        string Title,
        string Status,
        DateTime? DueAt,
        Guid PeriodId);

    public sealed record ReopenRow(
        Guid Id,
        string PeriodCode,
        string Module,
        string FromStatus,
        string TargetStatus,
        string Status,
        DateTime RequestedAt,
        DateTime? DecidedAt,
        string Reason);
}
