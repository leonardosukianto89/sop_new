using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.FiscalCalendar;

[Authorize]
public sealed class EditPeriodModel(
    ApplicationDbContext db,
    IPermissionChecker permissions) : PageModel
{
    public FiscalYear FiscalYear { get; private set; } = null!;
    public FiscalPeriod Period { get; private set; } = null!;
    public string PeriodCode => $"{FiscalYear.Code}-P{Period.PeriodNo:00}";
    public bool CanAutosave => FiscalYear.Status == FiscalYearStatuses.Draft;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissions.HasPermissionAsync(
                User, PermissionResources.FiscalPeriod,
                PermissionActions.Edit))
        {
            return Forbid();
        }
        Period = await db.FiscalPeriods.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id) ?? null!;
        if (Period is null) return NotFound();
        FiscalYear = await db.FiscalYears.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == Period.FiscalYearId &&
                !x.IsDeleted) ?? null!;
        return FiscalYear is null ? NotFound() : Page();
    }
}
