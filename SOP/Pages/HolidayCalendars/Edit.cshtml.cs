using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Core;

namespace SOP.Pages.HolidayCalendars;

public sealed class EditModel(
    ApplicationDbContext db,
    IHolidayCalendarService service,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<OptionItem> Companies { get; private set; } = [];
    public IReadOnlyList<OptionItem> Branches { get; private set; } = [];
    public IReadOnlyList<string> HolidayTypes => HolidayCalendarEventTypes.All;
    public bool CanDelete { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.HolidayCalendar,
                PermissionActions.Edit))
        {
            return Forbid();
        }
        var item = await db.HolidayCalendarEvents.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (item is null) return NotFound();
        await BindAsync(item);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.HolidayCalendar,
                PermissionActions.Delete))
        {
            return Forbid();
        }
        var result = await service.SoftDeleteAsync(
            User,
            Input.Id,
            Input.Version);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }
        return RedirectToPage(
            "/MasterData/Index",
            new { type = "holiday-calendar" });
    }

    private async Task BindAsync(HolidayCalendarEvent item)
    {
        Input = new InputModel
        {
            Id = item.Id,
            Code = item.Code,
            CompanyId = item.CompanyId,
            BranchId = item.BranchId,
            HolidayDate = item.HolidayDate,
            ReferenceCode = item.ReferenceCode,
            Name = item.Name,
            HolidayType = item.HolidayType,
            IsRecurringAnnual = item.IsRecurringAnnual,
            IsActive = item.IsActive,
            Description = item.Description,
            Version = item.Version
        };
        Companies = await db.Companies.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, x.DisplayName))
            .ToListAsync();
        Branches = await (
            from branch in db.Branches.AsNoTracking()
            join company in db.Companies.AsNoTracking()
                on branch.CompanyId equals company.Id
            where branch.IsActive && !company.IsDeleted
            orderby company.Code, branch.Code
            select new OptionItem(
                branch.Id,
                branch.Code,
                company.Code + " / " + branch.Name))
            .ToListAsync();
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.HolidayCalendar,
            PermissionActions.Delete);
    }

    public sealed record OptionItem(Guid Id, string Code, string Name);

    public sealed class InputModel
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public Guid CompanyId { get; set; }
        public Guid? BranchId { get; set; }
        public DateOnly HolidayDate { get; set; }
        public string? ReferenceCode { get; set; }
        public string Name { get; set; } = string.Empty;
        public string HolidayType { get; set; } =
            HolidayCalendarEventTypes.PublicHoliday;
        public bool IsRecurringAnnual { get; set; }
        public bool IsActive { get; set; }
        public string? Description { get; set; }
        public long Version { get; set; }
    }
}
