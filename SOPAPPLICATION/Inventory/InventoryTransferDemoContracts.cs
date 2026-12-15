namespace SOPAPPLICATION.Inventory;

public sealed record PrepareTransferDemoCommand(Guid SourceBalanceId, long SourceVersion, Guid DestinationWarehouseId, long DestinationVersion);
public sealed record TransferDemoSource(Guid BalanceId, long Version, Guid ProductId, string ProductCode, Guid WarehouseId,
    string WarehouseCode, Guid BranchId, decimal AvailableQuantity);
public sealed record TransferDemoWarehouse(Guid Id, long Version, string Code, string Name);
public sealed record TransferDemoExample(Guid Id, string Number, string Status, string Scenario, decimal Shipped, decimal Received,
    string SourceWarehouse, string DestinationWarehouse);
