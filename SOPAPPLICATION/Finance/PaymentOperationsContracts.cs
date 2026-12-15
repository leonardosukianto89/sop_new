using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record EditPaymentAllocationCommand(Guid AllocationId, long PaymentVersion, decimal Amount, decimal FeeAmount, decimal DiscountAmount, decimal WriteOffAmount, string? Note, string? SequenceReference, string? MethodReference, string? ReferenceNumber);
public sealed record CreatePaymentInstrumentCommand(Guid PaymentId, long PaymentVersion, string Number, Guid? BankId, DateOnly IssueDate, DateOnly DueDate, decimal Amount, string? Note);
public interface IPaymentOperationsService
{
    Task<PaymentResult> EditAllocationAsync(EditPaymentAllocationCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<PaymentResult> RemoveAllocationAsync(Guid allocationId, long paymentVersion, ClaimsPrincipal principal, CancellationToken token = default);
    Task<PaymentResult> CreateInstrumentAsync(CreatePaymentInstrumentCommand command, ClaimsPrincipal principal, CancellationToken token = default);
    Task<PaymentResult> ChangeInstrumentStatusAsync(Guid instrumentId, long paymentVersion, string status, DateOnly date, string? reason, ClaimsPrincipal principal, CancellationToken token = default);
}
