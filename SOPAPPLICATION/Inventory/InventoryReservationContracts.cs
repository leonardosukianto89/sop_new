using System.Security.Claims;

namespace SOPAPPLICATION.Inventory;

public sealed record CreateManualReservationCommand(Guid ProductId, Guid WarehouseId, Guid? StockLotSerialId,
    string SourceNumber, decimal RequestedQuantity, decimal ReservedQuantity, DateTime? ExpiresAt, Guid RequestId);

public sealed record ReleaseInventoryReservationCommand(Guid ReservationId, long BaseVersion,
    decimal? Quantity, string Reason, Guid RequestId);

public sealed record ReservationReconciliationRow(Guid ProductId, Guid WarehouseId, string ProductCode,
    string WarehouseCode, decimal BalanceReserved, decimal DocumentReserved, decimal ExpiryPending,
    decimal SourceReserved, decimal SourceDocumentReserved);

public sealed record ReservationReconciliation(IReadOnlyList<ReservationReconciliationRow> Rows,
    int ExpiryPendingCount, int InvalidQuantityCount, int InvalidSourceCount, DateTime AsOfUtc);

public interface IInventoryReservationService
{
    Task<InventoryPostingResult> CreateManualAsync(CreateManualReservationCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
    Task<InventoryPostingResult> UpdateExpiryAsync(Guid id, long baseVersion, DateTime? expiresAt,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default);
    Task<InventoryPostingResult> ReleaseAsync(ReleaseInventoryReservationCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
    Task<ReservationReconciliation> GetReconciliationAsync(ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
    Task<InventoryPostingResult> ReconcileAsync(string reason, Guid requestId, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
    // Background maintenance closes due reservations through the same balance and source rules.
    Task<InventoryPostingResult> ExpireDueAsync(DateTime utcNow, CancellationToken cancellationToken = default);
}
