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
public sealed class PeriodModel(
    ApplicationDbContext db,
    IFiscalCalendarService service,
    IPermissionChecker permissions,
    UiPreferenceService preferences) : PageModel
{
    public FiscalYear FiscalYear { get; private set; } = null!;
    public FiscalPeriod Period { get; private set; } = null!;
    public IReadOnlyList<LockRow> Locks { get; private set; } = [];
    public IReadOnlyList<ReopenRow> ReopenHistory { get; private set; } = [];
    public IReadOnlyList<TaskRow> ClosingTasks { get; private set; } = [];
    public IReadOnlyList<ExceptionRow> PostingExceptions { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanClose { get; private set; }
    public bool CanRequestReopen { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanReject { get; private set; }
    public int PageSize { get; private set; } = 10;
    public string PeriodCode => $"{FiscalYear.Code}-P{Period.PeriodNo:00}";

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanAsync(PermissionActions.View)) return Forbid();
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostCloseModuleAsync(
        Guid id,
        Guid lockId,
        long version,
        string targetStatus,
        string reason,
        CancellationToken cancellationToken)
    {
        var result = await service.ChangeModuleLockAsync(
            User,
            new ChangeFiscalModuleLockCommand(
                lockId, version, targetStatus, reason),
            cancellationToken);
        SetResult(result, "Module lock berhasil diubah.");
        return RedirectToPage(null, null, new { id }, "module-lock");
    }

    public async Task<IActionResult> OnPostRequestReopenAsync(
        Guid id,
        Guid lockId,
        long version,
        string reason,
        CancellationToken cancellationToken)
    {
        var result = await service.RequestReopenAsync(
            User, lockId, version, reason, cancellationToken);
        SetResult(result, "Permintaan reopen berhasil dibuat.");
        return RedirectToPage(null, null, new { id }, "reopen-history");
    }

    public async Task<IActionResult> OnPostDecideReopenAsync(
        Guid id,
        Guid requestId,
        long version,
        bool approve,
        string? note,
        CancellationToken cancellationToken)
    {
        var result = await service.DecideReopenAsync(
            User, requestId, version, approve, note, cancellationToken);
        SetResult(
            result,
            approve ? "Permintaan reopen disetujui." : "Permintaan reopen ditolak.");
        return RedirectToPage(null, null, new { id }, "reopen-history");
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        Period = await db.FiscalPeriods.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id) ?? null!;
        if (Period is null) return false;
        FiscalYear = await db.FiscalYears.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == Period.FiscalYearId &&
                !x.IsDeleted) ?? null!;
        if (FiscalYear is null) return false;

        Locks = await db.FiscalPeriodModuleLocks.AsNoTracking()
            .Where(x => x.FiscalPeriodId == id)
            .OrderBy(x => x.Module)
            .Select(x => new LockRow(
                x.Id,
                x.Module,
                x.Status,
                x.Reason,
                x.ClosedAt,
                x.Version,
                db.FiscalPeriodReopenRequests.Any(request =>
                    request.FiscalPeriodModuleLockId == x.Id &&
                    request.Status == FiscalReopenStatuses.PendingApproval)))
            .ToListAsync();

        ReopenHistory = await (
            from request in db.FiscalPeriodReopenRequests.AsNoTracking()
            join item in db.FiscalPeriodModuleLocks.AsNoTracking()
                on request.FiscalPeriodModuleLockId equals item.Id
            where item.FiscalPeriodId == id
            orderby request.RequestedAt descending
            select new ReopenRow(
                request.Id,
                item.Module,
                request.FromStatus,
                request.TargetStatus,
                request.Status,
                request.Reason,
                request.RequestedAt,
                request.DecidedAt,
                request.DecisionNote,
                request.Version))
            .ToListAsync();

        ClosingTasks = await db.WorkTasks.AsNoTracking()
            .Where(x => x.Resource == PermissionResources.FiscalPeriod &&
                        x.EntityId == id)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new TaskRow(
                x.Id, x.Number, x.Title, x.Status, x.DueAt))
            .ToListAsync();

        PostingExceptions = await db.FiscalPostingExceptions.AsNoTracking()
            .Where(x => x.FiscalPeriodId == id)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new ExceptionRow(
                x.Id,
                x.Module,
                x.PostingDate,
                x.Reason,
                x.Resource,
                x.EntityId,
                x.CreatedAt))
            .ToListAsync();

        CanEdit = await CanAsync(PermissionActions.Edit);
        CanClose = await CanAsync(PermissionActions.Edit);
        CanRequestReopen = await CanAsync(PermissionActions.RequestRevision);
        CanApprove = await CanAsync(PermissionActions.Approve);
        CanReject = await CanAsync(PermissionActions.Reject);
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

    public sealed record LockRow(
        Guid Id,
        string Module,
        string Status,
        string? Reason,
        DateTime? ClosedAt,
        long Version,
        bool HasPendingReopen);

    public sealed record ReopenRow(
        Guid Id,
        string Module,
        string FromStatus,
        string TargetStatus,
        string Status,
        string Reason,
        DateTime RequestedAt,
        DateTime? DecidedAt,
        string? DecisionNote,
        long Version);

    public sealed record TaskRow(
        Guid Id,
        string Number,
        string Title,
        string Status,
        DateTime? DueAt);

    public sealed record ExceptionRow(
        Guid Id,
        string Module,
        DateOnly PostingDate,
        string Reason,
        string? Resource,
        Guid? EntityId,
        DateTime CreatedAt);
}
