using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.Quotations;

public sealed class CreateModel(
    ApplicationDbContext db,
    IQuotationService quotationService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public string RequestId { get; set; } = Guid.NewGuid().ToString("N");
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public Guid? OpportunityId { get; set; }

    public IReadOnlyList<SelectListItem> CustomerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> CurrencyOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OpportunityOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PriceListOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PaymentTermOptions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync())
        {
            return Forbid();
        }
        Input.OpportunityId = OpportunityId ?? Guid.Empty;
        Input.QuotationDate = DateTime.UtcNow.Date;
        Input.ValidUntil = DateTime.UtcNow.Date.AddDays(await DefaultValidDaysAsync());
        Input.ExchangeRate = 1m;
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

        var result = await quotationService.CreateAsync(
            new CreateQuotationCommand(
                Input.OpportunityId,
                Input.SalesPriceListId,
                Input.PaymentTermId,
                Input.QuotationDate,
                Input.ValidUntil,
                Input.ExchangeRate,
                Input.Notes,
                Input.TermsAndConditions,
                RequestId, Input.CustomerId, Input.CurrencyId),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        return RedirectToPage(
            "/Quotations/Overview",
            new { id = result.Id });
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        OpportunityOptions = await (
            from opportunity in db.Opportunities.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on opportunity.BusinessPartnerId equals partner.Id
            join currency in db.Currencies.AsNoTracking()
                on opportunity.CurrencyId equals currency.Id
            where !opportunity.IsDeleted &&
                  
                  opportunity.Status == OpportunityStatuses.Open &&
                  opportunity.Stage != OpportunityStages.New &&
                  partner.IsActive &&
                  (partner.PartnerType == "Customer" ||
                   partner.PartnerType == "Both")
            orderby opportunity.Number descending
            select new SelectListItem(
                opportunity.Number + " · " + opportunity.Title + " · " +
                partner.Code + " · " + currency.CurrencyCode,
                opportunity.Id.ToString()))
            .Take(100).ToListAsync();
        OpportunityOptions = new[] { new SelectListItem("Buat langsung tanpa Opportunity", Guid.Empty.ToString()) }.Concat(OpportunityOptions).ToList();
        CustomerOptions = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive && (x.PartnerType == "Customer" || x.PartnerType == "Both"))
            .OrderBy(x => x.Name).Select(x => new SelectListItem(x.Code + " � " + x.Name, x.Id.ToString())).ToListAsync();
        CurrencyOptions = await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode).Select(x => new SelectListItem(x.CurrencyCode, x.Id.ToString())).ToListAsync();
        var selectedCurrencyId = await db.Opportunities.AsNoTracking()
            .Where(x => x.Id == Input.OpportunityId)
            .Select(x => (Guid?)x.CurrencyId)
            .SingleOrDefaultAsync();
        selectedCurrencyId ??= Input.CurrencyId;
        var priceListQuery = db.SalesPriceLists.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted);
        if (selectedCurrencyId.HasValue)
        {
            priceListQuery = priceListQuery.Where(x =>
                x.CurrencyId == selectedCurrencyId.Value);
        }
        PriceListOptions = [new SelectListItem("Tanpa Price List", "")];
        PriceListOptions = PriceListOptions.Concat(await priceListQuery
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync()).ToList();

        PaymentTermOptions = [new SelectListItem("Tanpa Payment Term", "")];
        PaymentTermOptions = PaymentTermOptions.Concat(await db.PaymentTerms.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                 x.AppliesTo == PaymentTermAppliesTo.Both))
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync()).ToList();
    }

    private async Task<int> DefaultValidDaysAsync()
    {
        var raw = await db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingKey == "sales.quotation_valid_days")
            .Select(x => x.Value)
            .SingleOrDefaultAsync();
        return int.TryParse(raw, out var value) && value > 0 ? value : 14;
    }

    public sealed class InputModel
    {
        public Guid? CustomerId { get; set; }
        public Guid? CurrencyId { get; set; }
        public Guid OpportunityId { get; set; }
        public Guid? SalesPriceListId { get; set; }
        public Guid? PaymentTermId { get; set; }
        public DateTime QuotationDate { get; set; }
        public DateTime ValidUntil { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        public string? Notes { get; set; }
        public string? TermsAndConditions { get; set; }
    }
}

