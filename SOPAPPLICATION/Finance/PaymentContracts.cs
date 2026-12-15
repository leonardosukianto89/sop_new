using System.Security.Claims;

namespace SOPAPPLICATION.Finance;

public sealed record ReversePaymentCommand(
    Guid PaymentId,
    long BaseVersion,
    DateOnly ReversalDate,
    string Reason);

public sealed record CreatePaymentCommand(
    string Direction,
    Guid BranchId,
    Guid? BusinessPartnerId,
    Guid CurrencyId,
    Guid PaymentMethodId,
    Guid? CashBankAccountId,
    Guid? PartnerBankAccountId,
    DateOnly TransactionDate,
    DateOnly ValueDate,
    decimal Amount,
    decimal ExchangeRateSnapshot,
    string? ReferenceNumber,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyDictionary<Guid, decimal>? PurchaseOrderAllocations = null,
    IReadOnlyDictionary<Guid, decimal>? SalesOrderAllocations = null,
    string? BalanceSide = null);

public sealed record AddPaymentAllocationCommand(
    Guid PaymentId,
    Guid OpenItemId,
    decimal Amount,
    decimal DiscountAmount,
    decimal WriteOffAmount,
    decimal RealizedFxGainLoss,
    decimal ExchangeRateSnapshot,
    string? Note,
    decimal FeeAmount = 0,
    long BaseVersion = 0,
    string? SequenceReference = null,
    string? MethodReference = null,
    string? ReferenceNumber = null);

public sealed record CreatePaymentMethodCommand(
    string? ReferenceCode,
    string Name,
    string MethodType,
    bool SupportsInbound,
    bool SupportsOutbound,
    bool RequiresBankAccount,
    bool RequiresInstrument,
    bool SupportsGateway,
    int ClearingDays,
    string? InternalNote);

public sealed record PaymentResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    IReadOnlyList<string>? Errors = null)
{
    public static PaymentResult Success(Guid id, string number) =>
        new(true, id, number, Array.Empty<string>());

    public static PaymentResult Failure(params string[] errors) =>
        new(false, null, null, errors);

    public static PaymentResult Failure(IEnumerable<string> errors) =>
        new(false, null, null, errors.ToArray());
}

public sealed record PaymentMethodResult(
    bool Succeeded,
    Guid? Id = null,
    string? Code = null,
    IReadOnlyList<string>? Errors = null)
{
    public static PaymentMethodResult Success(Guid id, string code) =>
        new(true, id, code, Array.Empty<string>());

    public static PaymentMethodResult Failure(params string[] errors) =>
        new(false, null, null, errors);

    public static PaymentMethodResult Failure(IEnumerable<string> errors) =>
        new(false, null, null, errors.ToArray());
}

public interface IPaymentService
{
    Task<PaymentResult> ReverseAsync(ReversePaymentCommand command, ClaimsPrincipal principal, CancellationToken cancellationToken = default);
    Task<PaymentResult> PostAsync(Guid paymentId, long baseVersion, ClaimsPrincipal principal, CancellationToken cancellationToken = default);
    Task<PaymentMethodResult> CreateMethodAsync(
        CreatePaymentMethodCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> CreateAsync(
        CreatePaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> AddAllocationAsync(
        AddPaymentAllocationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> SubmitAsync(
        Guid paymentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> ApproveAsync(
        Guid paymentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<PaymentResult> CancelAsync(
        Guid paymentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
