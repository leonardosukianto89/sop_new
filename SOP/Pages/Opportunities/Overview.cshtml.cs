using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;

namespace SOP.Pages.Opportunities;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IOpportunityService opportunityService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";

    [BindProperty] public Guid EditBusinessPartnerId { get; set; }
    [BindProperty] public Guid EditCurrencyId { get; set; }
    [BindProperty] public string EditTitle { get; set; } = string.Empty;
    [BindProperty] public decimal EditEstimatedValue { get; set; }
    [BindProperty] public string EditSource { get; set; } = "Manual";
    [BindProperty] public int EditLeadScore { get; set; }
    [BindProperty] public string Stage { get; set; } = OpportunityStages.Qualified;
    [BindProperty] public int Probability { get; set; }
    [BindProperty] public DateTime ExpectedCloseDate { get; set; }
    [BindProperty] public Guid NewOwnerUserId { get; set; }
    [BindProperty] public string? TransferReason { get; set; }
    [BindProperty] public string ActivityType { get; set; } =
        OpportunityActivityTypes.FollowUp;
    [BindProperty] public string ActivitySubject { get; set; } = string.Empty;
    [BindProperty] public string ActivityStatus { get; set; } =
        OpportunityActivityStatuses.ToDo;
    [BindProperty] public DateTime ActivityDueAt { get; set; } =
        DateTime.UtcNow.Date.AddDays(1);
    [BindProperty] public string? ActivityNote { get; set; }
    [BindProperty] public string CloseReason { get; set; } = string.Empty;

    [TempData] public string? Flash { get; set; }

    public OpportunityDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<ActivityRow> Activities { get; private set; } = [];
    public IReadOnlyList<QuotationRow> Quotations { get; private set; } = [];
    public List<DocumentTab> DocumentTabs { get; } = [];
    public sealed record DocumentRow(Guid Id, string Number, string Status, string Page,
        Guid? TargetId = null, string? Fragment = null, string? SourceNumber = null,
        Guid? PrintDeliveryId = null);
    public sealed record DocumentTab(string Key, string Label, IReadOnlyList<DocumentRow> Rows);
    public IReadOnlyList<SelectListItem> BusinessPartnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> CurrencyOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> StageOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> OwnerOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ActivityTypeOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ActivityStatusOptions { get; private set; } = [];
    public int PageSize { get; private set; }
    public bool CanEdit { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await opportunityService.UpdateDetailsAsync(
            new UpdateOpportunityDetailsCommand(
                id,
                EditBusinessPartnerId,
                EditCurrencyId,
                EditTitle,
                EditEstimatedValue,
                EditSource,
                EditLeadScore,
                version),
            User);
        Flash = Message(result, "Detail Opportunity berhasil diperbarui.");
        return RedirectToPage("/Opportunities/Overview", new { id });
    }

    public async Task<IActionResult> OnPostStageAsync(Guid id, long version)
    {
        var result = await opportunityService.UpdateStageAsync(
            new UpdateOpportunityStageCommand(
                id,
                Stage,
                Probability,
                ExpectedCloseDate,
                version),
            User);
        Flash = Message(result, "Stage Opportunity berhasil diperbarui.");
        return RedirectToPage("/Opportunities/Overview", new { id });
    }

    public async Task<IActionResult> OnPostTransferOwnerAsync(Guid id, long version)
    {
        var result = await opportunityService.TransferOwnerAsync(
            new TransferOpportunityOwnerCommand(
                id,
                NewOwnerUserId,
                TransferReason,
                version),
            User);
        Flash = Message(result, "Owner Opportunity berhasil dipindahkan.");
        return RedirectToPage("/Opportunities/Overview", new { id });
    }

    public async Task<IActionResult> OnPostActivityAsync(Guid id, long version)
    {
        var result = await opportunityService.AddActivityAsync(
            new AddOpportunityActivityCommand(
                id,
                ActivityType,
                ActivitySubject,
                ActivityStatus,
                ActivityDueAt,
                ActivityNote,
                version),
            User);
        Flash = Message(result, "Activity Opportunity berhasil ditambahkan.");
        return RedirectToPage("/Opportunities/Overview", new { id });
    }

    public async Task<IActionResult> OnPostCloseAsync(
        Guid id,
        long version,
        bool won)
    {
        var result = await opportunityService.CloseAsync(
            new CloseOpportunityCommand(
                id,
                won,
                CloseReason,
                version),
            User);
        Flash = Message(
            result,
            won
                ? "Opportunity berhasil ditandai Won."
                : "Opportunity berhasil ditandai Lost.");
        return RedirectToPage("/Opportunities/Overview", new { id });
    }

    public async Task<IActionResult> OnPostEditActivityAsync(Guid id, Guid activityId, long version)
    {
        var result = await opportunityService.UpdateActivityAsync(new UpdateOpportunityActivityCommand(
            id, activityId, ActivityType, ActivitySubject, ActivityStatus, ActivityDueAt, ActivityNote, version), User);
        Flash = Message(result, "Opportunity activity updated.");
        return RedirectToPage("/Opportunities/Overview", new { id, tab = "activity" });
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Opportunity,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Opportunity,
            PermissionActions.Edit);
        PageSize = await preferences.GetListPageSizeAsync();
        await LoadOptionsAsync();

        Item = await (
            from opportunity in db.Opportunities.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on opportunity.BusinessPartnerId equals partner.Id
            join owner in db.Users.AsNoTracking()
                on opportunity.OwnerUserId equals owner.Id
            join currency in db.Currencies.AsNoTracking()
                on opportunity.CurrencyId equals currency.Id
            where opportunity.Id == Id && !opportunity.IsDeleted
            select new OpportunityDetails(
                opportunity.Id,
                opportunity.Number,
                opportunity.Title,
                opportunity.BusinessPartnerId,
                partner.Code,
                partner.Name,
                opportunity.OwnerUserId,
                owner.FullName,
                opportunity.CurrencyId,
                currency.CurrencyCode,
                currency.Name,
                opportunity.Stage,
                opportunity.Status,
                opportunity.Probability,
                opportunity.EstimatedValue,
                opportunity.ExpectedCloseDate,
                opportunity.Source,
                opportunity.LeadScore,
                opportunity.WonLostReason,
                opportunity.ClosedAt,
                opportunity.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }

        Stage = Item.Stage;
        Probability = Item.Probability;
        ExpectedCloseDate = Item.ExpectedCloseDate;
        EditBusinessPartnerId = Item.BusinessPartnerId;
        EditCurrencyId = Item.CurrencyId;
        EditTitle = Item.Title;
        EditEstimatedValue = Item.EstimatedValue;
        EditSource = Item.Source;
        EditLeadScore = Item.LeadScore;
        NewOwnerUserId = Item.OwnerUserId;
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);
        ActivityDueAt = DateTime.UtcNow.Date.AddDays(1);

        Fields =
        [
            RelatedField(
                "Business Partner",
                $"{Item.BusinessPartnerCode} · {Item.BusinessPartnerName}",
                "/MasterData/Overview",
                "business-partner",
                Item.BusinessPartnerId),
            RelatedField(
                "Currency",
                $"{Item.CurrencyCode} · {Item.CurrencyName}",
                "/MasterData/Overview",
                "currency",
                Item.CurrencyId),
            RelatedField(
                "Owner",
                Item.OwnerName,
                "/Users/Edit",
                null,
                Item.OwnerUserId),
            new("Stage", Item.Stage, null, null, null),
            new("Status", Item.Status, null, null, null),
            new("Probability", Item.Probability + "%", null, null, null),
            new("Estimated Value", $"{Item.CurrencyCode} {Item.EstimatedValue:N2}", null, null, null),
            new("Expected Close Date", Item.ExpectedCloseDate.ToString("yyyy-MM-dd"), null, null, null),
            new("Source", Item.Source, null, null, null),
            new("Lead Score", Item.LeadScore.ToString(), null, null, null),
            new("Won/Lost Reason", Item.WonLostReason ?? "-", null, null, null),
            new("Closed At", Item.ClosedAt?.ToString("yyyy-MM-dd HH:mm") ?? "-", null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];

        Activities = await db.OpportunityActivities.AsNoTracking()
            .Where(x => x.OpportunityId == Item.Id)
            .OrderBy(x => x.SequenceNumber)
            .Select(x => new ActivityRow(
                x.Id,
                x.SequenceNumber,
                x.ActivityType,
                x.Subject,
                x.Status,
                x.DueAt,
                x.Note))
            .ToListAsync();

        Quotations = await db.Quotations.AsNoTracking()
            .Where(x => x.OpportunityId == Item.Id)
            .OrderBy(x => x.Number)
            .Select(x => new QuotationRow(
                x.Id,
                x.Number,
                x.Status,
                x.QuotationDate,
                x.ValidUntil,
                x.GrandTotal))
            .ToListAsync();

        await LoadSalesDocumentsAsync();
        return Page();
    }

    private async Task LoadSalesDocumentsAsync()
    {
        var quotations = db.Quotations.Where(x => x.OpportunityId == Id);
        var orders = db.SalesOrders.Where(order => !order.IsDeleted &&
            ((order.QuotationId.HasValue && quotations.Any(quotation => quotation.Id == order.QuotationId.Value)) ||
             db.SalesOrderQuotations.Any(link => link.SalesOrderId == order.Id &&
                 quotations.Any(quotation => quotation.Id == link.QuotationId))));
        var invoices = db.SalesInvoices.Where(x => db.SalesInvoiceLines.Any(line =>
            line.SalesInvoiceId == x.Id && line.SalesOrderId.HasValue &&
            orders.Any(order => order.Id == line.SalesOrderId.Value)));
        if (await permissionChecker.HasPermissionAsync(User, PermissionResources.SalesOrder, PermissionActions.View))
        {
            DocumentTabs.Add(new("sales-orders", "Sales Order", await orders.OrderBy(x => x.Number)
                .Select(x => new DocumentRow(x.Id, x.Number, x.Status, "/SalesOrders/Overview", null, null, null, null)).ToListAsync()));
            DocumentTabs.Add(new("goods-issues", "Goods Issue", await (
                from issue in db.SalesGoodsIssues.AsNoTracking()
                join order in orders on issue.SalesOrderId equals order.Id
                orderby issue.IssueDate descending, issue.Number
                select new DocumentRow(issue.Id, issue.Number, issue.Status,
                    "/SalesOrders/Overview", order.Id, "sales-goods-issue", order.Number, null))
                .ToListAsync()));
            DocumentTabs.Add(new("delivery-orders", "Delivery Order", await (
                from delivery in db.OrderDeliveries.AsNoTracking()
                join link in db.SalesOrderDeliveries on delivery.Id equals link.OrderDeliveryId
                join order in orders on link.SalesOrderId equals order.Id
                orderby delivery.DeliveryDate descending, delivery.Number, order.Number
                select new DocumentRow(delivery.Id, delivery.Number, delivery.Status,
                    "/SalesLogistics/Delivery", order.Id, null, order.Number, delivery.Id))
                .ToListAsync()));
        }
        if (await permissionChecker.HasPermissionAsync(User, PermissionResources.SalesInvoice, PermissionActions.View))
            DocumentTabs.Add(new("sales-invoices", "Sales Invoice", await invoices.OrderBy(x => x.Number)
                .Select(x => new DocumentRow(x.Id, x.Number, x.Status, "/SalesInvoices/Overview", null, null, null, null)).ToListAsync()));
        if (await permissionChecker.HasPermissionAsync(User, PermissionResources.SalesInvoice, PermissionActions.View))
            DocumentTabs.Add(new("customer-returns", "Customer Return", await db.TradeReturns
                .Where(x => x.Direction == "Sales" && invoices.Any(invoice => invoice.Id == x.SourceInvoiceId))
                .OrderBy(x => x.Number)
                .Select(x => new DocumentRow(x.Id, x.Number, x.Status, "/Returns/Overview", null, null, null, null)).ToListAsync()));
    }

    private async Task LoadOptionsAsync()
    {
        BusinessPartnerOptions = await db.BusinessPartners.AsNoTracking()
            .Where(x =>
                x.Id == EditBusinessPartnerId && x.IsActive &&
                (x.PartnerType == "Customer" ||
                 x.PartnerType == "Both" ||
                 x.PartnerType == "Prospect"))
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        CurrencyOptions = await db.Currencies.AsNoTracking()
            .Where(x => x.Id == EditCurrencyId && x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new SelectListItem(
                x.CurrencyCode + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        StageOptions = OpportunityStages.OpenStages
            .Select(x => new SelectListItem(x, x))
            .ToList();
        OwnerOptions = await db.Users.AsNoTracking()
            .Where(x => x.Id == NewOwnerUserId && x.Status == UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new SelectListItem(
                x.FullName,
                x.Id.ToString()))
            .ToListAsync();
        ActivityTypeOptions = OpportunityActivityTypes.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
        ActivityStatusOptions = OpportunityActivityStatuses.All
            .Select(x => new SelectListItem(x, x))
            .ToList();
    }

    private static OverviewField RelatedField(
        string label,
        string value,
        string page,
        string? type,
        Guid id) =>
        new(label, value, page, type, id);

    private static string Message(OpportunityResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record OpportunityDetails(
        Guid Id,
        string Number,
        string Title,
        Guid BusinessPartnerId,
        string BusinessPartnerCode,
        string BusinessPartnerName,
        Guid OwnerUserId,
        string OwnerName,
        Guid CurrencyId,
        string CurrencyCode,
        string CurrencyName,
        string Stage,
        string Status,
        int Probability,
        decimal EstimatedValue,
        DateTime ExpectedCloseDate,
        string Source,
        int LeadScore,
        string? WonLostReason,
        DateTime? ClosedAt,
        long Version);

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);

    public sealed record ActivityRow(
        Guid Id,
        int Sequence,
        string ActivityType,
        string Subject,
        string Status,
        DateTime DueAt,
        string? Note);

    public sealed record QuotationRow(
        Guid Id,
        string Number,
        string Status,
        DateTime QuotationDate,
        DateTime ValidUntil,
        decimal GrandTotal);
}


