using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Seeding;

public static class DemoLocationSeedData
{
    public const string Marker = "demo.locations.20261102";

    // One additive preparation of the existing demo; later administrator changes
    // (including inactive locations and deleted mappings) must be respected.
    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == Marker, token)) return;
        var admin = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        if (admin is null) return;
        var products = await db.Products.AsNoTracking().Where(x => x.IsActive && x.IsInventoryItem).ToDictionaryAsync(x => x.Id, token);
        var warehouses = await db.Warehouses.AsNoTracking().Where(x => x.IsActive).ToDictionaryAsync(x => x.Id, token);
        var balances = await db.StockBalances.AsNoTracking().ToListAsync(token);
        var units = await db.StockLotSerials.AsNoTracking().Where(x => x.Quantity > 0).ToListAsync(token);
        var pairs = balances.Select(x => (x.ProductId, x.WarehouseId))
            .Concat(units.Select(x => (x.ProductId, x.WarehouseId)))
            .ToHashSet();
        foreach (var line in await db.SalesOrderLines.AsNoTracking().Where(x => x.WarehouseId != null &&
                     db.SalesOrders.Any(o => o.Id == x.SalesOrderId && !o.IsDeleted)).Select(x => new { x.ProductId, x.WarehouseId }).ToListAsync(token))
            pairs.Add((line.ProductId, line.WarehouseId!.Value));
        foreach (var line in await (from line in db.TradeReturnLines.AsNoTracking()
                     join head in db.TradeReturns.AsNoTracking() on line.TradeReturnId equals head.Id
                     select new { line.ProductId, head.WarehouseId }).ToListAsync(token))
            pairs.Add((line.ProductId, line.WarehouseId));
        var existing = (await db.WarehouseProductLocations.AsNoTracking().Select(x => new { x.ProductId, x.WarehouseId }).ToListAsync(token))
            .Select(x => (x.ProductId, x.WarehouseId)).ToHashSet();
        var now = DateTime.UtcNow;
        foreach (var (productId, warehouseId) in pairs.OrderBy(x => x.ProductId).ThenBy(x => x.WarehouseId))
        {
            if (existing.Contains((productId, warehouseId)) || !products.TryGetValue(productId, out var product) ||
                !warehouses.TryGetValue(warehouseId, out var warehouse)) continue;
            var shelves = balances.Where(x => x.ProductId == productId && x.WarehouseId == warehouseId).Select(x => x.Shelf)
                .Concat(units.Where(x => x.ProductId == productId && x.WarehouseId == warehouseId).Select(x => x.Shelf))
                .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).Distinct(StringComparer.Ordinal).ToArray();
            // Multiple actual shelves require an administrator decision; choosing
            // one here would misrepresent the existing physical stock.
            if (shelves.Length > 1) continue;
            var shelf = shelves.SingleOrDefault() ?? $"DEMO-{warehouse.Code}-{product.Code}";
            if (shelf.Length > 100) continue;
            var location = new WarehouseProductLocation
            {
                ProductId = productId, WarehouseId = warehouseId, Shelf = shelf,
                IsDefaultReceipt = true, IsDefaultIssue = true, IsActive = true,
                CreatedAt = now, UpdatedAt = now, UpdatedBy = admin.Id
            };
            db.WarehouseProductLocations.Add(location);
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = admin.Id, ActorName = "Demo baseline", Action = "SEED", Resource = "WAREHOUSE",
                EntityId = warehouseId.ToString(), Summary = $"Prepared missing demo product shelf {product.Code} / {warehouse.Code}: {shelf}.",
                AfterJson = System.Text.Json.JsonSerializer.Serialize(new { location.Id, location.ProductId, location.WarehouseId, location.Shelf, location.IsDefaultReceipt, location.IsDefaultIssue, location.IsActive })
            });
        }
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = Marker, Label = "Demo product shelves prepared", Value = "true", IsSystem = true });
        await db.SaveChangesAsync(token);
    }
}
