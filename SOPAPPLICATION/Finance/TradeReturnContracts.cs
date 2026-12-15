using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record ReturnLineInput(Guid SourceInvoiceLineId, decimal Quantity, Guid? ConditionId, IReadOnlyList<Guid>? SerialUnitIds, string? Note);
public sealed record CreateTradeReturnCommand(string Direction, Guid SourceInvoiceId, Guid WarehouseId, DateOnly Date, string Reason, string? Note, string? ReferenceNumber, string? DeliveryNoteNumber, IReadOnlyList<ReturnLineInput> Lines);
public interface ITradeReturnService
{
    Task<PaymentResult> CreateAsync(CreateTradeReturnCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> PostAsync(Guid id, long version, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> OffsetAsync(Guid returnId, long version, Guid targetOpenItemId, DateOnly date, decimal amount, string? note, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> CancelOffsetAsync(Guid offsetId, long version, string reason, ClaimsPrincipal user, CancellationToken token = default);
}
