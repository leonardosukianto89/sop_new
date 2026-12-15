using System.Security.Claims;

namespace SOPAPPLICATION.Core;

public sealed record StandaloneTransactionLine(
    Guid ProductId, decimal Quantity, decimal UnitPrice, decimal TaxAmount = 0,
    decimal UnitCost = 0, decimal RejectedQuantity = 0, string? SerialNumbers = null,
    string? LotNumber = null, Guid? InvoiceLineId = null);

public sealed record StandaloneTransactionCommand(
    Guid RequestId, string Kind, Guid PartnerId, Guid BranchId, Guid CurrencyId,
    Guid? WarehouseId, DateOnly Date, DateOnly DueDate, string? Reference, string? Note,
    IReadOnlyList<StandaloneTransactionLine> Lines, Guid? DeliveryId = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SaveReceiptDraft { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long ReceiptDraftVersion { get; init; }
}

public interface IStandaloneTransactionService
{
    Task<DocumentFlowResult> CreateAsync(StandaloneTransactionCommand command,
        ClaimsPrincipal user, CancellationToken token = default);
}
