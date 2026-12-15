using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Inventory;
using SOPMODEL.Entities.Inventory;
namespace SOP.Tests;
public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task DaysOfSupply_policy_can_be_edited_without_changing_its_method()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, allowNegativeStock: false);
        var policy = new ReorderPolicy { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id,
            Method = "DaysOfSupply", SourceType = "Purchase", MinimumQuantity = 2, MaximumQuantity = 10, OrderMultiple = 1 };
        db.ReorderPolicies.Add(policy);
        await db.SaveChangesAsync();
        var result = await Service(db).UpdateRecordAsync(new UpdateInventoryRecordCommand(
            "reorder", policy.Id, 1, seed.Product.Id, seed.Warehouse.Id, null, null, new DateOnly(2026,10,31),
            null, "DaysOfSupply", "Purchase", null, 4, 20, 3, 1, 2, 7, false, false), Principal(seed.User));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal("DaysOfSupply", policy.Method);
        Assert.Equal(4, policy.MinimumQuantity);
        Assert.Equal(20, policy.MaximumQuantity);
        Assert.Equal(2, policy.Version);
    }
}