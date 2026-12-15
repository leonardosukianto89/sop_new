using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Security;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Sales;

public sealed partial class SalesOrderService
{
    private async Task<string?> CheckStockScopeAsync(SalesOrder order, IEnumerable<SalesOrderLine> lines,
        ClaimsPrincipal principal, string action, CancellationToken token)
    {
        foreach (var warehouseId in lines.Select(x => x.WarehouseId).OfType<Guid>().Distinct())
        {
            var warehouse = await db.Warehouses.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == warehouseId && x.IsActive, token);
            if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.SalesOrder,
                    action, warehouse.BranchId, warehouse.Id, order.CreatedBy, token))
                return "Sales Order stock operation is outside your branch, warehouse or owner scope.";
        }
        return null;
    }

    public async Task<SalesOrderResult> ReserveAvailableStockAsync(ReserveSalesOrderStockCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return SalesOrderResult.Failure("Tidak memiliki akses reservasi Sales Order.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return SalesOrderResult.Failure("Identitas actor tidak valid.");
        var order = await LoadAsync(command.SalesOrderId, cancellationToken);
        if (order is null) return SalesOrderResult.Failure("Sales Order tidak ditemukan.");
        if (order.Version != command.BaseVersion) return VersionConflict(order);
        if (order.Status is not SalesOrderStatuses.Confirmed and not SalesOrderStatuses.Processing and not SalesOrderStatuses.PartiallyFulfilled)
            return SalesOrderResult.Failure("Reserve stock requires a confirmed Sales Order with outstanding fulfillment.");
        var before = Snapshot(order);
        var errors = await ReserveInventoryAsync(order, actor.Value, principal, PermissionActions.Edit, cancellationToken, refreshOnly: true);
        if (errors.Count > 0) return SalesOrderResult.Failure(errors.ToArray());
        Touch(order, actor.Value);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "RESERVE_STOCK", PermissionResources.SalesOrder, order.Id.ToString(),
            $"Reserved available stock for Sales Order {order.Number}.", before, Snapshot(order), cancellationToken: cancellationToken);
        return SalesOrderResult.Success(order.Id, order.Number, order.Version);
    }
}
