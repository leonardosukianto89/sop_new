using System.Security.Claims;

namespace SOPAPPLICATION.Service;

public sealed record CreateWorkOrderLineItemCommand(
    Guid WorkOrderId,
    Guid? ProductId,
    string ItemType,
    string Description,
    string Uom,
    decimal PlannedQuantity,
    decimal UnitCost);

public sealed record UpdateWorkOrderLineItemCommand(
    Guid LineItemId,
    Guid? ProductId,
    string ItemType,
    string Description,
    string Uom,
    decimal PlannedQuantity,
    decimal UnitCost,
    long BaseVersion);

public sealed record ChangeWorkOrderLineItemStatusCommand(
    Guid LineItemId,
    string Status,
    decimal? ActualQuantity,
    string? OutcomeNote,
    long BaseVersion,
    Guid? MaterialWarehouseId = null,
    Guid? MaterialStockLotSerialId = null,
    DateOnly? MaterialPostingDate = null);

public sealed record WorkOrderLineItemResult(
    bool Succeeded,
    Guid? Id = null,
    int? LineNumber = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static WorkOrderLineItemResult Success(
        Guid id,
        int lineNumber,
        long version) =>
        new(true, id, lineNumber, version);

    public static WorkOrderLineItemResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IWorkOrderLineItemService
{
    Task<WorkOrderLineItemResult> CreateAsync(
        CreateWorkOrderLineItemCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<WorkOrderLineItemResult> UpdateAsync(
        UpdateWorkOrderLineItemCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<WorkOrderLineItemResult> ChangeStatusAsync(
        ChangeWorkOrderLineItemStatusCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
