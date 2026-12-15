using System.Security.Claims;

namespace SOPAPPLICATION.Inventory;

public sealed record SwapStockUnitCommand(string Direction, Guid OriginalUnitId, long OriginalVersion, Guid InvoiceLineId,
    DateOnly Date, string Reason, Guid? ReplacementUnitId = null, long ReplacementVersion = 0,
    ReceivedSerialUnit? Replacement = null, Guid? ReturnedConditionId = null);
public interface IStockUnitSwapService
{
    Task<StockUnitOperationResult> SwapAsync(SwapStockUnitCommand command, ClaimsPrincipal user, CancellationToken token = default);
}
