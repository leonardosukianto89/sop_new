using SOP.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;

namespace SOP.Pages.Opportunities;

public sealed class CreateModel(
    ApplicationDbContext db,
    IOpportunityService opportunityService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> BusinessPartnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> CurrencyOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> StageOptions { get; private set; } = [];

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
        var result = await opportunityService.CreateAsync(
            new CreateOpportunityCommand(
                Input.BusinessPartnerId,
                Input.OwnerUserId,
                Input.CurrencyId,
                Input.Title,
                Input.Stage,
                Input.Probability,
                Input.EstimatedValue,
                Input.ExpectedCloseDate,
                Input.Source,
                Input.LeadScore,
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

        return await this.ToTransactionAsync<SOPMODEL.Entities.Crm.Opportunity>(db, result.Id, "/Opportunities/Overview", "/Opportunities/Index");
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Opportunity,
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
            .Select(x => new SelectListItem(
                x.FullName,
                x.Id.ToString()))
            .ToListAsync();
        CurrencyOptions = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new SelectListItem(
                x.CurrencyCode + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        StageOptions = OpportunityStages.OpenStages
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
        if (Input.CurrencyId == Guid.Empty &&
            Guid.TryParse(CurrencyOptions.FirstOrDefault()?.Value, out var currencyId))
        {
            Input.CurrencyId = currencyId;
        }
    }

    public sealed class InputModel
    {
        public Guid BusinessPartnerId { get; set; }
        public Guid OwnerUserId { get; set; }
        public Guid CurrencyId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Stage { get; set; } = OpportunityStages.Qualified;
        public int Probability { get; set; } = 50;
        public decimal EstimatedValue { get; set; }
        public DateTime ExpectedCloseDate { get; set; } =
            DateTime.UtcNow.Date.AddDays(14);
        public string Source { get; set; } = "Manual";
        public int LeadScore { get; set; } = 50;
    }
}
