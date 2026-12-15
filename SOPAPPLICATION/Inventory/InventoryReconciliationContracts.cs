using System.Security.Claims;

namespace SOPAPPLICATION.Inventory;

public sealed record InventoryReconciliationRow(Guid ProductId, Guid WarehouseId, string ProductCode, string WarehouseCode,
    string TrackingType, decimal OnHandQuantity, decimal PhysicalLedgerQuantity, decimal ReservationLedgerQuantity,
    decimal? TrackedQuantity, decimal CostLayerQuantity, decimal UnallocatedCostLayerQuantity,
    decimal InTransitQuantity, decimal BackedInTransitQuantity, bool HasBalance, IReadOnlyList<string> Issues)
{
    public decimal PhysicalDifference => OnHandQuantity - PhysicalLedgerQuantity;
    public decimal? TrackingDifference => TrackedQuantity.HasValue ? OnHandQuantity - TrackedQuantity : null;
    public decimal CostLayerDifference => OnHandQuantity - CostLayerQuantity;
    public decimal InTransitDifference => InTransitQuantity - BackedInTransitQuantity;
    public bool Reconciled => Issues.Count == 0;
}
public sealed record InventoryReconciliationPage(int PageNumber, int PageSize, int TotalRows, DateTime SnapshotAt,
    IReadOnlyList<InventoryReconciliationRow> Rows);
public interface IInventoryReconciliationService
{
    Task<InventoryReconciliationPage> ReadAsync(ClaimsPrincipal user, int pageNumber = 1, Guid? productId = null,
        Guid? warehouseId = null, CancellationToken token = default);
}
