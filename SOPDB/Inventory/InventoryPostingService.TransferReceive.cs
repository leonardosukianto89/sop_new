using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Integration;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed partial class InventoryPostingService
{
    // Existing callers receive the remaining shipment. A repeated version uses
    // the same key; explicit partial receipts supply their own request ID.
    public Task<InventoryPostingResult> ReceiveTransferAsync(Guid transferId, long baseVersion,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default) =>
        ReceiveTransferAsync(new(transferId, baseVersion, null,
            new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"receive:{transferId:N}:{baseVersion}"))[..16])), principal, cancellationToken);

    public async Task<InventoryPostingResult> ReceiveTransferAsync(ReceiveInventoryTransferCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Post) ||
            !await TransferFieldsAllowedAsync(principal, command.Lines is not null, cancellationToken))
            return InventoryPostingResult.Failure("Permission Post dan akses quantity Inventory diperlukan.");
        using var scope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.Post);
        if (command.TransferId == Guid.Empty || command.BaseVersion < 1 || command.RequestId == Guid.Empty ||
            command.Lines is { Count: < 1 or > 100 } || command.Lines is not null &&
            (command.Lines.Select(x => x.TransferLineId).Distinct().Count() != command.Lines.Count ||
             command.Lines.Any(x => x.TransferLineId == Guid.Empty || x.Quantity < 0 || decimal.Round(x.Quantity, 6) != x.Quantity)))
            return InventoryPostingResult.Failure("Request ID, version dan quantity penerimaan maksimum enam desimal wajib valid.");
        var transfer = await db.InventoryTransfers.SingleOrDefaultAsync(x => x.Id == command.TransferId, cancellationToken);
        if (transfer is null) return InventoryPostingResult.Failure("Inventory Transfer tidak ditemukan.");
        var warehouses = await db.Warehouses.AsNoTracking().Where(x => x.IsActive &&
            (x.Id == transfer.SourceWarehouseId || x.Id == transfer.DestinationWarehouseId)).ToListAsync(cancellationToken);
        if (warehouses.Count != 2) return InventoryPostingResult.Failure("Warehouse asal dan tujuan aktif dalam scope Post diperlukan.");
        foreach (var warehouse in warehouses)
            if (!await TransferWarehouseAllowedAsync(principal, warehouse.BranchId, warehouse.Id, cancellationToken))
                return InventoryPostingResult.Failure("Warehouse transfer berada di luar scope Post Anda.");
        var owner = principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId)
            ? principal.FindFirstValue(IntegrationClaimTypes.ApiClientId) : principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var ownerType = principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) ? IntegrationOwnerTypes.ApiClient : IntegrationOwnerTypes.User;
        if (owner is null) return InventoryPostingResult.Failure("Identitas pelaku diperlukan.");
        var key = "inventory-transfer-receive:" + command.RequestId.ToString("N");
        var payload = new { command.TransferId, command.BaseVersion, Lines = command.Lines?.OrderBy(x => x.TransferLineId)
            .Select(x => new { x.TransferLineId, Quantity = x.Quantity.ToString("G29", CultureInfo.InvariantCulture) }).ToArray() };
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))));
        var replay = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == ownerType && x.OwnerId == owner && x.Key == key, cancellationToken);
        if (replay is not null) return replay.RequestHash == hash
            ? JsonSerializer.Deserialize<InventoryPostingResult>(replay.ResponseBodyJson!) ?? InventoryPostingResult.Failure("Hasil request sebelumnya tidak tersedia.")
            : InventoryPostingResult.Failure("Idempotency key sudah dipakai untuk payload berbeda.");
        if (transfer.Version != command.BaseVersion) return VersionConflict(transfer);
        if (transfer.Status is not InventoryTransferStatuses.InTransit and not InventoryTransferStatuses.PartiallyReceived)
            return InventoryPostingResult.Failure("Hanya Inventory Transfer InTransit atau PartiallyReceived yang dapat diterima.");
        var lines = await db.InventoryTransferLines.Where(x => x.InventoryTransferId == transfer.Id).OrderBy(x => x.LineNumber).ToListAsync(cancellationToken);
        if (lines.Count is < 1 or > 100 || lines.Select(x => x.ProductId).Distinct().Count() != lines.Count ||
            command.Lines?.Any(x => lines.All(line => line.Id != x.TransferLineId)) == true)
            return InventoryPostingResult.Failure("Line transfer tidak valid atau tidak sesuai dokumen.");
        var products = lines.Select(x => x.ProductId).ToArray();
        var movements = await db.StockLedgerEntries.AsNoTracking().Where(x => x.SourceType == "InventoryTransfer" &&
            x.SourceNumber == transfer.Number && products.Contains(x.ProductId) && x.Status == "Posted").ToListAsync(cancellationToken);
        var balances = await db.StockBalances.Where(x => products.Contains(x.ProductId) && x.WarehouseId == transfer.DestinationWarehouseId)
            .ToDictionaryAsync(x => x.ProductId, cancellationToken);
        var requested = command.Lines?.ToDictionary(x => x.TransferLineId, x => x.Quantity);
        var plans = new List<(InventoryTransferLine Line, StockBalance Balance, decimal Quantity, decimal UnitCost)>();
        var errors = new List<string>();
        foreach (var line in lines)
        {
            var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == line.ProductId && x.IsActive && x.IsInventoryItem, cancellationToken);
            var ship = movements.SingleOrDefault(x => x.IdempotencyKey == $"inventory-transfer:ship:{transfer.Id:N}:{line.Id:N}" &&
                x.MovementType == "TransferShip" && x.WarehouseId == transfer.SourceWarehouseId && x.ProductId == line.ProductId);
            var receipts = movements.Where(x => x.ProductId == line.ProductId && x.MovementType == "TransferReceive" && x.WarehouseId == transfer.DestinationWarehouseId).ToArray();
            var remaining = line.ShippedQuantity - line.ReceivedQuantity;
            var quantity = requested is null ? remaining : requested.GetValueOrDefault(line.Id);
            // Header quantities are not shipment evidence. Legacy fixtures must
            // be reconciled explicitly, never converted into free stock.
            if (product is null || product.TrackingType is "Serial" or "Lot" || ship is null || ship.Quantity != -line.ShippedQuantity ||
                ship.Quantity >= 0 || ship.UnitCost < 0 || line.ShippedQuantity > line.RequestedQuantity || line.ReceivedQuantity < 0 || remaining < 0 ||
                receipts.Sum(x => x.Quantity) != line.ReceivedQuantity || receipts.Any(x => x.Quantity <= 0 || x.UnitCost != ship.UnitCost))
            {
                errors.Add($"Line {line.LineNumber}: bukti pengiriman, biaya atau rincian lot/serial belum sesuai; jalankan rekonsiliasi sebelum penerimaan.");
                continue;
            }
            if (quantity < 0 || quantity > remaining)
            {
                errors.Add($"Line {line.LineNumber}: quantity penerimaan melebihi sisa pengiriman.");
                continue;
            }
            if (quantity == 0) continue;
            if (!balances.TryGetValue(line.ProductId, out var balance) || balance.InTransitQuantity < quantity)
            {
                errors.Add($"Line {line.LineNumber}: saldo in-transit tujuan tidak mencukupi; muat ulang dan rekonsiliasi.");
                continue;
            }
            plans.Add((line, balance, quantity, ship.UnitCost));
        }
        if (errors.Count > 0) return InventoryPostingResult.Failure(errors);
        if (plans.Count == 0) return InventoryPostingResult.Failure("Isi quantity penerimaan lebih dari nol untuk setidaknya satu line.");
        var receiptDate = await BusinessDateClock.CompanyTodayAsync(db, cancellationToken);
        if (receiptDate < transfer.TransferDate) return InventoryPostingResult.Failure("Receipt date cannot precede the shipment date.");
        var before = new { Transfer = Snapshot(transfer), Lines = lines.Select(Snapshot).ToArray(), Balances = plans.Select(x => Snapshot(x.Balance)).ToArray() };
        var now = DateTime.UtcNow;
        foreach (var plan in plans)
        {
            plan.Balance.InTransitQuantity -= plan.Quantity;
            plan.Balance.OnHandQuantity += plan.Quantity;
            plan.Balance.UpdatedAt = now; plan.Balance.Version++;
            plan.Line.ReceivedQuantity += plan.Quantity;
            db.StockLedgerEntries.Add(new StockLedgerEntry { ProductId = plan.Line.ProductId, WarehouseId = transfer.DestinationWarehouseId,
                MovementType = "TransferReceive", SourceType = "InventoryTransfer", SourceNumber = transfer.Number,
                Quantity = plan.Quantity, UnitCost = plan.UnitCost, PostedAt = receiptDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                IdempotencyKey = $"transfer-receive:{command.RequestId:N}:{plan.Line.Id:N}" });
        }
        transfer.Status = lines.All(x => x.ReceivedQuantity == x.ShippedQuantity) ? InventoryTransferStatuses.Received : InventoryTransferStatuses.PartiallyReceived;
        transfer.Version++;
        var result = InventoryPostingResult.Success(transfer.Id, transfer.Number, transfer.Version);
        db.IdempotencyKeys.Add(new IdempotencyKey { OwnerType = ownerType, OwnerId = owner, Key = key, Method = "POST",
            RequestPath = "/inventory/transfer/receive", RequestHash = hash, Resource = PermissionResources.Inventory, EntityId = transfer.Id.ToString(),
            Status = IdempotencyKeyStatuses.Completed, ResponseStatusCode = 200, ResponseBodyJson = JsonSerializer.Serialize(result),
            CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddDays(30) });
        await audit.WriteAsync(principal, "RECEIVE", PermissionResources.Inventory, transfer.Id.ToString(),
            $"receive Inventory Transfer {transfer.Number}.", before,
            new { Transfer = Snapshot(transfer), Lines = lines.Select(Snapshot).ToArray(), Balances = plans.Select(x => Snapshot(x.Balance)).ToArray(), command.RequestId },
            cancellationToken: cancellationToken);
        return result;
    }

    private async Task<bool> TransferFieldsAllowedAsync(ClaimsPrincipal principal, bool editQuantity, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Inventory, token))
            return !principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) &&
                Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
                await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(principal, PermissionResources.Inventory, cancellationToken: token);
        return new[] { "warehouseId", "productId", "quantity" }.All(key => policy.Rules.TryGetValue(key, out var rule) &&
            rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked) && (!editQuantity || key != "quantity" || !rule.IsReadOnly));
    }

    private async Task<bool> TransferWarehouseAllowedAsync(ClaimsPrincipal principal, Guid branch, Guid warehouse, CancellationToken token)
        => await InventoryWarehouseScope.AllowsAsync(db, principal, PermissionActions.Post, branch, warehouse, token);
}
