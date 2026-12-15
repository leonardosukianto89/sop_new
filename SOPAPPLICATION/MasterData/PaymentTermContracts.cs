using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreatePaymentTermCommand(
    string? ReferenceCode,
    string Name,
    string AppliesTo,
    string BusinessDayAdjustment,
    string? Description,
    string? InternalNote,
    string InitialDueBasis,
    int InitialDueDays,
    int? InitialDayOfMonth,
    string? InitialLineDescription);

public sealed record CreatePaymentTermLineCommand(
    Guid PaymentTermId,
    long ExpectedPaymentTermVersion,
    decimal Percentage,
    string DueBasis,
    int DueDays,
    int? DayOfMonth,
    string? Description);

public sealed record DeletePaymentTermLineCommand(
    Guid PaymentTermLineId,
    long ExpectedLineVersion);

public sealed record PaymentScheduleRequest(
    Guid PaymentTermId,
    string DocumentKind,
    DateOnly InvoiceDate,
    decimal InvoiceAmount,
    int MinorUnitDigits,
    IReadOnlySet<DateOnly>? NonBusinessDates = null);

public sealed record PaymentScheduleInstallment(
    int SequenceNo,
    decimal Percentage,
    string DueBasis,
    int DueDays,
    int? DayOfMonth,
    DateOnly DueDate,
    decimal Amount,
    string? Description);

public sealed record PaymentScheduleResult(
    bool Succeeded,
    Guid? PaymentTermId,
    string? PaymentTermCode,
    string? AppliesTo,
    string? BusinessDayAdjustment,
    decimal InvoiceAmount,
    IReadOnlyList<PaymentScheduleInstallment> Installments,
    string? Error);

public interface IPaymentTermService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreatePaymentTermCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CreateLineAsync(
        ClaimsPrincipal principal,
        CreatePaymentTermLineCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> DeleteLineAsync(
        ClaimsPrincipal principal,
        DeletePaymentTermLineCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid paymentTermId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<PaymentScheduleResult> BuildScheduleAsync(
        PaymentScheduleRequest request,
        CancellationToken cancellationToken = default);
}
