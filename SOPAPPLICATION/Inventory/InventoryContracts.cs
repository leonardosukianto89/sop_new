using System.Security.Claims;

namespace SOPAPPLICATION.Inventory;

public sealed record InventoryPostingResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static InventoryPostingResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version, Array.Empty<string>());

    public static InventoryPostingResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);

    public static InventoryPostingResult Failure(IEnumerable<string> errors) =>
        new(false, null, null, null, errors.ToArray());
}

public sealed record RecountStockCountLineCommand(
    Guid StockCountLineId,
    decimal CountedQuantity);

public sealed record ReceiveTransferLineCommand(Guid TransferLineId, decimal Quantity);
public sealed record ReceiveInventoryTransferCommand(Guid TransferId, long BaseVersion,
    IReadOnlyList<ReceiveTransferLineCommand>? Lines, Guid RequestId);

public sealed record UpdateInventoryRecordCommand(
    string Type,
    Guid Id,
    long BaseVersion,
    Guid? ProductId,
    Guid WarehouseId,
    Guid? DestinationWarehouseId,
    Guid? ReasonId,
    DateOnly DocumentDate,
    string? Name,
    string? Method,
    string? SourceType,
    string? Note,
    decimal MinimumQuantity,
    decimal MaximumQuantity,
    decimal ReorderPoint,
    decimal SafetyStock,
    decimal OrderMultiple,
    int LeadTimeDays,
    bool FlagA,
    bool FlagB);

public interface IInventoryPostingService
{
    Task<InventoryPostingResult> CreateDraftAsync(CreateInventoryDraftCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
    Task<InventoryPostingResult> UpdateRecordAsync(
        UpdateInventoryRecordCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> SubmitAdjustmentAsync(
        Guid adjustmentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> ApproveAdjustmentAsync(
        Guid adjustmentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> PostAdjustmentAsync(
        Guid adjustmentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> ShipTransferAsync(
        Guid transferId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> ReceiveTransferAsync(
        Guid transferId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> ReceiveTransferAsync(
        ReceiveInventoryTransferCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> PostStockCountAsync(
        Guid stockCountId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<InventoryPostingResult> RecountStockCountAsync(
        Guid stockCountId,
        long baseVersion,
        IReadOnlyList<RecountStockCountLineCommand> lines,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}

public sealed record InventoryDraftLine(Guid ProductId, decimal Quantity, decimal UnitCost, Guid? StockLotSerialId = null);
public sealed record CreateInventoryDraftCommand(string Type, Guid WarehouseId, Guid? DestinationWarehouseId,
    Guid? ReasonId, DateOnly DocumentDate, string? Note, string CountType, string FreezePolicy,
    bool IsBlindCount, IReadOnlyList<InventoryDraftLine> Lines, Guid RequestId);
