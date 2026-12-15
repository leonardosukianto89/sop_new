using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Crm;

namespace SOP.Pages.Leads;

public sealed class OverviewModel(
    ApplicationDbContext db,
    ILeadService leadService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty] public Guid? BusinessPartnerId { get; set; }
    [BindProperty] public string OpportunityTitle { get; set; } = string.Empty;
    [BindProperty] public int Probability { get; set; } = 50;
    [TempData] public string? Flash { get; set; }
    [TempData] public bool FlashIsError { get; set; }

    public LeadDetails? Item { get; private set; }
    public IReadOnlyList<SelectListItem> PartnerOptions { get; private set; } = [];
    public bool CanConvert { get; private set; }
    public bool CanEdit { get; private set; }
    [BindProperty] public EditLeadInput Edit { get; set; } = new();
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> CurrencyOptions { get; private set; } = [];
    public sealed class EditLeadInput
    {
        public Guid OwnerUserId { get; set; }
        public Guid CurrencyId { get; set; }
        public string Name { get; set; } = "";
        public string? CompanyName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string Source { get; set; } = "Manual";
        public int Score { get; set; }
        public decimal EstimatedValue { get; set; }
        public DateTime ExpectedCloseDate { get; set; }
    }
    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await leadService.UpdateAsync(new UpdateLeadCommand(id, Edit.OwnerUserId,
            Edit.CurrencyId, Edit.Name, Edit.CompanyName, Edit.Email, Edit.Phone, Edit.Source,
            Edit.Score, Edit.EstimatedValue, Edit.ExpectedCloseDate, version), User);
        Flash = result.Succeeded ? "Lead updated." : SOP.Localization.UiText.Messages(result.Errors ?? []);
        FlashIsError = !result.Succeeded;
        return RedirectToPage("/Leads/Overview", new { id });
    }

    public Task<IActionResult> OnGetAsync() => LoadAsync();

    public async Task<IActionResult> OnPostConvertAsync(Guid id, long version)
    {
        var result = await leadService.ConvertToOpportunityAsync(
            new ConvertLeadToOpportunityCommand(
                id,
                BusinessPartnerId,
                OpportunityTitle,
                Probability,
                version),
            User);
        if (!result.Succeeded)
        {
            Flash = SOP.Localization.UiText.Messages(result.Errors ?? []);
            FlashIsError = true;
            return RedirectToPage("/Leads/Overview", new { id });
        }
        return RedirectToPage(
            "/Opportunities/Overview",
            new { id = result.OpportunityId });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Lead, PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(User, PermissionResources.Lead, PermissionActions.Edit);
        CanConvert = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Lead, PermissionActions.Edit) &&
            await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Opportunity, PermissionActions.Create);
        Item = await (
            from lead in db.Leads.AsNoTracking()
            join owner in db.Users.AsNoTracking()
                on lead.OwnerUserId equals owner.Id
            join currency in db.Currencies.AsNoTracking()
                on lead.CurrencyId equals currency.Id
            where lead.Id == Id && !lead.IsDeleted
            select new LeadDetails(
                lead.Id,
                lead.Number,
                lead.Name,
                lead.CompanyName,
                lead.Email,
                lead.Phone,
                owner.FullName,
                currency.CurrencyCode,
                lead.Status,
                lead.Source,
                lead.Score,
                lead.EstimatedValue,
                lead.ExpectedCloseDate,
                lead.ConvertedBusinessPartnerId,
                lead.ConvertedOpportunityId,
                lead.Version))
            .SingleOrDefaultAsync();
        if (Item is null) return NotFound();

        var leadRecord = await db.Leads.AsNoTracking().SingleAsync(x => x.Id == Id);
        Edit = new EditLeadInput { OwnerUserId = leadRecord.OwnerUserId, CurrencyId = leadRecord.CurrencyId,
            Name = leadRecord.Name, CompanyName = leadRecord.CompanyName, Email = leadRecord.Email,
            Phone = leadRecord.Phone, Source = leadRecord.Source, Score = leadRecord.Score,
            EstimatedValue = leadRecord.EstimatedValue, ExpectedCloseDate = leadRecord.ExpectedCloseDate };
        OwnerOptions = [new SelectListItem(Item.Owner, leadRecord.OwnerUserId.ToString())];
        CurrencyOptions = [new SelectListItem(Item.CurrencyCode, leadRecord.CurrencyId.ToString())];
        OpportunityTitle = string.IsNullOrWhiteSpace(OpportunityTitle)
            ? $"Opportunity - {Item.CompanyName ?? Item.Name}"
            : OpportunityTitle;
        PartnerOptions = new[]
            {
                new SelectListItem(
                    "Buat Customer baru dari Lead", string.Empty)
            }
            .Concat(await db.BusinessPartners.AsNoTracking()
                .Where(x => x.Id == BusinessPartnerId && x.IsActive &&
                            (x.PartnerType == "Customer" ||
                             x.PartnerType == "Both" ||
                             x.PartnerType == "Prospect"))
                .OrderBy(x => x.Code)
                .Select(x => new SelectListItem(
                    x.Code + " · " + x.Name, x.Id.ToString()))
                .ToListAsync())
            .ToList();
        return Page();
    }

    public sealed record LeadDetails(
        Guid Id,
        string Number,
        string Name,
        string? CompanyName,
        string? Email,
        string? Phone,
        string Owner,
        string CurrencyCode,
        string Status,
        string Source,
        int Score,
        decimal EstimatedValue,
        DateTime ExpectedCloseDate,
        Guid? ConvertedBusinessPartnerId,
        Guid? ConvertedOpportunityId,
        long Version);
}
