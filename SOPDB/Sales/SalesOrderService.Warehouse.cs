using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Sales;

public sealed partial class SalesOrderService
{
    public async Task<SalesOrderResult> UpdateLineWarehouseAsync(
        UpdateSalesOrderLineWarehouseCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return SalesOrderResult.Failure("Tidak memiliki akses mengubah Sales Order.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return SalesOrderResult.Failure("Identitas actor tidak valid.");
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null) return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        if (order.Version != command.BaseVersion) return VersionConflict(order);
        if (order.Status != SalesOrderStatuses.Draft)
            return SalesOrderResult.Failure("Gudang hanya dapat diubah saat Sales Order Draft.");
        var line = await db.SalesOrderLines.SingleOrDefaultAsync(
            x => x.Id == command.SalesOrderLineId && x.SalesOrderId == order.Id, cancellationToken);
        if (line is null) return SalesOrderResult.Failure("Baris Sales Order tidak ditemukan.");
        if (line.ReservedQuantity != 0 || line.DeliveredQuantity != 0 || line.InvoicedQuantity != 0 ||
            await db.InventoryReservations.IgnoreQueryFilters().AnyAsync(x =>
                x.SourceType == "SalesOrder" && x.SourceNumber == ReservationSourceNumber(order, line) &&
                x.Status == "Active", cancellationToken))
            return SalesOrderResult.Failure("Gudang tidak dapat diubah karena baris sudah direservasi atau diproses.");
        var warehouse = await db.Warehouses.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == command.WarehouseId && x.IsActive, cancellationToken);
        if (warehouse is null) return SalesOrderResult.Failure("Pilih gudang yang aktif.");
        if (order.BranchId.HasValue && order.BranchId != warehouse.BranchId)
            return SalesOrderResult.Failure("Gudang harus berada di cabang Sales Order.");
        var scopeError = await CheckStockScopeAsync(order, [line], principal, PermissionActions.Edit, cancellationToken);
        if (scopeError is not null || !await RecordScopeGuard.AllowsAsync(db, principal,
                PermissionResources.SalesOrder, PermissionActions.Edit, warehouse.BranchId, warehouse.Id,
                order.CreatedBy, cancellationToken))
            return SalesOrderResult.Failure("Gudang berada di luar akses cabang, gudang, atau pemilik Sales Order Anda.");
        if (line.WarehouseId == warehouse.Id)
            return SalesOrderResult.Success(order.Id, order.Number, order.Version);
        var before = new { Order = Snapshot(order), Line = Snapshot(line) };
        if (!order.BranchId.HasValue)
        {
            var anotherBranch = await (
                from other in db.SalesOrderLines.AsNoTracking()
                join location in db.Warehouses.AsNoTracking() on other.WarehouseId equals location.Id
                where other.SalesOrderId == order.Id && other.Id != line.Id && location.BranchId != warehouse.BranchId
                select other.Id).AnyAsync(cancellationToken);
            if (anotherBranch) return SalesOrderResult.Failure("Semua gudang Sales Order harus berada di cabang yang sama.");
            order.BranchId = warehouse.BranchId;
        }
        line.WarehouseId = warehouse.Id;
        line.Version++;
        Touch(order, actor.Value);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "UPDATE_WAREHOUSE", PermissionResources.SalesOrder,
            order.Id.ToString(), $"Mengubah gudang baris #{line.LineNumber} Sales Order {order.Number}.",
            before, new { Order = Snapshot(order), Line = Snapshot(line) }, cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }
}
