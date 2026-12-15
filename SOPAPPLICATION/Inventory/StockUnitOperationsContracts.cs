using System.Security.Claims;

namespace SOPAPPLICATION.Inventory;

public sealed record StockUnitOperation(Guid UnitId, long Version, string Operation, DateOnly Date, string Reason,
    Guid? WarehouseId = null, Guid? ConditionId = null, Guid? ServicePartnerId = null, string? Reference = null);
public sealed record StockUnitOperationResult(bool Succeeded, string? Number = null, string? Error = null, Guid? UnitId = null)
{
    public static StockUnitOperationResult Failure(string message) => new(false, Error: message);
}
public interface IStockUnitOperationsService
{
    Task<StockUnitOperationResult> ExecuteAsync(StockUnitOperation command, ClaimsPrincipal user, CancellationToken token = default);
}
