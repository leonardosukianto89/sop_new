using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed partial class InventoryPostingService
{
    public async Task<InventoryPostingResult> CreateDraftAsync(CreateInventoryDraftCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create)) return InventoryPostingResult.Failure("Permission Create Inventory diperlukan.");
        using var entry = db.BeginTransactionEntry();
        using var scope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.Create);
        var type = command.Type.Trim().ToLowerInvariant();
        if (type is not "transfer" and not "adjustment" and not "stock-count" || command.RequestId == Guid.Empty ||
            command.DocumentDate == default || command.Note?.Length > 1000 || command.Lines.Count is < 1 or > 100 ||
            command.Lines.Any(x => x.Quantity < 0 || x.UnitCost < 0 || decimal.Round(x.Quantity, 6) != x.Quantity || decimal.Round(x.UnitCost, 6) != x.UnitCost || type == "transfer" && x.Quantity == 0) ||
            command.Lines.Select(x => new { x.ProductId, x.StockLotSerialId }).Distinct().Count() != command.Lines.Count ||
            type == "transfer" && command.Lines.Any(x => x.StockLotSerialId.HasValue))
            return InventoryPostingResult.Failure("Header dan line Draft wajib valid; pilih product berbeda, quantity dan biaya tidak negatif, maksimum enam desimal.");
        if (command.Lines.Any(x => x.StockLotSerialId.HasValue) && !await CountUnitFieldsAllowedAsync(principal, cancellationToken))
            return InventoryPostingResult.Failure("Inventory lot/serial field access is required to select an actual unit.");
        var warehouseIds = type == "transfer" ? new[] { command.WarehouseId, command.DestinationWarehouseId ?? Guid.Empty } : new[] { command.WarehouseId };
        if (warehouseIds.Distinct().Count() != warehouseIds.Length) return InventoryPostingResult.Failure("Warehouse transfer harus berbeda.");
        var warehouses = await db.Warehouses.AsNoTracking().Where(x => warehouseIds.Contains(x.Id) && x.IsActive).ToListAsync(cancellationToken);
        if (warehouses.Count != warehouseIds.Length) return InventoryPostingResult.Failure("Warehouse aktif wajib dipilih.");
        if (type == "transfer")
        {
            var branchIds = warehouses.Select(x => x.BranchId).Distinct().ToArray();
            var companyCount = await db.Branches.IgnoreQueryFilters().Where(x => branchIds.Contains(x.Id))
                .Select(x => x.CompanyId).Distinct().CountAsync(cancellationToken);
            if (companyCount != 1)
                return InventoryPostingResult.Failure("Gudang asal dan tujuan transfer harus berada dalam company yang sama.");
        }
        foreach (var warehouse in warehouses)
            if (!await InventoryWarehouseScope.AllowsAsync(db, principal, PermissionActions.Create, warehouse.BranchId, warehouse.Id, cancellationToken))
                return InventoryPostingResult.Failure("Warehouse berada di luar scope Create Anda.");
        var owner = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var key = "inventory-draft:" + command.RequestId.ToString("N");
        var payload = JsonSerializer.Serialize(new { Type = type, command.WarehouseId, command.DestinationWarehouseId,
            command.ReasonId, command.DocumentDate, Note = Clean(command.Note), command.CountType, command.FreezePolicy,
            command.IsBlindCount, Lines = command.Lines.Select(x => new { x.ProductId, Quantity = x.Quantity.ToString("G29", CultureInfo.InvariantCulture), UnitCost = x.UnitCost.ToString("G29", CultureInfo.InvariantCulture) }) });
        // Preserve replay hashes of older untracked drafts while binding selected
        // units into every new tracked request.
        var unitPayload = command.Lines.Any(x => x.StockLotSerialId.HasValue) ? JsonSerializer.Serialize(command.Lines.Select(x => x.StockLotSerialId)) : "";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload + unitPayload)));
        var replay = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerType == IntegrationOwnerTypes.User && x.OwnerId == owner && x.Key == key, cancellationToken);
        if (replay is not null) return replay.RequestHash != hash ? InventoryPostingResult.Failure("Idempotency key sudah dipakai untuk payload berbeda.") :
            JsonSerializer.Deserialize<InventoryPostingResult>(replay.ResponseBodyJson!) ?? InventoryPostingResult.Failure("Hasil request sebelumnya tidak tersedia.");
        var ids = command.Lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id) && x.IsActive && x.IsInventoryItem).ToDictionaryAsync(x => x.Id, cancellationToken);
        if (products.Count != ids.Length) return InventoryPostingResult.Failure("Product inventory aktif wajib dipilih untuk setiap line.");
        var unitIds = command.Lines.Where(x => x.StockLotSerialId.HasValue).Select(x => x.StockLotSerialId!.Value).ToArray();
        var units = await db.StockLotSerials.AsNoTracking().Where(x => unitIds.Contains(x.Id) && x.WarehouseId == command.WarehouseId).ToDictionaryAsync(x => x.Id, cancellationToken);
        foreach (var line in command.Lines)
        {
            var product = products[line.ProductId];
            if (type != "transfer" && (product.TrackingType is "Serial" or "Lot") && !line.StockLotSerialId.HasValue)
                return InventoryPostingResult.Failure("Select the actual serial or lot for each tracked count/adjustment line.");
            if (line.StockLotSerialId.HasValue && (!units.TryGetValue(line.StockLotSerialId.Value, out var unit) || unit.ProductId != line.ProductId ||
                unit.TrackingType != product.TrackingType || product.TrackingType is not "Serial" and not "Lot" || product.TrackingType == "Serial" && line.Quantity is not 0 and not 1))
                return InventoryPostingResult.Failure("The selected serial/lot must belong to this product and warehouse. Serial quantities are zero or one.");
        }
        var reason = type == "adjustment" ? await db.InventoryAdjustmentReasons.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.ReasonId && x.IsActive, cancellationToken) : null;
        if (type == "adjustment" && reason is null) return InventoryPostingResult.Failure("Adjustment reason aktif wajib dipilih.");
        if (type == "stock-count" && (command.CountType is not "Full" and not "Cycle" and not "Spot" || command.FreezePolicy is not "Snapshot" and not "HardFreeze"))
            return InventoryPostingResult.Failure("Count type atau freeze policy tidak valid.");
        var balances = await db.StockBalances.AsNoTracking().Where(x => x.WarehouseId == command.WarehouseId && ids.Contains(x.ProductId)).ToDictionaryAsync(x => x.ProductId, x => x.OnHandQuantity, cancellationToken);
        var numbering = new TransactionNumberService(db);
        Guid id; string number;
        if (type == "transfer")
        {
            number = await numbering.NextAsync("INVENTORY_TRANSFER", "TR", 5);
            var header = new InventoryTransfer { Number = number, SourceWarehouseId = command.WarehouseId, DestinationWarehouseId = command.DestinationWarehouseId!.Value,
                TransferDate = command.DocumentDate, Note = Clean(command.Note), Status = "Draft" };
            id = header.Id; db.InventoryTransfers.Add(header);
            db.InventoryTransferLines.AddRange(command.Lines.Select((x, i) => new InventoryTransferLine { InventoryTransferId = id, LineNumber = i + 1,
                ProductId = x.ProductId, Uom = products[x.ProductId].DefaultUom, RequestedQuantity = x.Quantity }));
        }
        else if (type == "adjustment")
        {
            number = await numbering.NextAsync("INVENTORY_ADJUSTMENT", "ADJ", 5);
            var header = new InventoryAdjustment { Number = number, WarehouseId = command.WarehouseId, ReasonId = reason!.Id,
                AdjustmentDate = command.DocumentDate, AdjustmentType = reason.AllowedType, Note = Clean(command.Note), Status = "Draft" };
            id = header.Id; db.InventoryAdjustments.Add(header);
            db.InventoryAdjustmentLines.AddRange(command.Lines.Select((x, i) => new InventoryAdjustmentLine { InventoryAdjustmentId = id, LineNumber = i + 1,
                ProductId = x.ProductId, StockLotSerialId = x.StockLotSerialId, SystemQuantity = x.StockLotSerialId.HasValue ? units[x.StockLotSerialId.Value].Quantity : balances.GetValueOrDefault(x.ProductId),
                AdjustedQuantity = x.Quantity, UnitCost = x.StockLotSerialId.HasValue ? units[x.StockLotSerialId.Value].UnitCost : x.UnitCost }));
        }
        else
        {
            number = await numbering.NextAsync("STOCK_COUNT", "SC", 5);
            var header = new InventoryStockCount { Number = number, WarehouseId = command.WarehouseId, CountDate = command.DocumentDate,
                CountType = command.CountType, FreezePolicy = command.FreezePolicy, IsBlindCount = command.IsBlindCount, Status = "Draft" };
            id = header.Id; db.InventoryStockCounts.Add(header);
            db.InventoryStockCountLines.AddRange(command.Lines.Select((x, i) => new InventoryStockCountLine { InventoryStockCountId = id, LineNumber = i + 1,
                ProductId = x.ProductId, StockLotSerialId = x.StockLotSerialId, SystemQuantity = x.StockLotSerialId.HasValue ? units[x.StockLotSerialId.Value].Quantity : balances.GetValueOrDefault(x.ProductId), CountedQuantity = x.Quantity }));
        }
        var result = InventoryPostingResult.Success(id, number, 1); var now = DateTime.UtcNow;
        db.IdempotencyKeys.Add(new IdempotencyKey { OwnerType = IntegrationOwnerTypes.User, OwnerId = owner, Key = key,
            Method = "POST", RequestPath = "/inventory/draft/" + type, RequestHash = hash, Resource = PermissionResources.Inventory, EntityId = id.ToString(),
            Status = IdempotencyKeyStatuses.Completed, ResponseStatusCode = 200, ResponseBodyJson = JsonSerializer.Serialize(result), CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddDays(30) });
        await audit.WriteAsync(principal, "CREATE", PermissionResources.Inventory, id.ToString(), $"membuat {type} Draft {number} dengan {command.Lines.Count} line.",
            after: new { Type = type, Id = id, Number = number, Status = "Draft", command.WarehouseId, command.DestinationWarehouseId, command.DocumentDate, command.Lines }, cancellationToken: cancellationToken);
        return result;
    }

    private async Task<bool> CountUnitFieldsAllowedAsync(ClaimsPrincipal principal, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Inventory, token))
            return !principal.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) &&
                Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
                await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(principal, PermissionResources.Inventory, cancellationToken: token);
        return policy.Rules.TryGetValue("lotSerial", out var rule) && rule.FormVisible && !rule.IsReadOnly && (!rule.IsSensitive || rule.CanViewUnmasked);
    }
}
