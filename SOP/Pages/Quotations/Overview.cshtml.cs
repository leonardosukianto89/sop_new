using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPAPPLICATION.Workflow;
using SOPMODEL.Entities.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Pages.Quotations;

public sealed class OverviewModel(
    ApplicationDbContext db,
    IQuotationService quotationService,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences,
    IWorkflowRuntimeService workflowService) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }

    [BindProperty] public Guid? EditSalesPriceListId { get; set; }
    [BindProperty] public Guid? EditPaymentTermId { get; set; }
    [BindProperty] public DateTime EditQuotationDate { get; set; } = DateTime.UtcNow.Date;
    [BindProperty] public DateTime EditValidUntil { get; set; } = DateTime.UtcNow.Date.AddDays(14);
    [BindProperty] public decimal EditExchangeRate { get; set; } = 1m;
    [BindProperty] public string? EditNotes { get; set; }
    [BindProperty] public string? EditTermsAndConditions { get; set; }
    [BindProperty] public Guid ProductId { get; set; }
    [BindProperty] public Guid? UnitOfMeasureId { get; set; }
    [BindProperty] public decimal Quantity { get; set; } = 1m;
    [BindProperty] public decimal DiscountPercent { get; set; }
    [BindProperty] public decimal TaxPercent { get; set; } = 11m;
    [BindProperty] public bool IsAlternative { get; set; }
    [BindProperty] public string? AlternativeGroupKey { get; set; }
    [BindProperty] public string ActionReason { get; set; } = string.Empty;

    [TempData] public string? Flash { get; set; }

    public QuotationDetails? Item { get; private set; }
    public IReadOnlyList<OverviewField> Fields { get; private set; } = [];
    public IReadOnlyList<QuotationLineRow> Lines { get; private set; } = [];
    public IReadOnlyList<SalesOrderRow> SalesOrders { get; private set; } = [];
    public IReadOnlyList<SelectListItem> SalesPriceListOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> PaymentTermOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> ProductOptions { get; private set; } = [];
    public IReadOnlyList<SelectListItem> UnitOfMeasureOptions { get; private set; } = [];
    public int PageSize { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanSubmit { get; private set; }
    public bool CanApprove { get; private set; }
    public bool CanReject { get; private set; }
    public bool CanCancel { get; private set; }
    public bool CanCreateSalesOrder { get; private set; }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostEditAsync(Guid id, long version)
    {
        var result = await quotationService.UpdateDetailsAsync(
            new UpdateQuotationDetailsCommand(
                id,
                EditSalesPriceListId,
                EditPaymentTermId,
                EditQuotationDate,
                EditValidUntil,
                EditExchangeRate,
                EditNotes,
                EditTermsAndConditions,
                version),
            User);
        Flash = Message(result, "Detail Quotation berhasil diperbarui.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostAddLineAsync(Guid id, long version)
    {
        var result = await quotationService.AddLineAsync(
            new AddQuotationLineCommand(
                id,
                ProductId,
                UnitOfMeasureId,
                Quantity,
                DiscountPercent,
                TaxPercent,
                IsAlternative,
                AlternativeGroupKey,
                version),
            User);
        Flash = Message(result, "Line Quotation berhasil ditambahkan.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostSubmitAsync(Guid id, long version)
    {
        var result = await quotationService.SubmitAsync(
            new SubmitQuotationCommand(id, version),
            User);
        Flash = Message(result, "Quotation berhasil disubmit.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid id, long version)
    {
        if (await ApplyWorkflowAsync(id, version, WorkflowActions.Approved, PermissionActions.Approve))
            return RedirectToPage("/Quotations/Overview", new { id, tab = "approval" });
        var result = await quotationService.ApproveAsync(
            new ApproveQuotationCommand(id, version),
            User);
        Flash = Message(result, "Quotation berhasil diapprove.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostRejectAsync(Guid id, long version)
    {
        if (await ApplyWorkflowAsync(id, version, WorkflowActions.Rejected, PermissionActions.Reject))
            return RedirectToPage("/Quotations/Overview", new { id, tab = "approval" });
        var result = await quotationService.RejectAsync(
            new RejectQuotationCommand(id, ActionReason, version),
            User);
        Flash = Message(result, "Quotation berhasil direject.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id, long version)
    {
        var result = await quotationService.CancelAsync(
            new CancelQuotationCommand(id, ActionReason, version),
            User);
        Flash = Message(result, "Quotation berhasil dicancel.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostAcceptAllAsync(Guid id, long version)
    {
        var acceptedQuantities = await db.QuotationLines.AsNoTracking()
            .Where(x => x.QuotationId == id)
            .ToDictionaryAsync(x => x.Id, x => x.Quantity);
        var result = await quotationService.AcceptAsync(
            new AcceptQuotationCommand(id, acceptedQuantities, version),
            User);
        Flash = Message(result, "Quotation berhasil diaccept.");
        return RedirectToPage("/Quotations/Overview", new { id });
    }

    public async Task<IActionResult> OnPostEditLineAsync(Guid id, Guid lineId, long version)
    {
        var result = await quotationService.UpdateLineAsync(new UpdateQuotationLineCommand(id, lineId,
            ProductId, UnitOfMeasureId, Quantity, DiscountPercent, TaxPercent, IsAlternative, AlternativeGroupKey, version), User);
        Flash = Message(result, "Quotation line updated.");
        return RedirectToPage("/Quotations/Overview", new { id, tab = "line" });
    }

    private async Task<bool> ApplyWorkflowAsync(Guid id, long version, string action, string permission)
    {
        if (!await permissionChecker.HasPermissionAsync(User, PermissionResources.Quotation, permission)) return false;
        if (!await db.Quotations.AnyAsync(x => x.Id == id && x.Version == version && !x.IsDeleted)) return false;
        var instance = await db.WorkflowInstances.AsNoTracking().Where(x => x.Resource == PermissionResources.Quotation &&
            x.EntityId == id && x.Status == WorkflowInstanceStatuses.Running && x.StartIdempotencyKey.StartsWith("document:"))
            .OrderByDescending(x => x.DocumentRevisionNo).FirstOrDefaultAsync();
        if (instance is null) return false;
        var actor = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var result = await workflowService.ActAsync(User, new WorkflowActionCommand(instance.Id, action, ActionReason,
            $"ui:{instance.Id:N}:{instance.Version}:{action}:{actor}", instance.Version));
        Flash = result.Succeeded ? "Approval processed." : SOP.Localization.UiText.Message(result.Error ?? "Approval failed.");
        return true;
    }

    private async Task<IActionResult> LoadAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Quotation,
                PermissionActions.View))
        {
            return Forbid();
        }
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Edit);
        CanSubmit = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Submit);
        CanApprove = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Approve);
        CanReject = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Reject);
        CanCancel = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Quotation,
            PermissionActions.Cancel);
        CanCreateSalesOrder = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.SalesOrder,
            PermissionActions.Create);
        PageSize = await preferences.GetListPageSizeAsync();

        Item = await (
            from quotation in db.Quotations.AsNoTracking()
            join opportunity in db.Opportunities.AsNoTracking()
                on quotation.OpportunityId equals opportunity.Id into opportunities
            from opportunity in opportunities.DefaultIfEmpty()
            join customer in db.BusinessPartners.AsNoTracking()
                on quotation.CustomerId equals customer.Id
            join currency in db.Currencies.AsNoTracking()
                on quotation.CurrencyId equals currency.Id
            join priceList in db.SalesPriceLists.AsNoTracking()
                on quotation.SalesPriceListId equals priceList.Id into priceLists
            from priceList in priceLists.DefaultIfEmpty()
            join paymentTerm in db.PaymentTerms.AsNoTracking()
                on quotation.PaymentTermId equals paymentTerm.Id into paymentTerms
            from paymentTerm in paymentTerms.DefaultIfEmpty()
            where quotation.Id == Id && !quotation.IsDeleted
            select new QuotationDetails(
                quotation.Id,
                quotation.Number,
                quotation.OpportunityId ?? Guid.Empty,
                opportunity == null ? "" : opportunity.Number,
                opportunity == null ? "" : opportunity.Title,
                quotation.CustomerId,
                customer.Code,
                customer.Name,
                quotation.CurrencyId,
                currency.CurrencyCode,
                currency.MinorUnitDigits,
                currency.Name,
                quotation.SalesPriceListId,
                priceList == null ? null : priceList.Code + " · " + priceList.Name,
                quotation.PaymentTermId,
                paymentTerm == null ? null : paymentTerm.Code + " · " + paymentTerm.Name,
                quotation.Status,
                quotation.RevisionNumber,
                quotation.QuotationDate,
                quotation.ValidUntil,
                quotation.ExchangeRate,
                quotation.Subtotal,
                quotation.HeaderDiscountAmount,
                quotation.TaxAmount,
                quotation.GrandTotal,
                quotation.RequiresApproval,
                quotation.ApprovalReason,
                quotation.Notes,
                quotation.TermsAndConditions,
                quotation.Version))
            .SingleOrDefaultAsync();
        if (Item is null)
        {
            return NotFound();
        }

        EditSalesPriceListId = Item.SalesPriceListId;
        EditPaymentTermId = Item.PaymentTermId;
        EditQuotationDate = Item.QuotationDate;
        EditValidUntil = Item.ValidUntil;
        EditExchangeRate = Item.ExchangeRate;
        EditNotes = Item.Notes;
        EditTermsAndConditions = Item.TermsAndConditions;
        await LoadOptionsAsync(Item.CurrencyId);

        Fields =
        [
            RelatedField(
                "Opportunity",
                $"{Item.OpportunityNumber} · {Item.OpportunityTitle}",
                "/Opportunities/Overview",
                null,
                Item.OpportunityId),
            RelatedField(
                "Customer",
                $"{Item.CustomerCode} · {Item.CustomerName}",
                "/MasterData/Overview",
                "business-partner",
                Item.CustomerId),
            RelatedField(
                "Currency",
                $"{Item.CurrencyCode} · {Item.CurrencyName}",
                "/MasterData/Overview",
                "currency",
                Item.CurrencyId),
            Item.SalesPriceListId.HasValue
                ? RelatedField(
                    "Sales Price List",
                    Item.SalesPriceListLabel ?? "-",
                    "/PriceLists/Overview",
                    null,
                    Item.SalesPriceListId.Value)
                : new("Sales Price List", "-", null, null, null),
            Item.PaymentTermId.HasValue
                ? RelatedField(
                    "Payment Term",
                    Item.PaymentTermLabel ?? "-",
                    "/MasterData/Overview",
                    "payment-term",
                    Item.PaymentTermId.Value)
                : new("Payment Term", "-", null, null, null),
            new("Status", Item.Status, null, null, null),
            new("Revision", Item.RevisionNumber.ToString(), null, null, null),
            new("Quotation Date", Item.QuotationDate.ToString("yyyy-MM-dd"), null, null, null),
            new("Valid Until", Item.ValidUntil.ToString("yyyy-MM-dd"), null, null, null),
            new("Exchange Rate", Item.ExchangeRate.ToString("N6"), null, null, null),
            new("Subtotal", $"{Item.CurrencyCode} {Item.FormatMoney(Item.Subtotal)}", null, null, null),
            new("Header Discount", $"{Item.CurrencyCode} {Item.FormatMoney(Item.HeaderDiscountAmount)}", null, null, null),
            new("Tax", $"{Item.CurrencyCode} {Item.FormatMoney(Item.TaxAmount)}", null, null, null),
            new("Grand Total", $"{Item.CurrencyCode} {Item.FormatMoney(Item.GrandTotal)}", null, null, null),
            new("Requires Approval", Item.RequiresApproval ? "Ya" : "Tidak", null, null, null),
            new("Approval Reason", Item.ApprovalReason ?? "-", null, null, null),
            new("Notes", Item.Notes ?? "-", null, null, null),
            new("Terms", Item.TermsAndConditions ?? "-", null, null, null),
            new("Version", Item.Version.ToString(), null, null, null)
        ];

        Lines = await (
            from line in db.QuotationLines.AsNoTracking()
            join product in db.Products.AsNoTracking()
                on line.ProductId equals product.Id
            join uom in db.UnitsOfMeasure.AsNoTracking()
                on line.UnitOfMeasureId equals uom.Id into uoms
            from uom in uoms.DefaultIfEmpty()
            where line.QuotationId == Item.Id
            orderby line.LineNumber
            select new QuotationLineRow(
                line.Id,
                line.LineNumber,
                line.ProductId,
                product.Code,
                product.Name,
                line.UnitOfMeasureId,
                uom == null ? "-" : uom.Code,
                line.Description,
                line.Quantity,
                line.BaseUnitPrice,
                line.DiscountPercent,
                line.DiscountAmount,
                line.DiscountRequiresApproval,
                line.TaxPercent,
                line.TaxAmount,
                line.LineTotal,
                line.IsAlternative,
                line.AlternativeGroupKey,
                line.AcceptedQuantity))
            .ToListAsync();
        SalesOrders = await (
            from order in db.SalesOrders.AsNoTracking()
            join currency in db.Currencies.AsNoTracking()
                on order.CurrencyId equals currency.Id
            where order.QuotationId == Item.Id &&
                  !order.IsDeleted
            orderby order.Number descending
            select new SalesOrderRow(
                order.Id,
                order.Number,
                order.Status,
                order.OrderDate,
                currency.CurrencyCode,
                order.GrandTotal,
                order.Version))
            .ToListAsync();
        return Page();
    }

    private async Task LoadOptionsAsync(Guid currencyId)
    {
        SalesPriceListOptions =
        [
            new SelectListItem("Tanpa Sales Price List", "")
        ];
        SalesPriceListOptions = SalesPriceListOptions.Concat(
            await db.SalesPriceLists.AsNoTracking()
                .Where(x => x.Id == EditSalesPriceListId && x.IsActive &&
                            !x.IsDeleted &&
                            x.CurrencyId == currencyId)
                .OrderBy(x => x.Code)
                .Select(x => new SelectListItem(
                    x.Code + " · " + x.Name,
                    x.Id.ToString()))
                .ToListAsync())
            .ToList();
        PaymentTermOptions =
        [
            new SelectListItem("Tanpa Payment Term", "")
        ];
        PaymentTermOptions = PaymentTermOptions.Concat(
            await db.PaymentTerms.AsNoTracking()
                .Where(x => x.Id == EditPaymentTermId && x.IsActive &&
                            !x.IsDeleted &&
                            (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                             x.AppliesTo == PaymentTermAppliesTo.Both))
                .OrderBy(x => x.Code)
                .Select(x => new SelectListItem(
                    x.Code + " · " + x.Name,
                    x.Id.ToString()))
                .ToListAsync())
            .ToList();
        var quotation = await db.Quotations.AsNoTracking().SingleAsync(x => x.Id == Item!.Id);
        var prices = await SOPDB.Sales.QuotationPriceCatalog.QueryAsync(db, quotation, Quantity);
        ProductOptions = !quotation.SalesPriceListId.HasValue
            ? await db.Products.AsNoTracking().Where(x => x.IsActive && x.IsSellable && x.UnitPrice >= 0)
                .OrderBy(x => x.Code).Take(100).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync()
            : await prices.Select(x => new { x.ProductId, x.ProductCode, x.ProductName }).Distinct()
            .OrderBy(x => x.ProductCode).Take(100)
            .Select(x => new SelectListItem(x.ProductCode + " · " + x.ProductName, x.ProductId.ToString())).ToListAsync();
        if (ProductId == Guid.Empty && Guid.TryParse(ProductOptions.FirstOrDefault()?.Value, out var productId)) ProductId = productId;
        UnitOfMeasureOptions = await prices.Where(x => x.ProductId == ProductId).OrderBy(x => x.UnitCode).Take(100)
            .Select(x => new SelectListItem(x.UnitCode, x.UnitOfMeasureId.ToString())).ToListAsync();
        if (!quotation.SalesPriceListId.HasValue)
            UnitOfMeasureOptions = new[] { new SelectListItem(SOP.Localization.UiText.Get("Default product price"), "") }
                .Concat(UnitOfMeasureOptions.Take(99)).ToList();

    }

    private static OverviewField RelatedField(
        string label,
        string value,
        string page,
        string? type,
        Guid id) =>
        new(label, value, page, type, id);

    private static string Message(QuotationResult result, string success) =>
        result.Succeeded
            ? success
            : "Gagal: " + SOP.Localization.UiText.Messages(result.Errors ?? []);

    public sealed record QuotationDetails(
        Guid Id,
        string Number,
        Guid OpportunityId,
        string OpportunityNumber,
        string OpportunityTitle,
        Guid CustomerId,
        string CustomerCode,
        string CustomerName,
        Guid CurrencyId,
        string CurrencyCode,
        int MinorUnitDigits,
        string CurrencyName,
        Guid? SalesPriceListId,
        string? SalesPriceListLabel,
        Guid? PaymentTermId,
        string? PaymentTermLabel,
        string Status,
        int RevisionNumber,
        DateTime QuotationDate,
        DateTime ValidUntil,
        decimal ExchangeRate,
        decimal Subtotal,
        decimal HeaderDiscountAmount,
        decimal TaxAmount,
        decimal GrandTotal,
        bool RequiresApproval,
        string? ApprovalReason,
        string? Notes,
        string? TermsAndConditions,
        long Version)
    {
        public string FormatMoney(decimal amount) => amount.ToString("N" + MinorUnitDigits);
    }

    public sealed record OverviewField(
        string Label,
        string Value,
        string? Page,
        string? Type,
        Guid? Id);

    public sealed record QuotationLineRow(
        Guid Id,
        int LineNumber,
        Guid ProductId,
        string ProductCode,
        string ProductName,
        Guid? UnitOfMeasureId,
        string UnitOfMeasureCode,
        string Description,
        decimal Quantity,
        decimal BaseUnitPrice,
        decimal DiscountPercent,
        decimal DiscountAmount,
        bool DiscountRequiresApproval,
        decimal TaxPercent,
        decimal TaxAmount,
        decimal LineTotal,
        bool IsAlternative,
        string? AlternativeGroupKey,
        decimal AcceptedQuantity);

    public sealed record SalesOrderRow(
        Guid Id,
        string Number,
        string Status,
        DateTime OrderDate,
        string CurrencyCode,
        decimal GrandTotal,
        long Version);
}
