using SOPMODEL.Entities.Inventory;

namespace SOP.Tests;

public sealed class InventoryModelTests
{
    [Fact]
    public void Available_quantity_excludes_reserved_quarantine_and_blocked_stock()
    {
        var balance = new StockBalance
        {
            OnHandQuantity = 100,
            ReservedQuantity = 12,
            QuarantineQuantity = 5,
            BlockedQuantity = 3,
            InTransitQuantity = 50
        };

        Assert.Equal(80, balance.AvailableQuantity);
    }

    [Fact]
    public void Adjustment_variance_is_derived_from_counted_quantity()
    {
        var line = new InventoryAdjustmentLine
        {
            SystemQuantity = 20,
            AdjustedQuantity = 17
        };

        Assert.Equal(-3, line.VarianceQuantity);
    }
}
