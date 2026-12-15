using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed partial class InventoryReservationService(ApplicationDbContext db, IPermissionChecker permissions,
    TransactionNumberService numbers, AuditService audit) : IInventoryReservationService
{
    public async Task<InventoryPostingResult> CreateManualAsync(CreateManualReservationCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await permissions.HasPermissionAsync(principal, PermissionResources.Inventory, PermissionActions.Create))
            return Fail("Permission Create Inventory diperlukan.");
        using var entry = db.BeginTransactionEntry();
        if (command.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(command.SourceNumber) || command.SourceNumber.Trim().Length > 50 ||
            command.RequestedQuantity <= 0 || command.ReservedQuantity <= 0 || command.ReservedQuantity > command.RequestedQuantity ||
            decimal.Round(command.RequestedQuantity, 6) != command.RequestedQuantity || decimal.Round(command.ReservedQuantity, 6) != command.ReservedQuantity)
            return Fail("Referensi, request ID, dan quantity positif dengan maksimum enam desimal wajib valid.");
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.WarehouseId && x.IsActive, cancellationToken);
        if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Inventory,
                PermissionActions.Create, warehouse.BranchId, warehouse.Id, token: cancellationToken))
            return Fail("Warehouse tidak tersedia dalam scope Create Anda.");
        DateTime? expires;
        try { expires = await BusinessDateClock.CompanyToUtcAsync(db, command.ExpiresAt, cancellationToken); }
        catch (InvalidOperationException exception) { return Fail(exception.Message); }
        var payload = new { command.ProductId, command.WarehouseId, command.StockLotSerialId,
            SourceNumber = command.SourceNumber.Trim(), Requested = Canonical(command.RequestedQuantity),
            Reserved = Canonical(command.ReservedQuantity), ExpiresAt = expires };
        var replay = await ReplayAsync(principal, "create", command.RequestId, payload, cancellationToken);
        if (replay is not null) return replay;
        if (expires <= DateTime.UtcNow) return Fail("Expiry harus setelah waktu saat ini.");
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.ProductId && x.IsActive && x.IsInventoryItem, cancellationToken);
        if (product is null) return Fail("Product inventory aktif wajib dipilih.");
        var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == product.Id && x.WarehouseId == warehouse.Id, cancellationToken);
        if (balance is null || balance.AvailableQuantity < command.ReservedQuantity)
            return Fail("Quantity reservasi melebihi stok tersedia. Muat ulang kartu stok.");
        if (await DocumentReservedAsync(product.Id, warehouse.Id, cancellationToken) != balance.ReservedQuantity)
            return Fail("Saldo reserved belum sesuai dokumen. Minta administrator menjalankan rekonsiliasi reservasi.");
        StockLotSerial? lot = null;
        if (command.StockLotSerialId is { } lotId)
        {
            lot = await db.StockLotSerials.SingleOrDefaultAsync(x => x.Id == lotId && x.ProductId == product.Id && x.WarehouseId == warehouse.Id, cancellationToken);
            if (lot is null || lot.Status != "Available" || lot.Quantity < command.ReservedQuantity)
                return Fail("Lot/serial tidak tersedia pada product dan warehouse yang dipilih.");
            var held = await db.InventoryReservations.Where(InventoryReservationRules.Open).Where(x => x.StockLotSerialId == lot.Id)
                .SumAsync(x => (decimal?)(x.ReservedQuantity - x.ConsumedQuantity - x.ReleasedQuantity), cancellationToken) ?? 0;
            if (lot.Quantity - held < command.ReservedQuantity) return Fail("Lot/serial sudah dialokasikan untuk reservasi lain.");
        }
        if (product.TrackingType == "Serial" && (lot is null || lot.TrackingType != "Serial" || command.ReservedQuantity != 1))
            return Fail("Reservasi product serial memerlukan satu unit serial tersedia dan quantity satu.");
        var number = await numbers.NextAsync("INVENTORY_RESERVATION", "RSV", 5);
        var before = BalanceSnapshot(balance);
        var reservation = new InventoryReservation { Number = number, ProductId = product.Id, WarehouseId = warehouse.Id,
            StockLotSerialId = lot?.Id, SourceType = "Manual", SourceNumber = command.SourceNumber.Trim(),
            RequestedQuantity = command.RequestedQuantity, ReservedQuantity = command.ReservedQuantity,
            ExpiresAt = expires, Status = InventoryReservationStatuses.Active };
        db.InventoryReservations.Add(reservation);
        balance.ReservedQuantity += reservation.ReservedQuantity;
        balance.UpdatedAt = DateTime.UtcNow; balance.Version++;
        if (lot?.TrackingType == "Serial") { lot.Status = "Reserved"; lot.Version++; }
        var result = InventoryPostingResult.Success(reservation.Id, reservation.Number, reservation.Version);
        Remember(principal, "create", command.RequestId, payload, result);
        await audit.WriteAsync(principal, "CREATE", PermissionResources.Inventory, reservation.Id.ToString(),
            $"membuat manual reservation {number}.", new { Balance = before },
            new { Reservation = Snapshot(reservation), Balance = BalanceSnapshot(balance) }, cancellationToken: cancellationToken);
        return result;
    }

    public async Task<InventoryPostingResult> ReleaseAsync(ReleaseInventoryReservationCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await permissions.HasPermissionAsync(principal, PermissionResources.Inventory, PermissionActions.Edit)) return Fail("Permission Edit Inventory diperlukan.");
        if (command.RequestId == Guid.Empty || command.BaseVersion <= 0 || string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 500)
            return Fail("Request ID, version, dan alasan pelepasan maksimum 500 karakter wajib diisi.");
        var item = await db.InventoryReservations.SingleOrDefaultAsync(x => x.Id == command.ReservationId, cancellationToken);
        if (item is null) return Fail("Reservation tidak tersedia.");
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.WarehouseId, cancellationToken);
        if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Inventory,
                PermissionActions.Edit, warehouse.BranchId, warehouse.Id, token: cancellationToken)) return Fail("Reservation di luar scope Edit Anda.");
        var payload = new { command.ReservationId, command.BaseVersion, Quantity = command.Quantity.HasValue ? Canonical(command.Quantity.Value) : null, Reason = command.Reason.Trim() };
        var replay = await ReplayAsync(principal, "release", command.RequestId, payload, cancellationToken);
        if (replay is not null) return replay;
        if (item.Version != command.BaseVersion) return Fail("VERSION_CONFLICT: Reservation sudah berubah. Muat ulang halaman.");
        if (item.SourceType != "Manual") return Fail("Reservasi transaksi harus dilepas melalui dokumen sumber.");
        var remaining = InventoryReservationRules.Remaining(item);
        var quantity = command.Quantity ?? remaining;
        if (!InventoryReservationRules.HasValidQuantities(item) || !InventoryReservationStatuses.Open.Contains(item.Status) ||
            quantity <= 0 || quantity > remaining || decimal.Round(quantity, 6) != quantity) return Fail("Quantity pelepasan melebihi sisa reservasi atau reservation sudah selesai.");
        var balance = await db.StockBalances.SingleOrDefaultAsync(x => x.ProductId == item.ProductId && x.WarehouseId == item.WarehouseId, cancellationToken);
        if (balance is null || balance.ReservedQuantity < quantity || await DocumentReservedAsync(item.ProductId, item.WarehouseId, cancellationToken) != balance.ReservedQuantity)
            return Fail("Saldo reserved belum sesuai dokumen. Jalankan rekonsiliasi reservasi sebelum pelepasan.");
        var before = Snapshot(item);
        item.ReleasedQuantity += quantity; item.Version++; InventoryReservationRules.RefreshStatus(item);
        balance.ReservedQuantity -= quantity; balance.Version++; balance.UpdatedAt = DateTime.UtcNow;
        await FreeSerialAsync(item, cancellationToken);
        var result = InventoryPostingResult.Success(item.Id, item.Number, item.Version);
        Remember(principal, "release", command.RequestId, payload, result);
        await audit.WriteAsync(principal, "RELEASE_RESERVATION", PermissionResources.Inventory, item.Id.ToString(),
            $"melepas {quantity} dari {item.Number}.", before, new { Reservation = Snapshot(item), Reason = command.Reason.Trim() }, cancellationToken: cancellationToken);
        return result;
    }

    public async Task<InventoryPostingResult> UpdateExpiryAsync(Guid id, long baseVersion, DateTime? expiresAt,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await permissions.HasPermissionAsync(principal, PermissionResources.Inventory, PermissionActions.Edit))
            return Fail("Permission Edit Inventory diperlukan.");

        var item = await db.InventoryReservations.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (item is null) return Fail("Reservation tidak ditemukan.");
        var warehouse = await db.Warehouses.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == item.WarehouseId, cancellationToken);
        if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Inventory,
                PermissionActions.Edit, warehouse.BranchId, warehouse.Id, token: cancellationToken))
            return Fail("Reservation di luar scope Edit Anda.");
        if (item.Version != baseVersion) return Fail("VERSION_CONFLICT: Reservation sudah berubah. Muat ulang halaman.");
        if (item.SourceType != "Manual" || !InventoryReservationStatuses.Open.Contains(item.Status) ||
            InventoryReservationRules.Remaining(item) <= 0)
            return Fail("Hanya reservasi manual terbuka yang dapat diubah.");

        DateTime? expires;
        try { expires = await BusinessDateClock.CompanyToUtcAsync(db, expiresAt, cancellationToken); }
        catch (InvalidOperationException exception) { return Fail(exception.Message); }
        if (expires <= DateTime.UtcNow) return Fail("Expiry harus setelah waktu saat ini.");
        if (item.ExpiresAt == expires) return InventoryPostingResult.Success(item.Id, item.Number, item.Version);

        var before = Snapshot(item);
        item.ExpiresAt = expires;
        item.Version++;
        try
        {
            await audit.WriteAsync(principal, "UPDATE_RESERVATION_EXPIRY", PermissionResources.Inventory, item.Id.ToString(),
                $"mengubah masa berlaku {item.Number}.", before, Snapshot(item), cancellationToken: cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail("VERSION_CONFLICT: Reservation sudah berubah. Muat ulang halaman.");
        }
        return InventoryPostingResult.Success(item.Id, item.Number, item.Version);
    }

    private Task<decimal> DocumentReservedAsync(Guid productId, Guid warehouseId, CancellationToken token) =>
        SumReservedAsync(db.InventoryReservations.Where(InventoryReservationRules.Open).Where(x => x.ProductId == productId && x.WarehouseId == warehouseId), token);
    private static async Task<decimal> SumReservedAsync(IQueryable<InventoryReservation> query, CancellationToken token) =>
        await query.SumAsync(x => (decimal?)(x.ReservedQuantity - x.ConsumedQuantity - x.ReleasedQuantity), token) ?? 0;

    private async Task FreeSerialAsync(InventoryReservation reservation, CancellationToken token)
    {
        if (reservation.StockLotSerialId is not { } id || InventoryReservationRules.Remaining(reservation) > 0) return;
        var others = await db.InventoryReservations.Where(x => x.StockLotSerialId == id && x.Id != reservation.Id).ToListAsync(token);
        if (others.Any(x => InventoryReservationStatuses.Open.Contains(x.Status) && InventoryReservationRules.Remaining(x) > 0)) return;
        var unit = await db.StockLotSerials.SingleOrDefaultAsync(x => x.Id == id, token);
        if (unit is { TrackingType: "Serial", Status: "Reserved" }) { unit.Status = "Available"; unit.Version++; }
    }

    private async Task<InventoryPostingResult?> ReplayAsync(ClaimsPrincipal user, string action, Guid id, object payload, CancellationToken token)
    {
        var owner = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var key = Key(action, id);
        var found = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == IntegrationOwnerTypes.User && x.OwnerId == owner && x.Key == key, token);
        if (found is null) return null;
        if (found.RequestHash != Hash(payload)) return Fail("Idempotency key sudah dipakai untuk payload berbeda.");
        return JsonSerializer.Deserialize<InventoryPostingResult>(found.ResponseBodyJson!) ?? Fail("Hasil request sebelumnya tidak tersedia.");
    }

    private void Remember(ClaimsPrincipal user, string action, Guid id, object payload, InventoryPostingResult result)
    {
        var now = DateTime.UtcNow;
        db.IdempotencyKeys.Add(new IdempotencyKey { OwnerType = IntegrationOwnerTypes.User,
            OwnerId = user.FindFirstValue(ClaimTypes.NameIdentifier)!, Key = Key(action, id), Method = "POST",
            RequestPath = "/inventory/reservation/" + action, RequestHash = Hash(payload), Resource = PermissionResources.Inventory,
            EntityId = result.Id.ToString(), Status = IdempotencyKeyStatuses.Completed, ResponseStatusCode = 200,
            ResponseBodyJson = JsonSerializer.Serialize(result), CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddDays(30) });
    }

    private static string Key(string action, Guid id) => "inventory-reservation:" + action + ":" + id.ToString("N");
    private static string Hash(object payload) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))));
    private static string Canonical(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);
    private static InventoryPostingResult Fail(string message) => InventoryPostingResult.Failure(message);
    private static object Snapshot(InventoryReservation x) => new { x.Id, x.Number, x.ProductId, x.WarehouseId,
        x.StockLotSerialId, x.SourceType, x.SourceNumber, x.RequestedQuantity, x.ReservedQuantity,
        x.ConsumedQuantity, x.ReleasedQuantity, x.Status, x.ExpiresAt, x.Version };
    private static object BalanceSnapshot(StockBalance x) => new { x.Id, x.ProductId, x.WarehouseId,
        x.OnHandQuantity, x.ReservedQuantity, x.AvailableQuantity, x.Version };
}
