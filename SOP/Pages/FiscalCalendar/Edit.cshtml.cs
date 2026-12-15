using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.FiscalCalendar;

[Authorize]
public sealed class EditModel(
    ApplicationDbContext db,
    IFiscalCalendarService service,
    IPermissionChecker permissions) : PageModel
{
    public FiscalYear FiscalYear { get; private set; } = null!;
    public bool CanDelete { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissions.HasPermissionAsync(
                User, PermissionResources.FiscalPeriod,
                PermissionActions.Edit))
        {
            return Forbid();
        }
        if (!await LoadAsync(id)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        Guid id,
        long version,
        CancellationToken cancellationToken)
    {
        var result = await service.SoftDeleteYearAsync(
            User, id, version, cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id });
        }
        TempData["Success"] = $"Fiscal Year {result.Code} berhasil diarsipkan.";
        return RedirectToPage("/FiscalCalendar/Index");
    }

    private async Task<bool> LoadAsync(Guid id)
    {
        FiscalYear = await db.FiscalYears.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted) ?? null!;
        if (FiscalYear is null) return false;
        CanDelete = await permissions.HasPermissionAsync(
            User, PermissionResources.FiscalPeriod,
            PermissionActions.Delete);
        return true;
    }
}
