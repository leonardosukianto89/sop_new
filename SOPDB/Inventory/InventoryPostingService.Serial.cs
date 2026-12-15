using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed partial class InventoryPostingService
{
    private async Task<string?> ValidateCountedUnitAsync(Guid productId, StockLotSerial? unit, decimal delta, DateOnly date, CancellationToken token)
    {
        var serial = await db.Products.AnyAsync(x => x.Id == productId && x.TrackingType == "Serial", token);
        if (!serial && unit?.TrackingType != "Serial") return null;
        if (unit?.TrackingType != "Serial") return "Produk serial wajib memilih unit IMEI; unit baru diterima melalui penerimaan barang.";
        if (unit.Quantity is not 0 and not 1 || unit.Quantity + delta is not 0 and not 1)
            return "Kuantitas setiap unit serial harus nol atau satu.";
        if (delta == 0) return null;
        if (delta < 0 && (unit.Quantity != 1 || unit.Status is not "Available" and not "Blocked"))
            return "Hanya unit tersedia/blocked yang dapat dikeluarkan lewat penyesuaian stok.";
        if (delta > 0 && (unit.Quantity != 0 || unit.Status is not "Missing" and not "AdjustedOut"))
            return "Penambahan hanya untuk unit yang sebelumnya hilang/dikeluarkan melalui penyesuaian; gunakan retur untuk unit terjual.";
        if (await db.InventoryReservations.Where(InventoryReservationRules.Open).AnyAsync(x => x.StockLotSerialId == unit.Id, token))
            return "Unit masih direservasi.";
        if (unit.ReceivedAt.HasValue && DateOnly.FromDateTime(unit.ReceivedAt.Value) > date ||
            await db.StockUnitEvents.AnyAsync(x => x.StockLotSerialId == unit.Id && x.EffectiveAt > date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), token))
            return "Tanggal penyesuaian mendahului histori unit.";
        return null;
    }

    private void ApplyCountedUnit(StockLotSerial unit, decimal delta, StockBalance balance, DateOnly date, string source, Guid sourceId, Guid lineId, string number, Guid branchId, ClaimsPrincipal user)
    {
        if (delta == 0) return;
        unit.Quantity += delta;
        if (unit.TrackingType != "Serial") return;
        var blocked = unit.ConditionId.HasValue && db.DistributionReferences.Any(x => x.Id == unit.ConditionId && !x.CanSell);
        if (delta < 0 && unit.Status == "Blocked") balance.BlockedQuantity--;
        if (delta > 0 && blocked) balance.BlockedQuantity++;
        unit.Status = delta < 0 ? source == "InventoryStockCount" ? "Missing" : "AdjustedOut" : blocked ? "Blocked" : "Available";
        unit.Version++;
        db.StockUnitEvents.Add(new StockUnitEvent
        {
            StockLotSerialId = unit.Id, ProductId = unit.ProductId, BranchId = branchId,
            FromWarehouseId = delta < 0 ? unit.WarehouseId : null, ToWarehouseId = delta > 0 ? unit.WarehouseId : null,
            EventType = delta < 0 ? "CountDecrease" : "CountIncrease", SourceType = source, SourceId = sourceId,
            SourceLineId = lineId, SourceNumber = number, Condition = unit.Condition,
            EffectiveAt = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            CreatedBy = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!)
        });
    }
}
