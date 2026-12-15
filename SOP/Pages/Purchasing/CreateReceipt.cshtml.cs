using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Pages.Purchasing;

public sealed class CreateReceiptModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPurchasingService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? DraftId { get; set; }
    [BindProperty] public long DraftVersion { get; set; }
    [BindProperty(SupportsGet = true)] public Guid PurchaseOrderId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? SupplierId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<SourceOption> Suppliers { get; private set; } = [];
    public IReadOnlyList<SourceOption> Orders { get; private set; } = [];
    public IReadOnlyList<LineInput> AvailableLines { get; private set; } = [];
    public string PurchaseOrderNumber { get; private set; } = string.Empty;
    public string SupplierLabel { get; private set; } = string.Empty;
    public string WarehouseLabel { get; private set; } = "-";
    private Guid? WarehouseId { get; set; }
    public SelectList ReceiptTypes { get; } = new(PurchaseReceiptTypes.All);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (DraftId.HasValue)
        {
            var draft = await db.PurchaseReceipts.AsNoTracking().SingleOrDefaultAsync(x =>
                x.Id == DraftId && x.Status == PurchaseReceiptStatuses.Draft && x.PurchaseOrderId.HasValue);
            if (draft is null) return NotFound();
            PurchaseOrderId = draft.PurchaseOrderId!.Value;
            SupplierId = draft.SupplierId;
            if (!await LoadHeaderAsync(allowClosed: true)) return NotFound();
            DraftVersion = draft.Version;
            Input.PurchaseOrderId = PurchaseOrderId;
            Input.ReceiptType = draft.ReceiptType;
            Input.ReceiptDate = draft.ReceiptDate;
            Input.Note = draft.Note;
            var lines = JsonSerializer.Deserialize<PurchaseReceiptDraftData>(draft.CustomData)?.Lines ?? [];
            Input.Lines = lines.Select(line => new LineInput
            {
                PurchaseOrderLineId = line.PurchaseOrderLineId,
                ReceivedQuantity = line.ReceivedQuantity,
                AcceptedQuantity = line.AcceptedQuantity,
                RejectedQuantity = line.RejectedQuantity,
                UnitCost = line.UnitCost,
                Shelf = line.Shelf,
                Note = line.Note,
                SerialFormat = line.DraftSerialFormat,
                SerialText = line.DraftSerialText
            }).ToList();
            await LoadLinesAsync();
            return Page();
        }
        if (PurchaseOrderId == Guid.Empty)
        {
            await LoadSourcesAsync();
            return Page();
        }
        if (!await LoadHeaderAsync()) return NotFound();
        Input.PurchaseOrderId = PurchaseOrderId;
        Input.ReceiptType = PurchaseReceiptTypes.Goods;
        Input.ReceiptDate = DateOnly.FromDateTime(DateTime.UtcNow);
        await LoadLinesAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAddLineAsync(Guid lineId)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadPostedSourceAsync(allowClosed: false)) return NotFound();
        await LoadLinesAsync();
        var line = AvailableLines.SingleOrDefault(x => x.PurchaseOrderLineId == lineId);
        if (line is null)
        {
            ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Get("Select an available purchase order line."));
            return Page();
        }

        Input.Lines.Add(line);
        AvailableLines = AvailableLines.Where(x => x.PurchaseOrderLineId != lineId).ToArray();
        return Page();
    }

    public async Task<IActionResult> OnPostRemoveLineAsync(Guid removeLineId)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadPostedSourceAsync()) return NotFound();
        if (ModelState.IsValid)
        {
            Input.Lines = Input.Lines.Where(x => x.PurchaseOrderLineId != removeLineId).ToList();
            // Re-index the remaining rows after deleting one.
            foreach (var key in ModelState.Keys.Where(x => x.StartsWith("Input.Lines[", StringComparison.Ordinal)).ToArray())
                ModelState.Remove(key);
        }
        await LoadLinesAsync();
        return Page();
    }

    public Task<IActionResult> OnPostSaveDraftAsync() => SaveAsync(saveAsDraft: true);

    public Task<IActionResult> OnPostPostReceiptAsync() => SaveAsync(saveAsDraft: false);

    private async Task<IActionResult> SaveAsync(bool saveAsDraft)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadPostedSourceAsync()) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadLinesAsync();
            return Page();
        }
        CreatePurchaseReceiptLineCommand[] lines;
        try
        {
            lines = Input.Lines.Select(x => new CreatePurchaseReceiptLineCommand(
                    x.PurchaseOrderLineId, x.ReceivedQuantity, x.AcceptedQuantity, x.RejectedQuantity,
                    x.UnitCost, "{}", x.Note, x.Shelf, saveAsDraft ? null : SerialUnitText.Parse(x.SerialText, x.SerialFormat))
                {
                    DraftSerialFormat = x.SerialFormat, DraftSerialText = saveAsDraft ? x.SerialText : null
                })
                .ToArray();
        }
        catch (FormatException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await LoadLinesAsync();
            return Page();
        }
        var result = await service.CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                Input.PurchaseOrderId,
                Input.ReceiptType,
                Input.ReceiptDate,
                Input.Note,
                Input.IdempotencyKey,
                lines)
            {
                SaveAsDraft = saveAsDraft, DraftId = DraftId, DraftVersion = DraftVersion
            },
            User, HttpContext.RequestAborted);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, SOP.Localization.UiText.Messages(result.Errors ?? []));
            await LoadLinesAsync();
            return Page();
        }
        if (saveAsDraft)
        {
            TempData["Success"] = $"Draft Purchase Receipt {result.Number} tersimpan.";
            return RedirectToPage(new { draftId = result.Id });
        }
        return RedirectToPage(
            "/Purchasing/Overview", null,
            new { id = result.Id, type = "receipt" }, "relation-line");
    }

    private IQueryable<PurchaseOrder> ReceivableOrders() => db.PurchaseOrders.AsNoTracking()
        .Where(order => (order.Status == PurchaseOrderStatuses.Approved || order.Status == PurchaseOrderStatuses.PartiallyReceived) &&
            db.PurchaseOrderLines.Any(line => line.PurchaseOrderId == order.Id &&
                line.ReceivedQuantity + line.CancelledQuantity < line.OrderedQuantity));

    private async Task LoadSourcesAsync()
    {
        var eligible = ReceivableOrders();
        Suppliers = await (from supplier in db.BusinessPartners.AsNoTracking()
                           where eligible.Any(order => order.SupplierId == supplier.Id)
                           orderby supplier.Name, supplier.Code
                           select new SourceOption(supplier.Id, supplier.Code + " · " + supplier.Name))
            .ToListAsync(HttpContext.RequestAborted);
        if (SupplierId.HasValue)
        {
            Orders = await eligible.Where(order => order.SupplierId == SupplierId)
                .OrderByDescending(order => order.OrderDate).ThenBy(order => order.Number)
                .Select(order => new SourceOption(order.Id, order.Number))
                .ToListAsync(HttpContext.RequestAborted);
        }
    }

    private Task<bool> LoadPostedSourceAsync(bool allowClosed = true)
    {
        PurchaseOrderId = Input.PurchaseOrderId;
        return SupplierId.HasValue ? LoadHeaderAsync(allowClosed) : Task.FromResult(false);
    }

    private async Task<bool> LoadHeaderAsync(bool allowClosed = false)
    {
        var orders = allowClosed ? db.PurchaseOrders.AsNoTracking() : ReceivableOrders();
        var header = await (from order in orders
                            join supplier in db.BusinessPartners.AsNoTracking() on order.SupplierId equals supplier.Id
                            where order.Id == PurchaseOrderId && (!SupplierId.HasValue || order.SupplierId == SupplierId)
                            select new { order.Number, order.WarehouseId, order.SupplierId, SupplierLabel = supplier.Code + " · " + supplier.Name })
            .SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (header is null) return false;
        PurchaseOrderNumber = header.Number;
        SupplierId = header.SupplierId;
        SupplierLabel = header.SupplierLabel;
        WarehouseId = header.WarehouseId;
        if (header.WarehouseId.HasValue)
        {
            WarehouseLabel = await db.Warehouses.AsNoTracking()
                .Where(x => x.Id == header.WarehouseId.Value)
                .Select(x => x.Code + " · " + x.Name)
                .SingleOrDefaultAsync() ?? "-";
        }
        return true;
    }

    private async Task LoadLinesAsync()
    {
        var lines = await (from line in db.PurchaseOrderLines.AsNoTracking()
               join product in db.Products.AsNoTracking()
                   on line.ProductId equals product.Id
               where line.PurchaseOrderId == PurchaseOrderId
               orderby line.LineNumber
               select new LineInput
               {
                   PurchaseOrderLineId = line.Id,
                   Label = line.LineNumber + " · " + product.Code + " · " + product.Name,
                   Shelf = line.NeedType == PurchaseNeedTypes.Stock && WarehouseId.HasValue
                       ? db.WarehouseProductLocations
                           .Where(x =>
                               x.WarehouseId == WarehouseId.Value &&
                               x.ProductId == line.ProductId &&
                               x.IsActive &&
                               x.IsDefaultReceipt)
                           .Select(x => x.Shelf)
                           .FirstOrDefault()
                       : null,
                   RequiresShelf = line.NeedType == PurchaseNeedTypes.Stock,
                   IsSerialTracked = product.TrackingType == "Serial",
                   RemainingQuantity = line.OrderedQuantity - line.ReceivedQuantity - line.CancelledQuantity,
                   ReceivedQuantity = line.OrderedQuantity - line.ReceivedQuantity - line.CancelledQuantity,
                   AcceptedQuantity = line.OrderedQuantity - line.ReceivedQuantity - line.CancelledQuantity,
                   UnitCost = line.UnitPrice
               })
            .ToListAsync(HttpContext.RequestAborted);
        var sourceById = lines.ToDictionary(line => line.PurchaseOrderLineId);
        foreach (var line in Input.Lines)
        {
            if (!sourceById.TryGetValue(line.PurchaseOrderLineId, out var source)) continue;
            line.Label = source.Label;
            line.RemainingQuantity = source.RemainingQuantity;
            line.RequiresShelf = source.RequiresShelf;
            line.IsSerialTracked = source.IsSerialTracked;
        }
        var selected = Input.Lines.Select(x => x.PurchaseOrderLineId).ToHashSet();
        AvailableLines = lines.Where(x => x.RemainingQuantity > 0 && !selected.Contains(x.PurchaseOrderLineId)).ToArray();
    }

    private async Task<bool> CanCreateAsync() =>
        await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Purchasing,
            DraftId.HasValue ? PermissionActions.Edit : PermissionActions.Create);

    public sealed class InputModel
    {
        public Guid PurchaseOrderId { get; set; }
        public string ReceiptType { get; set; } = PurchaseReceiptTypes.Goods;
        public DateOnly ReceiptDate { get; set; }
        public string? Note { get; set; }
        public string? IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        public IList<LineInput> Lines { get; set; } = [];
    }

    public sealed class LineInput
    {
        public Guid PurchaseOrderLineId { get; set; }
        public string Label { get; set; } = string.Empty;
        public decimal RemainingQuantity { get; set; }
        public decimal ReceivedQuantity { get; set; }
        public decimal AcceptedQuantity { get; set; }
        public decimal RejectedQuantity { get; set; }
        public decimal UnitCost { get; set; }
        public bool RequiresShelf { get; set; }
        public bool IsSerialTracked { get; set; }
        public SerialEntryFormat SerialFormat { get; set; }
        public string? SerialText { get; set; }
        public string? Shelf { get; set; }
        public string? Note { get; set; }
    }

    public sealed record SourceOption(Guid Id, string Label);
}
