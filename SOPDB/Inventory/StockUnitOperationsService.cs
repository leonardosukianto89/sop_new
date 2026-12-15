using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed class StockUnitOperationsService(ApplicationDbContext db, IPermissionChecker permissions, TransactionNumberService numbers, AuditService audit) : IStockUnitOperationsService
{
    public async Task<StockUnitOperationResult> ExecuteAsync(StockUnitOperation c, ClaimsPrincipal user, CancellationToken token = default)
    {
        const string resource = PermissionResources.Inventory;
        if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.Post)) return Fail("Akses posting persediaan tidak diberikan.");
        using var scope = new RecordCommandScope(db, resource, PermissionActions.Post);
        var unit = await db.StockLotSerials.SingleOrDefaultAsync(x => x.Id == c.UnitId, token);
        if (unit is null || unit.TrackingType != "Serial" || unit.Version != c.Version) return Fail("Unit tidak tersedia atau versi sudah berubah.");
        if (c.Operation is not "Transfer" and not "Condition" and not "SendService" and not "ReceiveService") return Fail("Operasi unit tidak valid.");
        if (unit.Quantity != 1 || (c.Operation == "ReceiveService" ? unit.Status != "Service" : unit.Status is not "Available" and not "Blocked")) return Fail("Status unit tidak sesuai operasi.");
        if (string.IsNullOrWhiteSpace(c.Reason) || c.Reason.Length > 500 || c.Reference?.Length > 100) return Fail("Alasan wajib dan panjang referensi harus valid.");
        var effective = c.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        if (unit.ReceivedAt > effective || await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == unit.Id && x.EffectiveAt > effective, token)) return Fail("Tanggal operasi mendahului histori unit.");
        var source = await db.Warehouses.SingleOrDefaultAsync(x => x.Id == unit.WarehouseId && x.IsActive, token);
        if (source is null || !await RecordScopeGuard.AllowsAsync(db, user, resource, PermissionActions.Post, source.BranchId, source.Id, token: token)) return Fail("Scope gudang asal tidak diberikan.");
        var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == unit.ProductId && x.WarehouseId == unit.WarehouseId, token);
        if (balance is null) return Fail("Saldo persediaan unit tidak ditemukan.");
        var condition = c.ConditionId.HasValue ? await db.DistributionReferences.SingleOrDefaultAsync(x => x.Id == c.ConditionId && x.Kind == "Condition" && x.IsActive, token) : null;
        if (c.ConditionId.HasValue && condition is null || c.Operation == "Condition" && condition is null) return Fail("Kondisi barang tidak valid.");
        var currentCondition = unit.ConditionId.HasValue ? await db.DistributionReferences.SingleOrDefaultAsync(x => x.Id == unit.ConditionId, token) : null;
        var willBlock = condition is not null ? !condition.CanSell : currentCondition is not null && !currentCondition.CanSell;
        var wasBlocked = unit.Status == "Blocked";
        if (wasBlocked && balance.BlockedQuantity < 1 || c.Operation == "Condition" && willBlock && !wasBlocked && balance.AvailableQuantity < 1) return Fail("Saldo stok blokir/tersedia tidak sesuai operasi.");
        if (c.Operation != "ReceiveService" && await db.InventoryReservations.Where(InventoryReservationRules.Open).AnyAsync(x => x.StockLotSerialId == unit.Id, token)) return Fail("Unit masih direservasi untuk transaksi lain.");
        var destination = source;
        WarehouseProductLocation? location = null;
        StockBalance? destinationBalance = null;
        if (c.Operation == "Transfer")
        {
            destination = await db.Warehouses.SingleOrDefaultAsync(x => x.Id == c.WarehouseId && x.IsActive, token);
            if (destination is null || destination.Id == source.Id || destination.BranchId != source.BranchId) return Fail("Transfer unit memerlukan gudang tujuan berbeda dalam cabang yang sama.");
            if (!await RecordScopeGuard.AllowsAsync(db, user, resource, PermissionActions.Post, destination.BranchId, destination.Id, token: token)) return Fail("Scope gudang tujuan tidak diberikan.");
            if (unit.ConditionId.HasValue && !await db.DistributionReferences.AnyAsync(x => x.Id == unit.ConditionId && x.IsActive && x.CanTransfer, token)) return Fail("Kondisi unit tidak mengizinkan pemindahan.");
            location = await db.WarehouseProductLocations.SingleOrDefaultAsync(x => x.WarehouseId == destination.Id && x.ProductId == unit.ProductId && x.IsActive && x.IsDefaultReceipt, token);
            if (location is null || balance.AvailableQuantity + (wasBlocked ? 1 : 0) < 1) return Fail("Lokasi tujuan atau stok tersedia tidak mencukupi.");
            destinationBalance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == unit.ProductId && x.WarehouseId == destination.Id, token);
        }
        if (c.Operation == "SendService" && (balance.AvailableQuantity + (wasBlocked ? 1 : 0) < 1 || !await db.BusinessPartners.AnyAsync(x => x.Id == c.ServicePartnerId && x.IsActive, token))) return Fail("Mitra service atau stok tersedia tidak valid.");
        if (c.Operation == "ReceiveService" && balance.QuarantineQuantity < 1) return Fail("Saldo unit dalam service tidak konsisten.");
        var number = await numbers.NextAsync("STOCK_UNIT_OPERATION", "SU", 6);
        var previous = unit.Condition;
        var actor = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var oldShelf = unit.Shelf;
        var before = new { unit.WarehouseId, unit.Shelf, unit.Status, unit.Condition, unit.Quantity, unit.UnitCost, unit.Version, balance.OnHandQuantity, balance.BlockedQuantity, balance.QuarantineQuantity };
        if (condition is not null) { unit.ConditionId = condition.Id; unit.Condition = condition.Code; }
        if (c.Operation == "Transfer")
        {
            destinationBalance ??= new StockBalance { ProductId = unit.ProductId, WarehouseId = destination!.Id };
            if (db.Entry(destinationBalance).State == EntityState.Detached) db.StockBalances.Add(destinationBalance);
            balance.OnHandQuantity--; destinationBalance.OnHandQuantity++; destinationBalance.Version++; destinationBalance.UpdatedAt = DateTime.UtcNow;
            if (wasBlocked) balance.BlockedQuantity--;
            if (willBlock) destinationBalance.BlockedQuantity++;
            unit.Status = willBlock ? "Blocked" : "Available";
            unit.WarehouseId = destination!.Id; unit.Shelf = location!.Shelf;
            void Ledger(Guid warehouseId, string? shelf, decimal quantity) => db.StockLedgerEntries.Add(new StockLedgerEntry { ProductId = unit.ProductId, WarehouseId = warehouseId, StockLotSerialId = unit.Id, Shelf = shelf, MovementType = quantity < 0 ? "UnitTransferOut" : "UnitTransferIn", SourceType = "StockUnitOperation", SourceNumber = number, Quantity = quantity, UnitCost = unit.UnitCost, PostedAt = effective, IdempotencyKey = number + ":" + quantity });
            Ledger(source.Id, oldShelf, -1); Ledger(destination.Id, unit.Shelf, 1);
        }
        if (c.Operation == "Condition") { balance.BlockedQuantity += (willBlock ? 1 : 0) - (wasBlocked ? 1 : 0); unit.Status = willBlock ? "Blocked" : "Available"; }
        if (c.Operation == "SendService") { if (wasBlocked) balance.BlockedQuantity--; unit.Status = "Service"; balance.QuarantineQuantity++; }
        if (c.Operation == "ReceiveService") { unit.Status = willBlock ? "Blocked" : "Available"; balance.QuarantineQuantity--; if (willBlock) balance.BlockedQuantity++; }
        balance.Version++; balance.UpdatedAt = DateTime.UtcNow; unit.Version++;
        db.StockUnitEvents.Add(new StockUnitEvent { StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = source.BranchId, FromWarehouseId = source.Id, ToWarehouseId = destination!.Id, EventType = c.Operation, SourceType = "StockUnitOperation", SourceId = Guid.NewGuid(), SourceNumber = number, BusinessPartnerId = c.ServicePartnerId, PreviousCondition = previous, Condition = unit.Condition, Note = c.Reason.Trim() + (string.IsNullOrWhiteSpace(c.Reference) ? "" : " · " + c.Reference.Trim()), EffectiveAt = effective, CreatedBy = actor });
        await db.SaveChangesAsync(token);
        await audit.WriteAsync(user, "UNIT_" + c.Operation.ToUpperInvariant(), resource, unit.Id.ToString(), number + " · " + c.Reason.Trim(), before,
            new { unit.WarehouseId, unit.Shelf, unit.Status, unit.Condition, unit.Quantity, unit.UnitCost, unit.Version, SourceOnHand = balance.OnHandQuantity, DestinationOnHand = destinationBalance?.OnHandQuantity }, cancellationToken: token);
        return new(true, number);
    }
    private static StockUnitOperationResult Fail(string error) => new(false, Error: error);
}
