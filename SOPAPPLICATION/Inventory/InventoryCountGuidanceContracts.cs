namespace SOPAPPLICATION.Inventory;

public sealed record InventoryCountSource(Guid Id, Guid ProductId, Guid WarehouseId, string ProductCode, string WarehouseCode, decimal OnHand);
public sealed record InventoryCountExample(Guid Id, string Number, string Type, string Status, string WarehouseCode);
public sealed record InventoryCountUnitSource(Guid Id, Guid ProductId, Guid WarehouseId, decimal Quantity);
public sealed record InventoryCountIssues(bool StaleSnapshot, bool MissingUnit, bool WrongDirection)
{
    public bool BlocksPosting => StaleSnapshot || MissingUnit || WrongDirection;
}
