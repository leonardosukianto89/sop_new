using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOP.Pages.Inventory;

public sealed class AddLineModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string ParentType { get; set; } = string.Empty;
    [BindProperty(SupportsGet = true)] public Guid ParentId { get; set; }
    [BindProperty] public LineInput Input { get; set; } = new();
    public string ParentCode { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public IReadOnlyList<ProductOption> Products { get; private set; } = [];
    public IReadOnlyList<StockLotSerial> Units { get; private set; } = [];
    private Guid warehouseId;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        return await LoadAsync() ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadAsync()) return NotFound();
        if (Products.All(x => x.Id != Input.ProductId))
            ModelState.AddModelError("Input.ProductId", "Product tidak valid.");
        if (Input.Quantity < 0 || (ParentType == "transfer" && Input.Quantity <= 0))
            ModelState.AddModelError("Input.Quantity", "Quantity tidak valid.");
        var product = Products.SingleOrDefault(x => x.Id == Input.ProductId);
        var unit = Units.SingleOrDefault(x => x.Id == Input.StockLotSerialId && x.ProductId == Input.ProductId);
        if (product?.TrackingType == "Serial" && (ParentType == "transfer" || unit is null || Input.Quantity is not 0 and not 1))
            ModelState.AddModelError("Input.StockLotSerialId", "Produk serial wajib memilih satu unit dan quantity nol/satu. Gunakan Pindah IMEI untuk transfer.");
        if (product?.TrackingType != "Serial" && Input.StockLotSerialId.HasValue)
            ModelState.AddModelError("Input.StockLotSerialId", "Unit tidak sesuai produk serial.");
        if (!ModelState.IsValid) return Page();

        Guid lineId;
        if (ParentType == "transfer")
        {
            var number = await db.InventoryTransferLines
                .Where(x => x.InventoryTransferId == ParentId)
                .Select(x => (int?)x.LineNumber).MaxAsync() ?? 0;
            var line = new InventoryTransferLine
            {
                InventoryTransferId = ParentId,
                LineNumber = number + 1,
                ProductId = Input.ProductId,
                Uom = Products.Single(x => x.Id == Input.ProductId).Uom,
                RequestedQuantity = Input.Quantity
            };
            db.InventoryTransferLines.Add(line); lineId = line.Id;
        }
        else if (ParentType == "adjustment")
        {
            var adjustment = await db.InventoryAdjustments.AsNoTracking()
                .SingleAsync(x => x.Id == ParentId);
            var number = await db.InventoryAdjustmentLines
                .Where(x => x.InventoryAdjustmentId == ParentId)
                .Select(x => (int?)x.LineNumber).MaxAsync() ?? 0;
            var systemQuantity = await CurrentQuantityAsync(
                Input.ProductId, adjustment.WarehouseId);
            var line = new InventoryAdjustmentLine
            {
                InventoryAdjustmentId = ParentId,
                LineNumber = number + 1,
                ProductId = Input.ProductId,
                StockLotSerialId = Input.StockLotSerialId,
                SystemQuantity = unit?.Quantity ?? systemQuantity,
                AdjustedQuantity = Input.Quantity,
                UnitCost = unit?.UnitCost ?? Input.UnitCost
            };
            db.InventoryAdjustmentLines.Add(line); lineId = line.Id;
        }
        else
        {
            var stockCount = await db.InventoryStockCounts.AsNoTracking()
                .SingleAsync(x => x.Id == ParentId);
            var number = await db.InventoryStockCountLines
                .Where(x => x.InventoryStockCountId == ParentId)
                .Select(x => (int?)x.LineNumber).MaxAsync() ?? 0;
            var systemQuantity = await CurrentQuantityAsync(
                Input.ProductId, stockCount.WarehouseId);
            var line = new InventoryStockCountLine
            {
                InventoryStockCountId = ParentId,
                LineNumber = number + 1,
                ProductId = Input.ProductId,
                StockLotSerialId = Input.StockLotSerialId,
                SystemQuantity = unit?.Quantity ?? systemQuantity,
                CountedQuantity = Input.Quantity
            };
            db.InventoryStockCountLines.Add(line); lineId = line.Id;
        }
        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Inventory, lineId.ToString(),
            $"menambah item pada {ParentCode}.");
        TempData["Success"] = $"Item berhasil ditambahkan ke {ParentCode}.";
        return RedirectToPage(
            "/Inventory/Overview", null,
            new { type = ParentType, id = ParentId }, "relation-item");
    }

    private async Task<bool> LoadAsync()
    {
        ParentType = ParentType.Trim().ToLowerInvariant();
        if (ParentType == "transfer")
        {
            var item = await db.InventoryTransfers.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == ParentId && x.Status == "Draft");
            if (item is null) return false;
            ParentCode = item.Number; Title = "Transfer Item"; warehouseId = item.SourceWarehouseId;
        }
        else if (ParentType == "adjustment")
        {
            var item = await db.InventoryAdjustments.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == ParentId && x.Status == "Draft");
            if (item is null) return false;
            ParentCode = item.Number; Title = "Adjustment Item"; warehouseId = item.WarehouseId;
        }
        else if (ParentType == "stock-count")
        {
            var item = await db.InventoryStockCounts.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == ParentId && x.Status == "Draft");
            if (item is null) return false;
            ParentCode = item.Number; Title = "Stock Count Line"; warehouseId = item.WarehouseId;
        }
        else return false;

        Products = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.IsInventoryItem).OrderBy(x => x.Code)
            .Select(x => new ProductOption(x.Id, x.Code, x.Name, x.DefaultUom, x.TrackingType))
            .ToListAsync();
        if (ParentType != "transfer") Units = await db.StockLotSerials.AsNoTracking().Where(x => x.WarehouseId == warehouseId && x.TrackingType == "Serial" && (x.Status == "Available" || x.Status == "Blocked" || x.Status == "Missing" || x.Status == "AdjustedOut")).OrderBy(x => x.Number).ToListAsync();
        return true;
    }

    private async Task<decimal> CurrentQuantityAsync(Guid productId, Guid warehouseId)
        => await db.StockBalances.AsNoTracking()
            .Where(x => x.ProductId == productId && x.WarehouseId == warehouseId)
            .Select(x => (decimal?)x.OnHandQuantity).FirstOrDefaultAsync() ?? 0;

    private Task<bool> CanEditAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Inventory, PermissionActions.Edit);

    public sealed class LineInput
    {
        public Guid ProductId { get; set; }
        public Guid? StockLotSerialId { get; set; }
        [Range(typeof(decimal), "0", "999999999999")]
        public decimal Quantity { get; set; }
        [Range(typeof(decimal), "0", "999999999999")]
        public decimal UnitCost { get; set; }
    }
    public sealed record ProductOption(
        Guid Id, string Code, string Name, string Uom, string TrackingType);
}
