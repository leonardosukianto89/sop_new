using System.ComponentModel.DataAnnotations;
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
public sealed class CreateModel(
    ApplicationDbContext db,
    IFiscalCalendarService service,
    IPermissionChecker permissions) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<string> CalendarTypes => FiscalCalendarTypes.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await SetDefaultsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!ModelState.IsValid) return Page();

        var result = await service.CreateYearAsync(
            User,
            new CreateFiscalYearCommand(
                Input.ReferenceCode,
                Input.Name,
                Input.CalendarType,
                Input.StartDate,
                Input.EndDate),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                result.Error ?? "Fiscal Year gagal dibuat.");
            return Page();
        }
        TempData["Success"] = $"Fiscal Year {result.Code} berhasil dibuat.";
        return RedirectToPage("/FiscalCalendar/Overview", new { id = result.EntityId });
    }

    private async Task SetDefaultsAsync()
    {
        var month = await db.Companies.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .Select(x => (int?)x.FiscalYearStartMonth)
            .FirstOrDefaultAsync() ?? 1;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var year = today.Month >= month ? today.Year : today.Year - 1;
        Input.StartDate = new DateOnly(year, month, 1);
        Input.EndDate = Input.StartDate.AddYears(1).AddDays(-1);
        Input.Name = $"Fiscal Year {year}";
        Input.ReferenceCode = $"FISCAL-{year}";
    }

    private Task<bool> CanCreateAsync() => permissions.HasPermissionAsync(
        User, PermissionResources.FiscalPeriod, PermissionActions.Create);

    public sealed class InputModel
    {
        [MaxLength(100)] public string? ReferenceCode { get; set; }
        [Required, MaxLength(100)] public string Name { get; set; } = string.Empty;
        [Required] public string CalendarType { get; set; } =
            FiscalCalendarTypes.Monthly;
        [Required] public DateOnly StartDate { get; set; }
        [Required] public DateOnly EndDate { get; set; }
    }
}
