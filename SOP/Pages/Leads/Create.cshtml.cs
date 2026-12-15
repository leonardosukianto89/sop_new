using SOP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOP.Pages.Leads;

public sealed class CreateModel(
    ApplicationDbContext db,
    ILeadService leadService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> CurrencyOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        if (!ModelState.IsValid) return Page();

        var result = await leadService.CreateAsync(
            new CreateLeadCommand(
                Input.OwnerUserId,
                Input.CurrencyId,
                Input.Name,
                Input.CompanyName,
                Input.Email,
                Input.Phone,
                Input.Source,
                Input.Score,
                Input.EstimatedValue,
                Input.ExpectedCloseDate,
                "{}"),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }
        return await this.ToTransactionAsync<SOPMODEL.Entities.Crm.Lead>(db, result.Id, "/Leads/Overview", "/Leads/Index");
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User, PermissionResources.Lead, PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        OwnerOptions = await db.Users.AsNoTracking()
            .Where(x => x.Status == UserStatuses.Active && !x.IsDeleted)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToListAsync();
        CurrencyOptions = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new SelectListItem(
                x.CurrencyCode + " · " + x.Name, x.Id.ToString()))
            .ToListAsync();
        if (Input.OwnerUserId == Guid.Empty &&
            Guid.TryParse(OwnerOptions.FirstOrDefault()?.Value, out var ownerId))
        {
            Input.OwnerUserId = ownerId;
        }
        if (Input.CurrencyId == Guid.Empty &&
            Guid.TryParse(CurrencyOptions.FirstOrDefault()?.Value, out var currencyId))
        {
            Input.CurrencyId = currencyId;
        }
    }

    public sealed class InputModel
    {
        public Guid OwnerUserId { get; set; }
        public Guid CurrencyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? CompanyName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string Source { get; set; } = "Manual";
        public int Score { get; set; } = 50;
        public decimal EstimatedValue { get; set; }
        public DateTime ExpectedCloseDate { get; set; } =
            DateTime.UtcNow.Date.AddDays(30);
    }
}
