using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed class StockUnitSwapGuidanceService(ApplicationDbContext db, IPermissionChecker permissions)
{
    public async Task<bool> CanReadAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, "INVENTORY", "VIEW")) return false;
        return await VisibleAsync(user, "INVENTORY", ["productId", "warehouseId", "quantity", "lotSerial"], token);
    }

    public async Task<bool> AllowsAsync(ClaimsPrincipal user, StockLotSerial unit, string direction, CancellationToken token = default)
    {
        if (!await CanReadAsync(user, token) || !await permissions.HasPermissionAsync(user, "INVENTORY", "POST")) return false;
        var resource = direction == "Sales" ? "SALES_INVOICE" : "PURCHASING";
        if (!await permissions.HasPermissionAsync(user, resource, "VIEW") || !await permissions.HasPermissionAsync(user, resource, "POST") ||
            !await VisibleAsync(user, resource, ["number"], token)) return false;
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == unit.WarehouseId && x.IsActive, token);
        if (warehouse is null) return false;
        foreach (var action in new[] { "VIEW", "POST" })
        {
            if (!await InventoryWarehouseScope.AllowsAsync(db, user, action, warehouse.BranchId, warehouse.Id, token) ||
                !await RecordScopeGuard.AllowsAsync(db, user, resource, action, warehouse.BranchId, token: token)) return false;
        }
        if (!user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId)) return true;
        // An administrator used as an API audit actor cannot widen the API role.
        return db.ScopeApiRoleId.HasValue && await db.UserRoleScopePolicies.AnyAsync(policy => policy.UserId == db.ScopeUserId &&
            policy.RoleId == db.ScopeApiRoleId && policy.DimensionType == "BRANCH" && (policy.ScopeMode == "ALL" ||
            policy.ScopeMode == "SELECTED" && db.UserRoleScopeValues.Any(value => value.ScopePolicyId == policy.Id && value.ScopeId == warehouse.BranchId)), token);
    }

    public async Task<IReadOnlyList<StockUnitSwapExample>> ExamplesAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await CanReadAsync(user, token)) return [];
        using var scope = new RecordCommandScope(db, "INVENTORY", "POST");
        var units = await db.StockLotSerials.AsNoTracking().Where(x => x.TrackingType == "Serial" &&
            (x.Quantity == 1 && (x.Status == "Available" || x.Status == "Blocked") || x.Quantity == 0 && x.Status == "Sold") &&
            !db.InventoryReservations.Where(InventoryReservationRules.Open).Any(r => r.StockLotSerialId == x.Id))
            .OrderByDescending(x => x.ReceivedAt).ThenBy(x => x.Id).Take(200).ToListAsync(token);
        var result = new List<StockUnitSwapExample>();
        var access = new Dictionary<(Guid Warehouse, string Direction), bool>();
        var warehouseIds = units.Select(x => x.WarehouseId).Distinct().ToArray();
        var branches = await db.Warehouses.AsNoTracking().Where(x => warehouseIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.BranchId, token);
        var balances = await db.StockBalances.AsNoTracking().Where(x => warehouseIds.Contains(x.WarehouseId)).ToListAsync(token);
        foreach (var unit in units)
        {
            var direction = unit.Status == "Sold" ? "Sales" : "Purchase";
            var key = (unit.WarehouseId, direction);
            if (!access.TryGetValue(key, out var allowed)) access[key] = allowed = await AllowsAsync(user, unit, direction, token);
            if (!allowed || !branches.TryGetValue(unit.WarehouseId, out var branch)) continue;
            var balance = balances.SingleOrDefault(x => x.ProductId == unit.ProductId && x.WarehouseId == unit.WarehouseId);
            if (balance is null || balance.AvailableQuantity + (unit.Status == "Blocked" ? 1 : 0) < 1) continue;
            if (direction == "Sales")
            {
                var replacement = await db.StockLotSerials.AsNoTracking().AnyAsync(x => x.Id != unit.Id && x.ProductId == unit.ProductId &&
                    x.WarehouseId == unit.WarehouseId && x.Quantity == 1 && x.Status == "Available" &&
                    (!x.ConditionId.HasValue || db.DistributionReferences.Any(c => c.Id == x.ConditionId && c.IsActive && c.CanSell)) &&
                    !db.InventoryReservations.Where(InventoryReservationRules.Open).Any(r => r.StockLotSerialId == x.Id), token);
                if (!replacement) continue;
                var rows = await (from sale in db.StockUnitSales.AsNoTracking() join line in db.SalesInvoiceLines on sale.SalesInvoiceLineId equals line.Id
                    join head in db.SalesInvoices on line.SalesInvoiceId equals head.Id
                    where sale.StockLotSerialId == unit.Id && !sale.IsReturned && head.BranchId == branch && (head.Status == "Approved" || head.Status == "Posted")
                    select new StockUnitSwapExample(unit.Id, unit.Number, direction, head.Id, head.Number, head.InvoiceDate, line.Id)).ToListAsync(token);
                result.AddRange(rows);
            }
            else
            {
                var rows = await (from e in db.StockUnitEvents.AsNoTracking() join line in db.SupplierInvoiceLines on e.SourceLineId equals line.Id
                    join head in db.SupplierInvoices on line.SupplierInvoiceId equals head.Id
                    where e.StockLotSerialId == unit.Id && e.SourceType == "SupplierInvoice" && e.EventType == "Invoice" &&
                        head.BranchId == branch && (head.Status == "Approved" || head.Status == "Posted")
                    select new StockUnitSwapExample(unit.Id, unit.Number, direction, head.Id, head.Number, head.InvoiceDate, line.Id)).Distinct().ToListAsync(token);
                result.AddRange(rows);
            }
            if (result.Count >= 20) break;
        }
        return result.Take(20).ToArray();
    }

    private async Task<bool> VisibleAsync(ClaimsPrincipal user, string resource, string[] keys, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token))
            return !user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
                await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        return keys.All(key => policy.Rules.TryGetValue(key, out var rule) && rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked));
    }
}
