using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using SOPMODEL.Entities.Purchasing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Standalone;

public sealed class CreateModel(ApplicationDbContext db, IPermissionChecker permissions, IStandaloneTransactionService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } = "receipt";
    [BindProperty(SupportsGet = true)] public Guid? DeliveryId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? DraftId { get; set; }
    [BindProperty] public long DraftVersion { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public string Title => StandaloneTransactionService.Title(Kind);
    public bool Stock => Kind is not ("invoice" or "refund");
    public bool Sales => Kind is "issue" or "customer-return";
    public List<SelectListItem> Partners { get; private set; } = [];
    public List<SelectListItem> Branches { get; private set; } = [];
    public List<SelectListItem> Warehouses { get; private set; } = [];
    public List<SelectListItem> Currencies { get; private set; } = [];
    public List<SelectListItem> Products { get; private set; } = [];
    public List<SelectListItem> InvoiceLines { get; private set; } = [];
    private async Task<bool> AllowedAsync() => Title != "" && await permissions.HasPermissionAsync(User, StandaloneTransactionService.Resource(Kind), PermissionActions.Create);
    public async Task<IActionResult> OnGetAsync() {
        if (!await AllowedAsync()) return Forbid();
        if (DraftId is { } draftId)
        {
            if (Kind != "receipt" || !await permissions.HasPermissionAsync(User, PermissionResources.Purchasing, PermissionActions.Edit))
                return Forbid();
            var draft = await db.PurchaseReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == draftId &&
                x.PurchaseOrderId == null && x.Status == PurchaseReceiptStatuses.Draft);
            if (draft is null || !await RecordScopeGuard.AllowsAsync(db, User, PermissionResources.Purchasing,
                    PermissionActions.Edit, draft.BranchId, draft.WarehouseId, draft.CreatedBy))
                return NotFound();
            var command = JsonSerializer.Deserialize<StandaloneTransactionCommand>(draft.CustomData);
            if (command is null) return NotFound();
            DraftVersion = draft.Version;
            Input = new InputModel
            {
                RequestId = draft.Id, PartnerId = draft.SupplierId, BranchId = draft.BranchId,
                WarehouseId = draft.WarehouseId, CurrencyId = draft.CurrencyId, Date = draft.ReceiptDate,
                DueDate = draft.ReceiptDate, Reference = command.Reference, Note = draft.Note,
                Lines = command.Lines.Select(line => new LineInput
                {
                    ProductId = line.ProductId, Quantity = line.Quantity, UnitCost = line.UnitCost,
                    RejectedQuantity = line.RejectedQuantity, SerialNumbers = line.SerialNumbers,
                    LotNumber = line.LotNumber
                }).ToList()
            };
            await LoadAsync();
            return Page();
        }
        Input.Date = await BusinessDateClock.CompanyTodayAsync(db); Input.DueDate = Input.Date;
        if (Kind == "issue" && DeliveryId is { } sourceId)
        {
            var source = await db.OrderDeliveries.AsNoTracking().SingleOrDefaultAsync(delivery => delivery.Id == sourceId);
            if (source?.BranchId is not { } branchId) return NotFound();
            Input.BranchId = branchId;
            Input.PartnerId = source.CustomerId;
            Input.Lines = await db.OrderDeliveryLines.AsNoTracking()
                .Where(line => line.OrderDeliveryId == sourceId && line.Quantity > line.IssuedQuantity)
                .GroupBy(line => line.ProductId)
                .Select(group => new LineInput { ProductId = group.Key, Quantity = group.Sum(line => line.Quantity - line.IssuedQuantity) })
                .ToListAsync();
        }
        await LoadAsync(); return Page();
    }
    public async Task<IActionResult> OnPostRefreshAsync() {
        if (!await AllowedAsync()) return Forbid();
        ModelState.Clear();
        Input.CurrencyId = null;
        await LoadAsync();
        if (Input.WarehouseId is { } warehouseId && Warehouses.All(option => option.Value != warehouseId.ToString()))
            Input.WarehouseId = null;
        return Page();
    }
    public async Task<IActionResult> OnPostAddLineAsync() {
        if (!await AllowedAsync()) return Forbid();
        if (Input.Lines.Count < 100) Input.Lines.Add(new());
        ModelState.Clear(); await LoadAsync(); return Page();
    }
    public async Task<IActionResult> OnPostRemoveLineAsync(int index) {
        if (!await AllowedAsync()) return Forbid();
        if (index >= 0 && index < Input.Lines.Count) Input.Lines.RemoveAt(index);
        ModelState.Clear(); await LoadAsync(); return Page();
    }
    public Task<IActionResult> OnPostAsync() => OnPostSaveAsync();

    public Task<IActionResult> OnPostSaveAsync() => SaveAsync(saveAsDraft: false);
    public Task<IActionResult> OnPostSaveDraftAsync() => SaveAsync(saveAsDraft: true);

    private async Task<IActionResult> SaveAsync(bool saveAsDraft) {
        if (!await AllowedAsync()) return Forbid();
        if (Input.BranchId is null || Input.BranchId == Guid.Empty)
            ModelState.AddModelError("Input.BranchId", "Pilih cabang.");
        if (Input.CurrencyId is null || Input.CurrencyId == Guid.Empty)
            ModelState.AddModelError("Input.CurrencyId", "Pilih mata uang dasar cabang.");
        if (Input.PartnerId is null || Input.PartnerId == Guid.Empty)
            ModelState.AddModelError("Input.PartnerId", Sales ? "Pilih customer." : "Pilih supplier.");
        if (Stock && (Input.WarehouseId is null || Input.WarehouseId == Guid.Empty))
            ModelState.AddModelError("Input.WarehouseId", "Pilih gudang.");
        for (var i = 0; i < Input.Lines.Count; i++)
        {
            var line = Input.Lines[i];
            if (Kind == "refund" && (line.InvoiceLineId is null || line.InvoiceLineId == Guid.Empty))
                ModelState.AddModelError($"Input.Lines[{i}].InvoiceLineId", $"Item {i + 1}: pilih baris invoice.");
            if (Kind != "refund" && (line.ProductId is null || line.ProductId == Guid.Empty))
                ModelState.AddModelError($"Input.Lines[{i}].ProductId", $"Item {i + 1}: pilih produk.");
        }
        if (ModelState.IsValid) {
            var rows = Input.Lines.Select(x => new StandaloneTransactionLine(x.ProductId.GetValueOrDefault(), x.Quantity, x.UnitPrice,
                x.TaxAmount, x.UnitCost, x.RejectedQuantity, x.SerialNumbers, x.LotNumber, x.InvoiceLineId)).ToList();
            if (Kind == "refund") {
                var ids = rows.Where(x => x.InvoiceLineId.HasValue).Select(x => x.InvoiceLineId!.Value).ToArray();
                var sourceProducts = await db.SupplierInvoiceLines.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.ProductId);
                rows = rows.Select(x => x with { ProductId = sourceProducts.GetValueOrDefault(x.InvoiceLineId ?? Guid.Empty) }).ToList();
            }
            var result = await service.CreateAsync(new StandaloneTransactionCommand(Input.RequestId, Kind, Input.PartnerId!.Value, Input.BranchId!.Value, Input.CurrencyId!.Value,
                Stock ? Input.WarehouseId : null, Input.Date, Kind == "invoice" ? Input.DueDate : Input.Date, Input.Reference, Input.Note, rows, DeliveryId)
            {
                SaveReceiptDraft = saveAsDraft, ReceiptDraftVersion = DraftVersion
            }, User);
            if (result.Succeeded && saveAsDraft)
            {
                TempData["Success"] = $"Draft Purchase Receipt {result.Number} tersimpan.";
                return RedirectToPage("/Purchasing/Overview", new { type = "receipt", id = result.Id });
            }
            if (result.Succeeded) return RedirectToPage("Overview", new { kind = Kind, id = result.Id });
            foreach (var error in result.Errors ?? []) ModelState.AddModelError("", error);
        }
        await LoadAsync(); return Page();
    }
    private async Task LoadAsync() {
        using var entry = db.BeginTransactionEntry();
        Partners = await db.BusinessPartners.AsNoTracking().Where(x => x.IsActive && (x.PartnerType == "Both" || x.PartnerType == (Sales ? "Customer" : "Supplier")))
            .OrderBy(x => x.Name).Select(x => new SelectListItem(x.Code + " · " + x.Name, x.Id.ToString())).ToListAsync();
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToListAsync();
        Warehouses = await db.Warehouses.AsNoTracking().Where(x => x.IsActive && x.BranchId == Input.BranchId).OrderBy(x => x.Name).Select(x => new SelectListItem(x.Name, x.Id.ToString())).ToListAsync();
        var currencyId = await (from branch in db.Branches join company in db.Companies on branch.CompanyId equals company.Id where branch.Id == Input.BranchId select company.BaseCurrencyId).FirstOrDefaultAsync();
        Currencies = await db.Currencies.AsNoTracking().Where(x => x.IsActive && x.Id == currencyId).Select(x => new SelectListItem(x.CurrencyCode + " · " + x.Name, x.Id.ToString())).ToListAsync();
        if (Input.CurrencyId is null || Input.CurrencyId == Guid.Empty)
            Input.CurrencyId = Currencies.Count == 1 ? currencyId : null;
        Products = await db.Products.AsNoTracking().Where(x => x.IsActive && (Sales ? x.IsSellable : x.IsPurchasable) && (!Stock || x.IsInventoryItem))
            .OrderBy(x => x.Name).Select(x => new SelectListItem(x.Code + " · " + x.Name + " · " + x.DefaultUom + " · " + x.TrackingType, x.Id.ToString())).ToListAsync();
        if (Kind == "refund") InvoiceLines = await (from line in db.SupplierInvoiceLines.AsNoTracking() join invoice in db.SupplierInvoices.AsNoTracking() on line.SupplierInvoiceId equals invoice.Id
            join product in db.Products on line.ProductId equals product.Id
            where invoice.SupplierId == Input.PartnerId && invoice.BranchId == Input.BranchId && invoice.CurrencyId == Input.CurrencyId && (invoice.Status == "Approved" || invoice.Status == "Posted")
            orderby invoice.InvoiceDate descending, invoice.Number, line.LineNumber
            select new SelectListItem(invoice.Number + " / " + invoice.SupplierInvoiceNumber + " · " + product.Name + " · qty " + line.Quantity + " · harga " + line.UnitPrice, line.Id.ToString())).ToListAsync();
    }
    public sealed class InputModel {
        public Guid RequestId { get; set; } = Guid.NewGuid();
        public Guid? PartnerId { get; set; }
        [Required(ErrorMessage = "Pilih cabang.")]
        public Guid? BranchId { get; set; }
        [Required(ErrorMessage = "Pilih mata uang dasar.")]
        public Guid? CurrencyId { get; set; }
        public Guid? WarehouseId { get; set; }
        public DateOnly Date { get; set; }
        public DateOnly DueDate { get; set; }
        [MaxLength(80)] public string? Reference { get; set; }
        [MaxLength(500)] public string? Note { get; set; }
        public List<LineInput> Lines { get; set; } = [new()];
    }
    public sealed class LineInput {
        public Guid? ProductId { get; set; }
        public Guid? InvoiceLineId { get; set; }
        public decimal Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public decimal UnitCost { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal RejectedQuantity { get; set; }
        public string? SerialNumbers { get; set; }
        public string? LotNumber { get; set; }
    }
}
