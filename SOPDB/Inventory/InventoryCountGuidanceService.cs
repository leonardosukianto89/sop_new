using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOPDB.Inventory;

public sealed class InventoryCountGuidanceService(ApplicationDbContext db, IPermissionChecker permissions)
{
    public async Task<bool> CanReadAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await permissions.HasPermissionAsync(user, "INVENTORY", "VIEW")) return false;
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == "INVENTORY", token))
            return !user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) &&
                Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
                await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && x.Status == UserStatuses.Active && !x.IsDeleted, token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, "INVENTORY", cancellationToken: token);
        return new[] { "productId", "warehouseId", "quantity" }.All(key => policy.Rules.TryGetValue(key, out var rule) &&
            rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked));
    }

    public async Task<IReadOnlyList<InventoryCountSource>> SourcesAsync(ClaimsPrincipal user, Guid? balanceId = null, string action = "VIEW", CancellationToken token = default)
    {
        if (!await CanReadAsync(user, token) || !await permissions.HasPermissionAsync(user, "INVENTORY", action)) return [];
        using var scope = new RecordCommandScope(db, "INVENTORY", action);
        var rows = await (from balance in db.StockBalances.AsNoTracking()
            join product in db.Products.AsNoTracking() on balance.ProductId equals product.Id
            join warehouse in db.Warehouses.AsNoTracking() on balance.WarehouseId equals warehouse.Id
            where (!balanceId.HasValue || balance.Id == balanceId) && product.IsActive && product.IsInventoryItem && product.TrackingType == "None" &&
                product.ValuationMethod != "SpecificIdentification" && warehouse.IsActive && balance.OnHandQuantity > 0
            orderby product.Code, warehouse.Code
            select new { balance.Id, balance.ProductId, balance.WarehouseId, balance.OnHandQuantity, warehouse.BranchId, Product = product.Code, Warehouse = warehouse.Code }).Take(100).ToListAsync(token);
        var productCodes = await CodeProtectorAsync(user, "PRODUCT", token);var warehouseCodes = await CodeProtectorAsync(user, "WAREHOUSE", token);
        var result = new List<InventoryCountSource>();
        foreach (var row in rows)
            if (await InventoryWarehouseScope.AllowsAsync(db, user, action, row.BranchId, row.WarehouseId, token))
                result.Add(new(row.Id, row.ProductId, row.WarehouseId, productCodes(row.Product), warehouseCodes(row.Warehouse), row.OnHandQuantity));
        return result;
    }

    public async Task<InventoryCountUnitSource?> UnitSourceAsync(ClaimsPrincipal user, Guid id, CancellationToken token = default)
    {
        if (!await CanReadAsync(user, token) || !await permissions.HasPermissionAsync(user, "INVENTORY", "CREATE")) return null;
        var fields = await new FieldAccessService(db).GetPolicyAsync(user, "INVENTORY", cancellationToken: token);
        var builtin = !user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) && Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) &&
            await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token) &&
            !await db.FieldDefinitions.AnyAsync(x => x.Resource == "INVENTORY", token);
        if (!builtin && (!fields.Rules.TryGetValue("lotSerial", out var field) || !field.FormVisible || field.IsReadOnly || field.IsSensitive && !field.CanViewUnmasked)) return null;
        using var scope = new RecordCommandScope(db, "INVENTORY", "CREATE");
        var unit = await db.StockLotSerials.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.TrackingType == "Serial" && (x.Quantity == 0 || x.Quantity == 1) &&
            (x.Status == "Available" || x.Status == "Blocked" || x.Status == "Missing" || x.Status == "AdjustedOut"), token);
        if (unit is null) return null;
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == unit.WarehouseId && x.IsActive, token);
        return warehouse is not null && await InventoryWarehouseScope.AllowsAsync(db, user, "CREATE", warehouse.BranchId, warehouse.Id, token)
            ? new(unit.Id, unit.ProductId, unit.WarehouseId, unit.Quantity) : null;
    }

    public async Task<IReadOnlyList<InventoryCountExample>> ExamplesAsync(ClaimsPrincipal user, CancellationToken token = default)
    {
        if (!await CanReadAsync(user, token)) return [];
        using var scope = new RecordCommandScope(db, "INVENTORY", "VIEW");
        var counts = await (from record in db.InventoryStockCounts.AsNoTracking() join warehouse in db.Warehouses.AsNoTracking() on record.WarehouseId equals warehouse.Id
            where db.InventoryStockCountLines.Any(x => x.InventoryStockCountId == record.Id) &&
                !db.InventoryStockCountLines.Any(x => x.InventoryStockCountId == record.Id && db.Products.IgnoreQueryFilters().Any(p => p.Id == x.ProductId && p.TrackingType != "None"))
            orderby record.CreatedAt descending
            select new { record.Id, record.Number, record.Status, record.WarehouseId, warehouse.BranchId, warehouse.Code }).Take(8).ToListAsync(token);
        var adjustments = await (from record in db.InventoryAdjustments.AsNoTracking() join warehouse in db.Warehouses.AsNoTracking() on record.WarehouseId equals warehouse.Id
            where db.InventoryAdjustmentLines.Any(x => x.InventoryAdjustmentId == record.Id) &&
                !db.InventoryAdjustmentLines.Any(x => x.InventoryAdjustmentId == record.Id && db.Products.IgnoreQueryFilters().Any(p => p.Id == x.ProductId && p.TrackingType != "None"))
            orderby record.CreatedAt descending
            select new { record.Id, record.Number, record.Status, record.WarehouseId, warehouse.BranchId, warehouse.Code }).Take(8).ToListAsync(token);
        var codes = await CodeProtectorAsync(user, "WAREHOUSE", token);var result = new List<InventoryCountExample>();
        foreach (var row in counts)
            if (await InventoryWarehouseScope.AllowsAsync(db, user, "VIEW", row.BranchId, row.WarehouseId, token)) result.Add(new(row.Id, row.Number, "stock-count", row.Status, codes(row.Code)));
        foreach (var row in adjustments)
            if (await InventoryWarehouseScope.AllowsAsync(db, user, "VIEW", row.BranchId, row.WarehouseId, token)) result.Add(new(row.Id, row.Number, "adjustment", row.Status, codes(row.Code)));
        return result;
    }

    public async Task<InventoryCountIssues?> IssuesAsync(ClaimsPrincipal user, string type, Guid id, CancellationToken token = default)
    {
        if (!await CanReadAsync(user, token) || type is not "stock-count" and not "adjustment") return null;
        using var scope = new RecordCommandScope(db, "INVENTORY", "VIEW");
        Guid warehouseId;string direction = "";
        if (type == "stock-count")
        {
            var header = await db.InventoryStockCounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Status == "Draft", token);
            if (header is null) return null;warehouseId = header.WarehouseId;
        }
        else
        {
            var header = await db.InventoryAdjustments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Status != "Posted" && x.Status != "Cancelled", token);
            if (header is null) return null;warehouseId = header.WarehouseId;direction = header.AdjustmentType;
        }
        var warehouse = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == warehouseId, token);
        if (warehouse is null || !await InventoryWarehouseScope.AllowsAsync(db, user, "VIEW", warehouse.BranchId, warehouseId, token)) return null;
        var lines = type == "stock-count"
            ? await db.InventoryStockCountLines.AsNoTracking().Where(x => x.InventoryStockCountId == id).Select(x => new Line(x.ProductId, x.StockLotSerialId, x.SystemQuantity, x.CountedQuantity)).ToListAsync(token)
            : await db.InventoryAdjustmentLines.AsNoTracking().Where(x => x.InventoryAdjustmentId == id).Select(x => new Line(x.ProductId, x.StockLotSerialId, x.SystemQuantity, x.AdjustedQuantity)).ToListAsync(token);
        var products = lines.Select(x => x.Product).Distinct().ToArray();
        var tracked = await db.Products.IgnoreQueryFilters().Where(x => products.Contains(x.Id) && (x.TrackingType == "Serial" || x.TrackingType == "Lot")).Select(x => x.Id).ToArrayAsync(token);
        var balances = await db.StockBalances.AsNoTracking().Where(x => products.Contains(x.ProductId) && x.WarehouseId == warehouseId).ToDictionaryAsync(x => x.ProductId, x => x.OnHandQuantity, token);
        var unitIds = lines.Where(x => x.Unit.HasValue).Select(x => x.Unit!.Value).ToArray();
        var units = await db.StockLotSerials.AsNoTracking().Where(x => unitIds.Contains(x.Id) && x.WarehouseId == warehouseId && products.Contains(x.ProductId)).ToListAsync(token);
        var missing = lines.Any(x => tracked.Contains(x.Product) && (!x.Unit.HasValue || !units.Any(u => u.Id == x.Unit && u.ProductId == x.Product)));
        var stale = lines.Any(x => x.System != (x.Unit.HasValue ? units.SingleOrDefault(u => u.Id == x.Unit && u.ProductId == x.Product)?.Quantity ?? -1 : balances.GetValueOrDefault(x.Product)));
        var wrong = lines.Any(x => SOPMODEL.Entities.Inventory.InventoryAdjustmentTypes.IsQuantityIncrease(direction) && x.Counted < x.System ||
            SOPMODEL.Entities.Inventory.InventoryAdjustmentTypes.IsQuantityDecrease(direction) && x.Counted > x.System);
        return new(stale, missing, wrong);
    }

    private async Task<Func<string, string>> CodeProtectorAsync(ClaimsPrincipal user, string resource, CancellationToken token)
    {
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token) && !user.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) &&
            Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) && await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token)) return value => value;
        var allowed = await permissions.HasPermissionAsync(user, resource, "VIEW");
        return value => allowed ? policy.ProtectTable("code", value) ?? "Restricted" : "Restricted";
    }
    private sealed record Line(Guid Product, Guid? Unit, decimal System, decimal Counted);
}
