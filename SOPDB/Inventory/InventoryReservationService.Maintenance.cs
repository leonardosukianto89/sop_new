using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Inventory;

public sealed partial class InventoryReservationService
{
    public async Task<ReservationReconciliation> GetReconciliationAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await permissions.HasPermissionAsync(principal, PermissionResources.Inventory, PermissionActions.View) ||
            !await IsAdministratorAsync(principal, cancellationToken)) throw new UnauthorizedAccessException();
        var balances = await db.StockBalances.AsNoTracking().ToListAsync(cancellationToken);
        var reservations = await db.InventoryReservations.AsNoTracking().ToListAsync(cancellationToken);
        var sourceLines = await ReadSourceLinesAsync(cancellationToken);
        var productIds = balances.Select(x => x.ProductId).Concat(reservations.Select(x => x.ProductId)).Concat(sourceLines.Select(x => x.Line.ProductId)).Distinct().ToArray();
        var warehouseIds = balances.Select(x => x.WarehouseId).Concat(reservations.Select(x => x.WarehouseId)).Concat(sourceLines.Where(x => x.Line.WarehouseId.HasValue).Select(x => x.Line.WarehouseId!.Value)).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);
        var warehouses = await db.Warehouses.AsNoTracking().Where(x => warehouseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Code, cancellationToken);
        var pairs = balances.Select(x => (x.ProductId, x.WarehouseId)).Concat(reservations.Select(x => (x.ProductId, x.WarehouseId)))
            .Concat(sourceLines.Where(x => x.Line.WarehouseId.HasValue && x.Line.ReservedQuantity > 0).Select(x => (ProductId: x.Line.ProductId, WarehouseId: x.Line.WarehouseId!.Value))).Distinct();
        var now = DateTime.UtcNow;
        var open = reservations.Where(IsOpen).ToArray();
        var rows = pairs.Select(pair => new ReservationReconciliationRow(pair.ProductId, pair.WarehouseId,
            products.GetValueOrDefault(pair.ProductId, pair.ProductId.ToString()), warehouses.GetValueOrDefault(pair.WarehouseId, pair.WarehouseId.ToString()),
            balances.SingleOrDefault(x => x.ProductId == pair.ProductId && x.WarehouseId == pair.WarehouseId)?.ReservedQuantity ?? 0,
            open.Where(x => x.ProductId == pair.ProductId && x.WarehouseId == pair.WarehouseId).Sum(InventoryReservationRules.Remaining),
            open.Where(x => x.ProductId == pair.ProductId && x.WarehouseId == pair.WarehouseId && x.ExpiresAt <= now).Sum(InventoryReservationRules.Remaining),
            sourceLines.Where(x => x.Line.ProductId == pair.ProductId && x.Line.WarehouseId == pair.WarehouseId).Sum(x => x.Line.ReservedQuantity),
            open.Where(x => x.ProductId == pair.ProductId && x.WarehouseId == pair.WarehouseId && x.SourceType == "SalesOrder" && FindSource(x, sourceLines) is not null).Sum(InventoryReservationRules.Remaining)))
            .OrderBy(x => x.ProductCode).ThenBy(x => x.WarehouseCode).ToArray();
        return new(rows, open.Count(x => x.ExpiresAt <= now), reservations.Count(x => !InventoryReservationRules.HasValidQuantities(x)),
            open.Count(x => x.SourceType != "Manual" && FindSource(x, sourceLines) is null), now);
    }

    public async Task<InventoryPostingResult> ReconcileAsync(string reason, Guid requestId, ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await permissions.HasPermissionAsync(principal, PermissionResources.Inventory, PermissionActions.Edit) || !await IsAdministratorAsync(principal, cancellationToken))
            return Fail("Rekonsiliasi reservasi hanya dapat dijalankan administrator aktif.");
        if (requestId == Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500) return Fail("Request ID dan alasan rekonsiliasi maksimum 500 karakter wajib diisi.");
        var payload = new { Reason = reason.Trim() };
        var replay = await ReplayAsync(principal, "reconcile", requestId, payload, cancellationToken);
        if (replay is not null) return replay;
        var reservations = await db.InventoryReservations.ToListAsync(cancellationToken);
        var balances = await db.StockBalances.ToListAsync(cancellationToken);
        var sources = await ReadSourceLinesAsync(cancellationToken);
        if (reservations.Any(x => !InventoryReservationRules.HasValidQuantities(x))) return Fail("Terdapat quantity reservasi tidak valid. Koreksi dokumen sumber sebelum rekonsiliasi.");
        var now = DateTime.UtcNow;
        var expired = reservations.Where(x => IsOpen(x) && x.ExpiresAt <= now).ToArray();
        var remaining = reservations.Where(x => IsOpen(x) && !expired.Contains(x)).ToArray();
        if (remaining.Any(x => x.SourceType != "Manual" && FindSource(x, sources) is null)) return Fail("Reservasi aktif memiliki sumber tidak valid. Periksa referensi sumber sebelum rekonsiliasi.");
        foreach (var item in remaining.Where(x => x.SourceType == "SalesOrder"))
        {
            var source = FindSource(item, sources)!;
            if (source.Order.Status is SalesOrderStatuses.Cancelled or SalesOrderStatuses.Completed or SalesOrderStatuses.Closed)
                return Fail("Reservasi aktif menunjuk Sales Order terminal. Lepaskan melalui dokumen sumber terlebih dahulu.");
        }
        foreach (var group in remaining.GroupBy(x => (x.ProductId, x.WarehouseId)))
        {
            var balance = balances.SingleOrDefault(x => x.ProductId == group.Key.ProductId && x.WarehouseId == group.Key.WarehouseId);
            if (balance is null || group.Sum(InventoryReservationRules.Remaining) > balance.OnHandQuantity - balance.BlockedQuantity - balance.QuarantineQuantity)
                return Fail("Dokumen reservasi aktif melebihi stok fisik yang tersedia. Rekonsiliasi stok diperlukan.");
        }
        var sourcePlans = sources.Select(source => new { Source = source, Quantity = remaining.Where(x => x.SourceType == "SalesOrder" && MatchesSource(x, source)).Sum(InventoryReservationRules.Remaining) }).ToArray();
        if (sourcePlans.Any(x => x.Quantity > x.Source.Line.Quantity - x.Source.Line.DeliveredQuantity - x.Source.Line.CancelledQuantity)) return Fail("Reservasi sumber melebihi quantity Sales Order yang belum dikirim.");
        var changes = new List<(string Entity, string Action, string Summary, object Before, object After)>();
        foreach (var item in expired)
        {
            var before = Snapshot(item);
            item.ReleasedQuantity += InventoryReservationRules.Remaining(item); item.Status = InventoryReservationStatuses.Expired; item.Version++;
            changes.Add((item.Id.ToString(), "EXPIRE_RESERVATION", $"rekonsiliasi expiry {item.Number}.", before, Snapshot(item)));
        }
        foreach (var group in sourcePlans.Where(x => x.Source.Line.ReservedQuantity != x.Quantity).GroupBy(x => x.Source.Order.Id))
        {
            var order = group.First().Source.Order;
            var before = new { order.Id, order.Number, order.Version, Lines = group.Select(x => new { x.Source.Line.Id, x.Source.Line.ReservedQuantity, x.Source.Line.FulfillmentStatus }).ToArray() };
            foreach (var plan in group) { plan.Source.Line.ReservedQuantity = plan.Quantity; plan.Source.Line.Version++; RefreshFulfillment(plan.Source.Line); }
            order.Version++; order.UpdatedAt = now; order.UpdatedBy = Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
            changes.Add((order.Id.ToString(), "RECONCILE_RESERVATIONS", $"menyesuaikan reserved Sales Order {order.Number}.", before,
                new { order.Id, order.Number, order.Version, Lines = group.Select(x => new { x.Source.Line.Id, x.Source.Line.ReservedQuantity, x.Source.Line.FulfillmentStatus }).ToArray() }));
        }
        foreach (var balance in balances)
        {
            var quantity = remaining.Where(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId).Sum(InventoryReservationRules.Remaining);
            if (balance.ReservedQuantity == quantity) continue;
            var before = BalanceSnapshot(balance);
            balance.ReservedQuantity = quantity; balance.Version++; balance.UpdatedAt = now;
            changes.Add((balance.Id.ToString(), "RECONCILE_RESERVED_BALANCE", "menyesuaikan saldo reserved.", before, BalanceSnapshot(balance)));
        }
        foreach (var item in expired) await FreeSerialAsync(item, cancellationToken);
        var result = InventoryPostingResult.Success(Guid.Empty, "Reservation reconciliation", changes.Count);
        Remember(principal, "reconcile", requestId, payload, result);
        if (changes.Count == 0) await db.SaveChangesAsync(cancellationToken);
        else foreach (var change in changes) await audit.WriteAsync(principal, change.Action, PermissionResources.Inventory,
            change.Entity, change.Summary, change.Before, new { Detail = change.After, Reason = reason.Trim() }, cancellationToken: cancellationToken);
        return result;
    }

    public async Task<InventoryPostingResult> ExpireDueAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        if (utcNow.Kind != DateTimeKind.Utc) return Fail("Expiry maintenance memerlukan waktu UTC.");
        var items = await db.InventoryReservations.Where(InventoryReservationRules.Open).Where(x => x.ExpiresAt <= utcNow)
            .OrderBy(x => x.ExpiresAt).Take(50).ToListAsync(cancellationToken);
        if (items.Count == 0) return InventoryPostingResult.Success(Guid.Empty, "No reservations due", 0);
        var sources = await ReadSourceLinesAsync(cancellationToken);
        var balances = new Dictionary<(Guid, Guid), StockBalance>();
        foreach (var group in items.GroupBy(x => (x.ProductId, x.WarehouseId)))
        {
            var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == group.Key.ProductId && x.WarehouseId == group.Key.WarehouseId, cancellationToken);
            if (balance is null || group.Any(x => !InventoryReservationRules.HasValidQuantities(x)) ||
                await DocumentReservedAsync(group.Key.ProductId, group.Key.WarehouseId, cancellationToken) != balance.ReservedQuantity)
                return Fail("RECONCILIATION_REQUIRED: Expiry tidak dapat mengubah saldo yang belum sesuai dokumen.");
            balances.Add(group.Key, balance);
        }
        foreach (var group in items.Where(x => x.SourceType != "Manual").GroupBy(x => x.SourceNumber))
        {
            var source = FindSource(group.First(), sources);
            var sourceReservations = await db.InventoryReservations.Where(InventoryReservationRules.Open)
                .Where(x => x.SourceType == "SalesOrder" && x.SourceNumber == group.Key).ToListAsync(cancellationToken);
            if (source is null || sourceReservations.Any(x => !MatchesSource(x, source) || !InventoryReservationRules.HasValidQuantities(x)) ||
                source.Line.ReservedQuantity != sourceReservations.Sum(InventoryReservationRules.Remaining))
                return Fail("RECONCILIATION_REQUIRED: Sumber expiry tidak sesuai detail reservasi.");
        }
        var changes = new List<(InventoryReservation Item, object Before)>();
        foreach (var item in items)
        {
            changes.Add((item, Snapshot(item)));
            var quantity = InventoryReservationRules.Remaining(item);
            var balance = balances[(item.ProductId, item.WarehouseId)];
            balance.ReservedQuantity -= quantity; balance.Version++; balance.UpdatedAt = utcNow;
            if (item.SourceType == "SalesOrder") { var source = FindSource(item, sources)!; source.Line.ReservedQuantity -= quantity; source.Line.Version++; RefreshFulfillment(source.Line); }
            item.ReleasedQuantity += quantity; item.Status = InventoryReservationStatuses.Expired; item.Version++;
        }
        foreach (var order in items.Where(x => x.SourceType == "SalesOrder").Select(x => FindSource(x, sources)!.Order).DistinctBy(x => x.Id)) { order.Version++; order.UpdatedAt = utcNow; }
        foreach (var item in items) await FreeSerialAsync(item, cancellationToken);
        foreach (var change in changes) await audit.WriteAsync(null, "EXPIRE_RESERVATION", PermissionResources.Inventory,
            change.Item.Id.ToString(), $"melepas expiry reservation {change.Item.Number} secara otomatis.", change.Before, Snapshot(change.Item), cancellationToken: cancellationToken);
        return InventoryPostingResult.Success(Guid.Empty, "Expired reservations", items.Count);
    }

    private async Task<List<SourceLine>> ReadSourceLinesAsync(CancellationToken token) =>
        await (from line in db.SalesOrderLines join order in db.SalesOrders on line.SalesOrderId equals order.Id select new SourceLine(order, line)).ToListAsync(token);
    private static bool IsOpen(InventoryReservation item) => InventoryReservationStatuses.Open.Contains(item.Status) && InventoryReservationRules.Remaining(item) > 0;
    private static bool MatchesSource(InventoryReservation reservation, SourceLine source) => reservation.SourceType == "SalesOrder" &&
        reservation.SourceNumber == $"{source.Order.Number}/{source.Line.LineNumber:000}" && reservation.ProductId == source.Line.ProductId && reservation.WarehouseId == source.Line.WarehouseId;
    private static SourceLine? FindSource(InventoryReservation reservation, IEnumerable<SourceLine> sources) => sources.SingleOrDefault(x => MatchesSource(reservation, x));
    private async Task<bool> IsAdministratorAsync(ClaimsPrincipal principal, CancellationToken token) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && await db.Users.AsNoTracking().AnyAsync(x => x.Id == id && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token);
    private static void RefreshFulfillment(SalesOrderLine line) => line.FulfillmentStatus = line.InvoicedQuantity > 0
        ? line.InvoicedQuantity >= line.Quantity ? "Invoiced" : "PartiallyInvoiced"
        : line.CancelledQuantity >= line.Quantity - line.DeliveredQuantity ? "Cancelled" : line.DeliveredQuantity >= line.Quantity ? "Fulfilled" :
        line.ReservedQuantity > 0 ? line.ReservedQuantity >= line.Quantity - line.DeliveredQuantity ? "Reserved" : "PartiallyReserved" :
        line.DeliveredQuantity > 0 ? "PartiallyFulfilled" : "Open";
    private sealed record SourceLine(SalesOrder Order, SalesOrderLine Line);
}
