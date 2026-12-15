using System.Data;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed class InventoryReconciliationService(ApplicationDbContext db, IPermissionChecker permissions) : IInventoryReconciliationService
{
    public const int PageSize = 40;
    // Reservation ledger rows describe commitments; they do not move physical stock.
    public static readonly string[] NonPhysicalMovements = ["Reservation", "ReservationRelease", "ReservationReleased", "ReservationExpired"];

    public async Task<InventoryReconciliationPage> ReadAsync(ClaimsPrincipal user, int pageNumber = 1, Guid? productId = null,
        Guid? warehouseId = null, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Inventory, PermissionActions.View)) throw new UnauthorizedAccessException();
        using var scope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.View);
        if (!await CanReadQuantitiesAsync(user, token)) throw new UnauthorizedAccessException("Inventory quantities or unit details are hidden or masked for this account.");
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        var result = await ReadCoreAsync(user, pageNumber, productId, warehouseId, token);
        if (transaction is not null) await transaction.CommitAsync(token);
        return result;
    }

    private async Task<bool> CanReadQuantitiesAsync(ClaimsPrincipal user, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Inventory, token))
            return !user.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) &&
                Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
                await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Inventory, cancellationToken: token);
        return new[] { "warehouseId", "productId", "quantity", "lotSerial" }.All(key => policy.Rules.TryGetValue(key, out var rule) &&
            rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked));
    }

    private async Task<InventoryReconciliationPage> ReadCoreAsync(ClaimsPrincipal user, int pageNumber, Guid? productId, Guid? warehouseId, CancellationToken token)
    {
        // Set operations can combine query-filter expansions with internal
        // IgnoreQueryFilters calls. Establish the inventory warehouse boundary
        // explicitly before counting or paging, then read only exact allowed
        // pairs. No entity key may escape through another arm of the union.
        var api = user.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId);
        var actor = db.ScopeUserId;var clientRole = db.ScopeApiRoleId;
        var builtin = db.ScopeUserIsBuiltin && !api;
        var allowedWarehouses = db.Warehouses.IgnoreQueryFilters().Where(warehouse =>
            (!db.ActiveBranchId.HasValue || warehouse.BranchId == db.ActiveBranchId) &&
            (!db.ActiveCompanyId.HasValue || db.Branches.IgnoreQueryFilters().Any(branch => branch.Id == warehouse.BranchId && branch.CompanyId == db.ActiveCompanyId)) &&
            actor != Guid.Empty && (builtin || db.Roles.Any(role => !role.IsDeleted &&
                (api ? clientRole.HasValue && role.Id == clientRole : db.UserRoles.Any(assignment => assignment.UserId == actor && assignment.RoleId == role.Id)) &&
                db.RolePermissions.Any(grant => grant.RoleId == role.Id && grant.Resource == PermissionResources.Inventory && grant.Action == "VIEW" && grant.IsAllowed) &&
                db.UserRoleScopePolicies.Any(policy => policy.UserId == actor && policy.RoleId == role.Id && policy.DimensionType == "BRANCH" &&
                    (policy.ScopeMode == "ALL" || policy.ScopeMode == "SELECTED" && db.UserRoleScopeValues.Any(value => value.ScopePolicyId == policy.Id && value.ScopeId == warehouse.BranchId))) &&
                db.UserRoleScopePolicies.Any(policy => policy.UserId == actor && policy.RoleId == role.Id && policy.DimensionType == "WAREHOUSE" &&
                    (policy.ScopeMode == "ALL" || policy.ScopeMode == "SELECTED" && db.UserRoleScopeValues.Any(value => value.ScopePolicyId == policy.Id && value.ScopeId == warehouse.Id))))))
            .Select(x => x.Id);
        var query = db.StockBalances.IgnoreQueryFilters().AsNoTracking().Select(x => new { x.ProductId, x.WarehouseId })
            .Union(db.StockLotSerials.IgnoreQueryFilters().AsNoTracking().Select(x => new { x.ProductId, x.WarehouseId }))
            .Union(db.StockLedgerEntries.IgnoreQueryFilters().AsNoTracking().Where(x => x.Status == "Posted").Select(x => new { x.ProductId, x.WarehouseId }))
            .Union(db.InventoryCostLayers.AsNoTracking().Select(x => new { x.ProductId, x.WarehouseId }))
            .Where(key => allowedWarehouses.Contains(key.WarehouseId));
        if (productId.HasValue) query = query.Where(x => x.ProductId == productId);
        if (warehouseId.HasValue) query = query.Where(x => x.WarehouseId == warehouseId);
        var total = await query.CountAsync(token);pageNumber = Math.Clamp(pageNumber, 1, Math.Max(1, (total + PageSize - 1) / PageSize));
        var keys = (await query.OrderBy(x => x.WarehouseId).ThenBy(x => x.ProductId).Skip((pageNumber - 1) * PageSize).Take(PageSize).ToListAsync(token))
            .Select(x => new Pair(x.ProductId, x.WarehouseId)).ToArray();
        if (keys.Length == 0) return new(pageNumber, PageSize, total, DateTime.UtcNow, []);
        var balances = await Match(db.StockBalances.IgnoreQueryFilters().AsNoTracking(), keys).ToDictionaryAsync(x => new Pair(x.ProductId, x.WarehouseId), token);
        var physical = await Match(db.StockLedgerEntries.IgnoreQueryFilters().AsNoTracking(), keys).Where(x => x.Status == "Posted" && !NonPhysicalMovements.Contains(x.MovementType))
            .GroupBy(x => new { x.ProductId, x.WarehouseId }).Select(x => new { x.Key.ProductId, x.Key.WarehouseId, Quantity = x.Sum(m => m.Quantity) }).ToListAsync(token);
        var reservations = await Match(db.StockLedgerEntries.IgnoreQueryFilters().AsNoTracking(), keys).Where(x => x.Status == "Posted" && NonPhysicalMovements.Contains(x.MovementType))
            .GroupBy(x => new { x.ProductId, x.WarehouseId }).Select(x => new { x.Key.ProductId, x.Key.WarehouseId, Quantity = x.Sum(m => m.Quantity) }).ToListAsync(token);
        var units = await Match(db.StockLotSerials.IgnoreQueryFilters().AsNoTracking(), keys).GroupBy(x => new { x.ProductId, x.WarehouseId, x.TrackingType })
            .Select(x => new { x.Key.ProductId, x.Key.WarehouseId, x.Key.TrackingType, Quantity = x.Sum(u => u.Quantity) }).ToListAsync(token);
        var layers = await Match(db.InventoryCostLayers.AsNoTracking(), keys).GroupBy(x => new { x.ProductId, x.WarehouseId })
            .Select(x => new { x.Key.ProductId, x.Key.WarehouseId, Quantity = x.Sum(l => l.RemainingQuantity),
                Unallocated = x.Sum(l => l.StockLotSerialId == null ? l.RemainingQuantity : 0) }).ToListAsync(token);
        var productIds = keys.Select(x => x.ProductId).Distinct().ToArray();
        var warehouseIds = keys.Select(x => x.WarehouseId).Distinct().ToArray();
        // Tracking method is needed to reconcile serial/lot quantities, and is
        // read internally for already authorized inventory keys. Master names
        // and costs are not projected into the diagnostic result.
        var tracking = await db.Products.IgnoreQueryFilters().AsNoTracking().Where(x => productIds.Contains(x.Id))
            .Select(x => new { x.Id, x.TrackingType }).ToDictionaryAsync(x => x.Id, x => x.TrackingType, token);
        var productCodes = new Dictionary<Guid, string>();var warehouseCodes = new Dictionary<Guid, string>();
        if (await permissions.HasPermissionAsync(user, PermissionResources.Product, PermissionActions.View))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Product, cancellationToken: token);
            var values = await db.Products.AsNoTracking().Where(x => productIds.Contains(x.Id)).Select(x => new { x.Id, x.Code }).ToListAsync(token);
            productCodes = values.ToDictionary(x => x.Id, x => policy.ProtectTable("code", x.Code) ?? "Restricted product");
        }
        if (await permissions.HasPermissionAsync(user, PermissionResources.Warehouse, PermissionActions.View))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Warehouse, cancellationToken: token);
            var values = await db.Warehouses.AsNoTracking().Where(x => warehouseIds.Contains(x.Id)).Select(x => new { x.Id, x.Code }).ToListAsync(token);
            warehouseCodes = values.ToDictionary(x => x.Id, x => policy.ProtectTable("code", x.Code) ?? "Restricted warehouse");
        }
        // Permission lookups can refresh workspace state; restore the inventory
        // command resource before reading scoped shipment evidence.
        using var shipmentScope = new RecordCommandScope(db, PermissionResources.Inventory, PermissionActions.View);
        var transit = await (from line in db.InventoryTransferLines.AsNoTracking() join header in db.InventoryTransfers.AsNoTracking() on line.InventoryTransferId equals header.Id
            where productIds.Contains(line.ProductId) && warehouseIds.Contains(header.DestinationWarehouseId) && header.Status != "Cancelled" &&
                line.ShippedQuantity > line.ReceivedQuantity && db.StockLedgerEntries.Any(m => m.SourceType == "InventoryTransfer" &&
                    m.SourceNumber == header.Number && m.ProductId == line.ProductId && m.WarehouseId == header.SourceWarehouseId && m.Status == "Posted" && m.MovementType == "TransferShip" && m.Quantity < 0)
            group line by new { line.ProductId, WarehouseId = header.DestinationWarehouseId } into items
            select new { items.Key.ProductId, items.Key.WarehouseId, Quantity = items.Sum(x => x.ShippedQuantity - x.ReceivedQuantity) }).ToListAsync(token);
        var result = new List<InventoryReconciliationRow>();
        foreach (var key in keys)
        {
            var balance = balances.GetValueOrDefault(key);var onHand = balance?.OnHandQuantity ?? 0;
            var physicalQuantity = physical.Where(x => x.ProductId == key.ProductId && x.WarehouseId == key.WarehouseId).Sum(x => x.Quantity);
            var nonPhysical = reservations.Where(x => x.ProductId == key.ProductId && x.WarehouseId == key.WarehouseId).Sum(x => x.Quantity);
            var method = tracking.GetValueOrDefault(key.ProductId, "Unknown");
            decimal? tracked = method is "Serial" or "Lot" ? units.Where(x => x.ProductId == key.ProductId && x.WarehouseId == key.WarehouseId && x.TrackingType == method).Sum(x => x.Quantity) : null;
            var layer = layers.SingleOrDefault(x => x.ProductId == key.ProductId && x.WarehouseId == key.WarehouseId);
            var backedTransit = transit.Where(x => x.ProductId == key.ProductId && x.WarehouseId == key.WarehouseId).Sum(x => x.Quantity);
            var issues = new List<string>();
            if (balance is null && (physicalQuantity != 0 || (tracked ?? 0) != 0 || (layer?.Quantity ?? 0) != 0)) issues.Add("Inventory balance is missing for existing unit, movement or valuation records.");
            if (onHand != physicalQuantity) issues.Add("Physical ledger does not reconcile to on-hand quantity. Review opening or correction movements.");
            if (tracked.HasValue && onHand != tracked) issues.Add("Lot/serial quantities do not cover the on-hand balance.");
            if (method == "Unknown") issues.Add("The inventory product is unavailable.");
            if (onHand != (layer?.Quantity ?? 0)) issues.Add("Remaining cost-layer quantity does not reconcile to on-hand quantity.");
            if (method is "Serial" or "Lot" && (layer?.Unallocated ?? 0) != 0) issues.Add("Tracked stock still has cost layers without a lot/serial allocation.");
            if ((balance?.InTransitQuantity ?? 0) != backedTransit) issues.Add("In-transit quantity is not backed by matching shipment and receipt evidence in the permitted scope.");
            result.Add(new(key.ProductId, key.WarehouseId, productCodes.GetValueOrDefault(key.ProductId, "Restricted product"),
                warehouseCodes.GetValueOrDefault(key.WarehouseId, "Restricted warehouse"), method, onHand, physicalQuantity, nonPhysical, tracked,
                layer?.Quantity ?? 0, layer?.Unallocated ?? 0, balance?.InTransitQuantity ?? 0, backedTransit, balance is not null, issues));
        }
        return new(pageNumber, PageSize, total, DateTime.UtcNow, result);
    }

    private sealed record Pair(Guid ProductId, Guid WarehouseId);
    private static IQueryable<T> Match<T>(IQueryable<T> query, IReadOnlyList<Pair> pairs) where T : class
    {
        var entity = Expression.Parameter(typeof(T), "entity");Expression condition = Expression.Constant(false);
        foreach (var pair in pairs)
        {
            var product = Expression.Equal(Expression.Property(entity, "ProductId"), Expression.Constant(pair.ProductId));
            var warehouse = Expression.Equal(Expression.Property(entity, "WarehouseId"), Expression.Constant(pair.WarehouseId));
            condition = Expression.OrElse(condition, Expression.AndAlso(product, warehouse));
        }
        return query.Where(Expression.Lambda<Func<T, bool>>(condition, entity));
    }
}
