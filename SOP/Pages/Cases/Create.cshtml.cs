using SOP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Service;

namespace SOP.Pages.Cases;

public sealed class CreateModel(
    ApplicationDbContext db,
    IServiceCaseService serviceCaseService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> BusinessPartnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PriorityOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OriginOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await serviceCaseService.CreateAsync(
            new CreateServiceCaseCommand(
                Input.BusinessPartnerId,
                Input.OwnerUserId,
                Input.Subject,
                Input.Description,
                Input.Priority,
                Input.Origin,
                Input.ContactName,
                Input.ContactEmail,
                Input.ContactPhone,
                Input.TargetResolutionAt,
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

        return await this.ToTransactionAsync<SOPMODEL.Entities.Service.ServiceCase>(db, result.Id, "/Cases/Overview", "/Cases/Index");
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Case,
            PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        BusinessPartnerOptions = await db.BusinessPartners.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (x.PartnerType == "Customer" ||
                 x.PartnerType == "Both" ||
                 x.PartnerType == "Prospect"))
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        OwnerOptions = await db.Users.AsNoTracking()
            .Where(x => x.Status == UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(x.FullName, x.Id.ToString()))
            .ToListAsync();
        PriorityOptions = ServiceCasePriorities.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        OriginOptions = ServiceCaseOrigins.All
            .Select(x => new SelectListItem(x, x))
            .ToList();

        if (Input.BusinessPartnerId == Guid.Empty &&
            Guid.TryParse(BusinessPartnerOptions.FirstOrDefault()?.Value, out var partnerId))
        {
            Input.BusinessPartnerId = partnerId;
        }
        if (Input.OwnerUserId == Guid.Empty &&
            Guid.TryParse(OwnerOptions.FirstOrDefault()?.Value, out var ownerId))
        {
            Input.OwnerUserId = ownerId;
        }
    }

    public sealed class InputModel
    {
        public Guid BusinessPartnerId { get; set; }
        public Guid OwnerUserId { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Priority { get; set; } = ServiceCasePriorities.Medium;
        public string Origin { get; set; } = ServiceCaseOrigins.Phone;
        public string? ContactName { get; set; }
        public string? ContactEmail { get; set; }
        public string? ContactPhone { get; set; }
        public DateTime? TargetResolutionAt { get; set; } =
            DateTime.UtcNow.AddDays(1);
    }
}
