using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing.Rfqs;

public sealed class ResponseModel(ApplicationDbContext db, IPermissionChecker permissions, IPurchaseRfqService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid Id { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? SupplierId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public PurchaseRfq Document { get; private set; } = default!;
    public IReadOnlyList<Option> Suppliers { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];
    public IReadOnlyList<Option> PaymentTerms { get; private set; } = [];
    public IReadOnlyList<Option> TaxCodes { get; private set; } = [];
    public Dictionary<Guid, IReadOnlyList<UnitOption>> Units { get; private set; } = [];
    public Dictionary<Guid, string> ProductCodes { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        var error = await LoadAsync();if (error is not null) return error;
        var today = await BusinessDateClock.CompanyTodayAsync(db);
        Input.ExpectedVersion = Document.Version;Input.CurrencyId = Document.BaseCurrencyId;Input.Date = today;Input.ValidUntil = today.AddDays(30);
        Input.SupplierId = SupplierId ?? Suppliers.FirstOrDefault()?.Id ?? Guid.Empty;
        var previous = await db.SupplierBids.AsNoTracking().Where(x => x.PurchaseRfqId == Id && x.SupplierId == Input.SupplierId).OrderByDescending(x => x.RevisionNumber).FirstOrDefaultAsync();
        Input.PreviousBidId = previous?.Id;
        if (previous is not null)
        {
            Input.Reference = previous.SupplierReference;Input.CurrencyId = previous.CurrencyId;Input.PaymentTermId = previous.PaymentTermId;
            Input.ValidUntil = previous.ValidUntil >= today ? previous.ValidUntil : today.AddDays(30);
            Input.LeadTimeDays = previous.LeadTimeDays;Input.Freight = previous.FreightAmount;Input.Note = previous.Note;
            var tax = System.Text.Json.JsonSerializer.Deserialize<SOPAPPLICATION.Finance.TaxCalculationSnapshot>(previous.TaxSnapshotJson);
            Input.TaxCodeIds = tax?.Components.Select(x => x.Rule.TaxCodeId).Distinct().ToList() ?? [];
        }
        var lines = await db.PurchaseRfqLines.AsNoTracking().Where(x => x.PurchaseRfqId == Id).OrderBy(x => x.LineNumber).ToListAsync();
        var priorLines = previous is null ? [] : await db.SupplierBidLines.AsNoTracking().Where(x => x.SupplierBidId == previous.Id).ToListAsync();
        Input.Lines = lines.Select(x => new LineInput { RfqLineId = x.Id, Include = true, LineNumber = x.LineNumber, Quantity = x.RequestedQuantity,
            UnitId = Units[x.Id].FirstOrDefault(u => u.Code == x.Uom)?.Id ?? Guid.Empty, LeadTimeDays = 3 }).ToList();
        foreach (var line in Input.Lines)
        {
            var prior = priorLines.SingleOrDefault(x => x.PurchaseRfqLineId == line.RfqLineId);
            if (previous is not null) line.Include = prior is not null;
            if (prior is null) continue;
            line.UnitId = prior.UnitOfMeasureId;line.Quantity = prior.Quantity;line.Price = prior.UnitPrice;
            line.Discount = prior.DiscountAmount;line.LeadTimeDays = prior.LeadTimeDays;
        }
        return Page();
    }
    public async Task<IActionResult> OnPostAsync()
    {
        var error = await LoadAsync();if (error is not null) return error;
        if (ModelState.IsValid)
        {
            var result = await service.RecordBidAsync(new(Id, Input.SupplierId, Input.Reference, Input.CurrencyId, Input.Date, Input.ValidUntil,
                Input.PaymentTermId, Input.LeadTimeDays, Input.Freight, Input.TaxCodeIds,
                Input.Lines.Where(x => x.Include).Select(x => new SupplierBidLineInput(x.RfqLineId, x.UnitId, x.Quantity, x.Price, x.Discount, x.LeadTimeDays, null)).ToArray(),
                Input.Note, Input.ExpectedVersion, Input.IdempotencyKey, Input.PreviousBidId), User, HttpContext.RequestAborted);
            if (result.Succeeded) return RedirectToPage("Overview", new { Id });
            foreach (var message in result.Errors ?? []) ModelState.AddModelError("", message);
        }
        return Page();
    }
    private async Task<IActionResult?> LoadAsync()
    {
        if (!await PurchaseRfqAccess.CanAsync(db, permissions, User, "EDIT", editing: true) ||
            !await permissions.HasPermissionAsync(User, PermissionResources.BusinessPartner, "VIEW")) return Forbid();
        var document = await db.PurchaseRfqs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == Id);
        if (document is null) return NotFound();Document = document;
        if (document.Status is not ("Issued" or "Rejected" or "RevisionRequested")) return BadRequest("Supplier responses are locked in this RFQ status.");
        Suppliers = await (from invite in db.RfqSupplierInvitations.AsNoTracking() join supplier in db.BusinessPartners.AsNoTracking() on invite.SupplierId equals supplier.Id
            where invite.PurchaseRfqId == Id orderby supplier.Code select new Option(supplier.Id, supplier.Code)).ToListAsync();
        Currencies = await db.Currencies.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.IsPurchaseEnabled).OrderBy(x => x.CurrencyCode).Select(x => new Option(x.Id, x.CurrencyCode)).ToListAsync();
        PaymentTerms = await db.PaymentTerms.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.AppliesTo != "Sales").OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code)).ToListAsync();
        var lines = await db.PurchaseRfqLines.AsNoTracking().Where(x => x.PurchaseRfqId == Id).ToListAsync();
        if (await permissions.HasPermissionAsync(User, PermissionResources.Product, "VIEW"))
        {
            var ids = lines.Select(x => x.ProductId).Distinct().ToArray();
            var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code);
            ProductCodes = lines.ToDictionary(x => x.Id, x => products.GetValueOrDefault(x.ProductId, "Restricted product"));
        }
        var now = DateTime.UtcNow;
        foreach (var line in lines)
        {
            var defaultUom = await db.Products.Where(x => x.Id == line.ProductId).Select(x => x.DefaultUom).SingleOrDefaultAsync();
            Units[line.Id] = await db.UnitsOfMeasure.AsNoTracking().Where(u => u.IsActive && (u.Code == defaultUom || db.ProductUoms.Any(x =>
                x.ProductId == line.ProductId && x.UnitOfMeasureId == u.Id && x.IsActive && x.IsCurrent && x.IsPurchaseUom && x.EffectiveFrom <= now)))
                .OrderBy(x => x.Code).Select(x => new UnitOption(x.Id, x.Code)).ToListAsync();
        }
        // Dated tax rules and field access are validated by TaxCalculationService.
        if (await permissions.HasPermissionAsync(User, PermissionResources.TaxCode, "VIEW"))
            TaxCodes = await db.TaxCodes.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && !x.IsWithholding && (x.AppliesTo == "Both" || x.AppliesTo == "Purchase")).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code)).ToListAsync();
        return null;
    }
    public sealed class InputModel
    {
        public Guid SupplierId { get; set; }
        public Guid CurrencyId { get; set; }
        public Guid? PaymentTermId { get; set; }
        public Guid? PreviousBidId { get; set; }
        public string Reference { get; set; } = "";
        public DateOnly Date { get; set; }
        public DateOnly ValidUntil { get; set; }
        public int LeadTimeDays { get; set; } = 3;
        public decimal Freight { get; set; }
        public string? Note { get; set; }
        public long ExpectedVersion { get; set; }
        public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public List<Guid> TaxCodeIds { get; set; } = [];
        public List<LineInput> Lines { get; set; } = [];
    }
    public sealed class LineInput
    {
        public Guid RfqLineId { get; set; }
        public int LineNumber { get; set; }
        public bool Include { get; set; }
        public Guid UnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public decimal Discount { get; set; }
        public int LeadTimeDays { get; set; }
    }
    public sealed record Option(Guid Id, string Label);
    public sealed record UnitOption(Guid Id, string Code);
}
