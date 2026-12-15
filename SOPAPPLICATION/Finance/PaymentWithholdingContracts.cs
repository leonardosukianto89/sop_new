using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record AddPaymentWithholdingCommand(Guid PaymentAllocationId, long PaymentVersion, Guid TaxCodeId,
    DateOnly TaxDate, decimal ConsiderationAmount, string? BasisReason, bool UseDemoCertificate, Guid RequestId,
    string? IssuerNitku = null, string? RecipientNitku = null);
public sealed record CancelPaymentWithholdingCommand(Guid WithholdingId, long PaymentVersion, string Reason);
public sealed record RecordWithholdingCertificateCommand(Guid WithholdingId, long WithholdingVersion, string Reference,
    DateOnly CertificateDate, string? Note, Guid RequestId);
public sealed record ConfirmWithholdingCancellationCommand(Guid WithholdingId, long WithholdingVersion, string Reference,
    DateOnly ConfirmationDate, string Reason, Guid RequestId);

public sealed record WithholdingBasisSuggestion(Guid OpenItemId, string SourceNumber, decimal GrossInvoiceAmount,
    decimal? InvoiceConsideration, decimal GrossAllocationAmount, decimal? SuggestedConsideration, DateOnly InvoiceDate);

public sealed record PaymentWithholdingView(Guid PaymentId, string Number, string Direction, string Status, long Version,
    string Currency, DateOnly PaymentDate, decimal Gross, decimal Withheld, decimal NetPayment, decimal BankFee, decimal Cash,
    bool IsDemoDeployment, bool CanEdit, IReadOnlyList<WithholdingAllocationView> Allocations,
    IReadOnlyList<WithholdingTaxOption> TaxCodes, IReadOnlyList<WithholdingAssessmentView> Assessments);
public sealed record WithholdingAllocationView(Guid Id, Guid OpenItemId, string SourceNumber, DateOnly InvoiceDate, decimal Gross, decimal Withheld,
    decimal? InvoiceConsideration, decimal? SuggestedConsideration);
public sealed record WithholdingTaxOption(Guid Id, string Code, string Name);
public sealed record WithholdingAssessmentView(Guid Id, string Number, Guid AllocationId, string SourceNumber, string Status, long Version,
    string TaxCode, string? GovernmentCode, DateOnly TaxDate, decimal Consideration, decimal TaxableBase, decimal Amount,
    string Account, decimal RatePercentage, decimal BaseNumerator, decimal BaseDenominator, decimal? TaxableBaseRoundingIncrement,
    decimal? TaxAmountRoundingIncrement, string? RoundingReference, string IssuerName, string IssuerTaxId,
    string RecipientName, string RecipientTaxId, string? IssuerNitku, string? RecipientNitku, string? BasisReason, bool IsDemo,
    Guid? PostingJournalId, Guid? ReversalJournalId, DateOnly? ReversalDate, string? CorrectionReason,
    IReadOnlyList<WithholdingCertificateView> Certificates);
public sealed record WithholdingCertificateView(int Sequence, string Action, string? Reference, DateOnly Date, bool IsDemo, string? Reason, DateTime RecordedAt);

public interface IPaymentWithholdingService
{
    Task<PaymentWithholdingView?> GetPaymentAsync(Guid paymentId, ClaimsPrincipal user, CancellationToken token = default);
    Task<WithholdingBasisSuggestion?> GetBasisAsync(Guid allocationId, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> AddWithholdingAsync(AddPaymentWithholdingCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> CancelWithholdingAsync(CancelPaymentWithholdingCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> RecordWithholdingCertificateAsync(RecordWithholdingCertificateCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PaymentResult> ConfirmWithholdingCancellationAsync(ConfirmWithholdingCancellationCommand command, ClaimsPrincipal user, CancellationToken token = default);
}
