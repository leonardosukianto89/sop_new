using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public sealed class InventoryValuationService(ApplicationDbContext db)
{
    public async Task ApplyAsync(StockLedgerEntry movement, CancellationToken token)
    {
        var product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == movement.ProductId, token);
        if (!product.IsInventoryItem) throw new SOPDB.Finance.OperationalPostingException("Non-stock/service product cannot create a stock movement.");
        if (movement.Quantity > 0)
        {
            if (movement.MovementType == "StockCountIncrease" && !movement.StockLotSerialId.HasValue)
            {
                // A physical recount has no purchase price. Value an untracked
                // gain at the existing warehouse carrying cost.
                if (product.ValuationMethod == "SpecificIdentification")
                    throw new SOPDB.Finance.OperationalPostingException("Specific identification requires the actual lot/serial.");
                var current = await db.InventoryCostLayers.AsNoTracking().Where(x => x.ProductId == movement.ProductId &&
                    x.WarehouseId == movement.WarehouseId && x.RemainingQuantity > 0)
                    .Select(x => new { x.RemainingQuantity, x.UnitCost }).ToListAsync(token);
                var quantity = current.Sum(x => x.RemainingQuantity);
                if (quantity == 0)
                    throw new SOPDB.Finance.OperationalPostingException("A stock-count gain needs existing warehouse valuation. Use a costed Inventory Adjustment for the first stock receipt.");
                movement.UnitCost = current.Sum(x => x.RemainingQuantity * x.UnitCost) / quantity;
            }
            db.InventoryCostLayers.Add(new InventoryCostLayer
            {
                ProductId = movement.ProductId, WarehouseId = movement.WarehouseId, StockLotSerialId = movement.StockLotSerialId,
                SourceLedgerId = movement.Id, SourceKey = "receipt:" + movement.Id.ToString("N"), ReceivedQuantity = movement.Quantity,
                RemainingQuantity = movement.Quantity, UnitCost = movement.UnitCost, ReceivedAt = movement.PostedAt
            });
            return;
        }
        if (movement.Quantity == 0) return;
        var layers = await db.InventoryCostLayers.Where(x => x.ProductId == movement.ProductId && x.WarehouseId == movement.WarehouseId && x.RemainingQuantity > 0)
            .OrderBy(x => x.ReceivedAt).ThenBy(x => x.Id).ToListAsync(token);
        layers.AddRange(db.InventoryCostLayers.Local.Where(x => db.Entry(x).State == EntityState.Added &&
            x.ProductId == movement.ProductId && x.WarehouseId == movement.WarehouseId && x.RemainingQuantity > 0 && !layers.Contains(x)));
        layers = layers.OrderBy(x => x.ReceivedAt).ThenBy(x => x.Id).ToList();
        if (product.ValuationMethod == "SpecificIdentification" && !movement.StockLotSerialId.HasValue)
            throw new SOPDB.Finance.OperationalPostingException("Specific identification requires the actual lot/serial.");
        var poolQuantity = layers.Sum(x => x.RemainingQuantity);
        var average = poolQuantity == 0 ? 0 : layers.Sum(x => x.RemainingQuantity * x.UnitCost) / poolQuantity;
        if (product.ValuationMethod == "MovingAverage")
            foreach (var layer in layers) { layer.UnitCost = average; layer.Version++; }
        if (movement.StockLotSerialId.HasValue) layers = layers.Where(x => x.StockLotSerialId == movement.StockLotSerialId).ToList();
        var required = -movement.Quantity;
        if (layers.Sum(x => x.RemainingQuantity) < required)
            throw new SOPDB.Finance.OperationalPostingException("Cost layers do not cover the stock issue. Ask an administrator to reconcile and allocate opening valuation" +
                (movement.StockLotSerialId.HasValue ? " to this lot/serial" : " for this product and warehouse") + " before posting.");
        // Every remaining layer participates in the average carrying value. Consuming the
        // oldest original-cost layer alone would leave inventory out of balance with GL.
        var cost = 0m;
        foreach (var layer in layers)
        {
            if (required == 0) break;
            var quantity = Math.Min(required, layer.RemainingQuantity);
            var unitCost = product.ValuationMethod == "MovingAverage" ? average : layer.UnitCost;
            layer.RemainingQuantity -= quantity;
            layer.Version++;
            required -= quantity;
            cost += quantity * unitCost;
            db.InventoryCostAllocations.Add(new InventoryCostAllocation { IssueLedgerId = movement.Id, CostLayerId = layer.Id, Quantity = quantity, UnitCost = unitCost });
        }
        movement.UnitCost = cost / -movement.Quantity;
    }

}
