using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Core;

namespace SOP.Pages.HolidayCalendars;

public sealed class CreateModel(
    ApplicationDbContext db,
    IHolidayCalendarService service,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<OptionItem> Companies { get; private set; } = [];
    public IReadOnlyList<OptionItem> Branches { get; private set; } = [];
    public IReadOnlyList<string> HolidayTypes => HolidayCalendarEventTypes.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.HolidayCalendar,
                PermissionActions.Create))
        {
            return Forbid();
        }
        Input.HolidayDate = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        Input.HolidayType = HolidayCalendarEventTypes.PublicHoliday;
        await PrefillAsync();
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.HolidayCalendar,
                PermissionActions.Create))
        {
            return Forbid();
        }
        if (Input.HolidayType == HolidayCalendarEventTypes.CompanyHoliday)
        {
            Input.BranchId = null;
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync();
            return Page();
        }
        var result = await service.CreateAsync(
            User,
            new CreateHolidayCalendarEventCommand(
                Input.CompanyId,
                Input.BranchId,
                Input.HolidayDate,
                Input.ReferenceCode,
                Input.Name,
                Input.HolidayType,
                Input.IsRecurringAnnual,
                Input.Description));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Gagal membuat Holiday Calendar.");
            await LoadOptionsAsync();
            return Page();
        }
        return RedirectToPage(
            "/MasterData/Overview",
            new { type = "holiday-calendar", id = result.EntityId });
    }

    private async Task PrefillAsync()
    {
        var parentType = ParentType?.Trim().ToLowerInvariant();
        if (parentType == "company" && ParentId.HasValue)
        {
            Input.CompanyId = ParentId.Value;
            return;
        }
        if (parentType == "branch" && ParentId.HasValue)
        {
            var branch = await db.Branches.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == ParentId.Value && x.IsActive);
            if (branch is not null)
            {
                Input.CompanyId = branch.CompanyId;
                Input.BranchId = branch.Id;
                Input.HolidayType = HolidayCalendarEventTypes.BranchHoliday;
            }
        }
    }

    private async Task LoadOptionsAsync()
    {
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
        if (Input.CompanyId == Guid.Empty && Companies.Count > 0)
        {
            Input.CompanyId = Companies[0].Id;
        }
    }

    public sealed record OptionItem(Guid Id, string Code, string Name);

    public sealed class InputModel
    {
        [Required] public Guid CompanyId { get; set; }
        public Guid? BranchId { get; set; }
        [Required] public DateOnly HolidayDate { get; set; }
        [StringLength(100)] public string? ReferenceCode { get; set; }
        [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
        [Required, StringLength(30)] public string HolidayType { get; set; } =
            HolidayCalendarEventTypes.PublicHoliday;
        public bool IsRecurringAnnual { get; set; }
        [StringLength(2000)] public string? Description { get; set; }
    }
}
