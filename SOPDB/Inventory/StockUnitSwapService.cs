using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed class StockUnitSwapService(ApplicationDbContext db, IPermissionChecker permissions, TransactionNumberService numbers, AuditService audit) : IStockUnitSwapService
{
    public async Task<StockUnitOperationResult> SwapAsync(SwapStockUnitCommand c, ClaimsPrincipal user, CancellationToken token = default)
    {
        if (c.Direction is not "Sales" and not "Purchase" || string.IsNullOrWhiteSpace(c.Reason) || c.Reason.Length > 500) return Fail("Jenis atau alasan tukar tidak valid.");
        var resource = c.Direction == "Sales" ? PermissionResources.SalesInvoice : PermissionResources.Purchasing;
        if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.Post) || !await permissions.HasPermissionAsync(user, PermissionResources.Inventory, PermissionActions.Post)) return Fail("Akses posting faktur/persediaan tidak diberikan.");
        using var scope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.Post);
        var old = await db.StockLotSerials.SingleOrDefaultAsync(x => x.Id == c.OriginalUnitId && x.TrackingType == "Serial", token);
        if (old is null || old.Version != c.OriginalVersion || (c.Direction == "Sales" ? old.Status != "Sold" || old.Quantity != 0 : old.Status is not "Available" and not "Blocked" || old.Quantity != 1)) return Fail("Status atau versi unit asal tidak sesuai.");
        if (!await new StockUnitSwapGuidanceService(db, permissions).AllowsAsync(user, old, c.Direction, token)) return Fail("Unit or invoice field access and scope do not allow this exchange.");
        var warehouse = await db.Warehouses.SingleOrDefaultAsync(x => x.Id == old.WarehouseId && x.IsActive, token);
        if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Inventory, PermissionActions.Post, warehouse.BranchId, warehouse.Id, token: token)) return Fail("Scope gudang tukar tidak diberikan.");
        if (!await RecordScopeGuard.AllowsAsync(db, user, resource, PermissionActions.Post, warehouse.BranchId, token: token)) return Fail("Scope faktur tukar tidak diberikan.");
        var effective = c.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        if (await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == old.Id && x.EffectiveAt > effective, token)) return Fail("Tanggal tukar mendahului histori unit.");
        var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == old.ProductId && x.WarehouseId == old.WarehouseId, token);
        if (balance is null) return Fail("Saldo stok tidak ditemukan.");
        StockUnitSale? sale = null; StockLotSerial replacement; PreparedSerialUnit? prepared = null;decimal? issuedCost = null;
        Guid invoiceId; Guid partnerId; string invoiceNumber;
        if (c.Direction == "Sales")
        {
            sale = await db.StockUnitSales.SingleOrDefaultAsync(x => x.StockLotSerialId == old.Id && x.SalesInvoiceLineId == c.InvoiceLineId && !x.IsReturned, token);
            var source = await (from line in db.SalesInvoiceLines join head in db.SalesInvoices on line.SalesInvoiceId equals head.Id where line.Id == c.InvoiceLineId && head.BranchId == warehouse.BranchId && (head.Status == "Approved" || head.Status == "Posted") select head).SingleOrDefaultAsync(token);
            if (sale is null || source is null || source.InvoiceDate > c.Date) return Fail("Unit tidak sesuai faktur penjualan yang disetujui.");
            // Restore the carrying cost actually issued for this physical unit.
            // The unit master can predate a FIFO allocation or landed cost.
            issuedCost = await (from movement in db.StockLedgerEntries.AsNoTracking() join e in db.StockUnitEvents.AsNoTracking()
                on new { movement.StockLotSerialId, movement.SourceNumber } equals new { StockLotSerialId = (Guid?)e.StockLotSerialId, e.SourceNumber }
                where movement.StockLotSerialId == old.Id && movement.Quantity < 0 &&
                    (movement.MovementType == "SalesGoodsIssue" && e.EventType == "Sale" || movement.MovementType == "SalesSwapOut" && e.EventType == "SalesSwapOut")
                orderby e.EffectiveAt descending, e.CreatedAt descending
                select (decimal?)movement.UnitCost).FirstOrDefaultAsync(token);
            invoiceId = source.Id; partnerId = source.CustomerId; invoiceNumber = source.Number;
            replacement = (await db.StockLotSerials.SingleOrDefaultAsync(x => x.Id == c.ReplacementUnitId && x.Id != old.Id && x.ProductId == old.ProductId && x.WarehouseId == old.WarehouseId && x.Status == "Available" && x.Quantity == 1, token))!;
            if (replacement is null || replacement.Version != c.ReplacementVersion || balance.AvailableQuantity < 1) return Fail("Unit pengganti harus tersedia, satu produk/gudang dan versi terbaru.");
            if (replacement.ConditionId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == replacement.ConditionId && x.CanSell && x.IsActive, token)) return Fail("Kondisi unit pengganti tidak boleh dijual.");
            if (await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == replacement.Id && x.EffectiveAt > effective, token)) return Fail("Tanggal tukar mendahului histori pengganti.");
        }
        else
        {
            var source = await (from line in db.SupplierInvoiceLines join head in db.SupplierInvoices on line.SupplierInvoiceId equals head.Id where line.Id == c.InvoiceLineId && head.BranchId == warehouse.BranchId && (head.Status == "Approved" || head.Status == "Posted") select new { line, head }).SingleOrDefaultAsync(token);
            if (source is null || source.head.InvoiceDate > c.Date || c.Replacement is null || !await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == old.Id && x.SourceType == "SupplierInvoice" && x.EventType == "Invoice" && x.SourceLineId == c.InvoiceLineId, token)) return Fail("Unit tidak sesuai faktur pembelian atau identitas pengganti kosong.");
            invoiceId = source.head.Id; partnerId = source.head.SupplierId; invoiceNumber = source.head.Number;
            var orderLine = await db.PurchaseOrderLines.SingleAsync(x => x.Id == source.line.PurchaseOrderLineId, token);
            try
            {
                var plan = await new SerialUnitPosting(db).PrepareReceiptAsync(new(source.head.PurchaseOrderId ?? Guid.Empty, "Goods", c.Date, null, null, [new(orderLine.Id, 1, 1, 0, old.UnitCost, null, null, SerialUnits: [c.Replacement])]), new Dictionary<Guid, SOPMODEL.Entities.Purchasing.PurchaseOrderLine> { [orderLine.Id] = orderLine }, token);
                prepared = plan[orderLine.Id].Single();
            }
            catch (InvalidOperationException ex) { return Fail(ex.Message); }
            replacement = prepared.Unit; replacement.WarehouseId = old.WarehouseId; replacement.Shelf = old.Shelf; replacement.SupplierId = old.SupplierId; replacement.PurchaseReceiptLineId = old.PurchaseReceiptLineId; replacement.ReceivedAt = effective;
            if (balance.AvailableQuantity + (old.Status == "Blocked" ? 1 : 0) < 1) return Fail("Stok tersedia tidak mencukupi untuk tukar supplier.");
        }
        if (await db.InventoryReservations.Where(InventoryReservationRules.Open).AnyAsync(x => x.StockLotSerialId == old.Id || x.StockLotSerialId == replacement.Id, token)) return Fail("Unit masih direservasi untuk transaksi lain.");
        var returnedCondition = c.ReturnedConditionId.HasValue ? await db.DistributionReferences.SingleOrDefaultAsync(x => x.Id == c.ReturnedConditionId && x.Kind == "Condition" && x.IsActive, token) : null;
        if (c.ReturnedConditionId.HasValue && returnedCondition is null) return Fail("Kondisi unit kembali tidak valid.");
        var number = await numbers.NextAsync("STOCK_UNIT_SWAP", "SWP", 6); var operationId = Guid.NewGuid(); var actor = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        // Number allocation saves its sequence. Keep unit mutations out of that
        // save so two serializable exchanges do not hold unit locks while one
        // waits for the process-wide number allocator.
        if (issuedCost.HasValue) old.UnitCost = issuedCost.Value;
        var oldCondition = old.Condition;
        if (c.Direction == "Sales")
        {
            if (returnedCondition is not null) { old.ConditionId = returnedCondition.Id; old.Condition = returnedCondition.Code; }
            var blocked = old.ConditionId.HasValue && await db.DistributionReferences.AnyAsync(x => x.Id == old.ConditionId && !x.CanSell, token);
            old.Status = blocked ? "Blocked" : "Available"; old.Quantity = 1; if (blocked) balance.BlockedQuantity++;
            replacement.Status = "Sold"; replacement.Quantity = 0; replacement.Version++; sale!.IsReturned = true;
            var imeis = await db.StockSerialIdentifiers.AsNoTracking().Where(x => x.StockLotSerialId == replacement.Id && x.IdentifierType == "IMEI").ToListAsync(token);
            db.StockUnitSales.Add(new StockUnitSale { StockLotSerialId = replacement.Id, SalesGoodsIssueLineId = sale.SalesGoodsIssueLineId, SalesOrderLineId = sale.SalesOrderLineId, SalesInvoiceLineId = c.InvoiceLineId, Number = replacement.Number, Imei1 = imeis.FirstOrDefault(x => x.SlotNo == 1)?.Value, Imei2 = imeis.FirstOrDefault(x => x.SlotNo == 2)?.Value, EngineNumber = replacement.EngineNumber, Condition = replacement.Condition, Note = c.Reason });
        }
        else
        {
            if (old.Status == "Blocked") balance.BlockedQuantity--;
            old.Status = "ReturnedToSupplier"; old.Quantity = 0;
            if (replacement.Status == "Blocked") balance.BlockedQuantity++;
            db.StockLotSerials.Add(replacement); db.StockSerialIdentifiers.AddRange(prepared!.Identifiers);
            db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = replacement.Id, ProductId = replacement.ProductId, BranchId = warehouse.BranchId, ToWarehouseId = warehouse.Id, EventType = "Invoice", SourceType = "SupplierInvoice", SourceId = invoiceId, SourceLineId = c.InvoiceLineId, SourceNumber = invoiceNumber, BusinessPartnerId = partnerId, Condition = replacement.Condition, Note = number, EffectiveAt = effective, CreatedBy = actor });
        }
        old.Version++; balance.Version++; balance.UpdatedAt = DateTime.UtcNow;
        void Movement(StockLotSerial unit, bool incoming)
        {
            var kind = c.Direction + "Swap" + (incoming ? "In" : "Out");
            db.StockLedgerEntries.Add(new StockLedgerEntry { ProductId = unit.ProductId, WarehouseId = warehouse.Id, StockLotSerialId = unit.Id, Shelf = unit.Shelf, MovementType = kind, SourceType = "StockUnitSwap", SourceNumber = number, Quantity = incoming ? 1 : -1, UnitCost = unit.UnitCost, PostedAt = effective, IdempotencyKey = number + ":" + unit.Id.ToString("N") });
            db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = warehouse.BranchId, FromWarehouseId = incoming ? null : warehouse.Id, ToWarehouseId = incoming ? warehouse.Id : null, EventType = kind, SourceType = "StockUnitSwap", SourceId = operationId, SourceLineId = c.InvoiceLineId, SourceNumber = number, BusinessPartnerId = partnerId, PreviousCondition = unit.Id == old.Id ? oldCondition : unit.Condition, Condition = unit.Condition, Note = c.Reason.Trim(), EffectiveAt = effective, CreatedBy = actor });
        }
        Movement(old, c.Direction == "Sales"); Movement(replacement, c.Direction != "Sales");
        await audit.WriteAsync(user, "SWAP_UNIT", resource, invoiceId.ToString(), number + " · " + c.Reason.Trim(), after: new { OriginalUnitId = old.Id, ReplacementUnitId = replacement.Id, c.InvoiceLineId, c.Direction, c.Date }, cancellationToken: token);
        return new(true, number, UnitId: replacement.Id);
    }
    private static StockUnitOperationResult Fail(string error) => new(false, Error: error);
}
