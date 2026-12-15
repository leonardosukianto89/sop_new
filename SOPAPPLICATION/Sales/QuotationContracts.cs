using System.Security.Claims;

namespace SOPAPPLICATION.Sales;

public sealed record CreateQuotationCommand(
    Guid OpportunityId,
    Guid? SalesPriceListId,
    Guid? PaymentTermId,
    DateTime QuotationDate,
    DateTime ValidUntil,
    decimal ExchangeRate,
    string? Notes,
    string? TermsAndConditions,
    string? IdempotencyKey,
    Guid? CustomerId = null,
    Guid? CurrencyId = null);

public sealed record AddQuotationLineCommand(
    Guid QuotationId,
    Guid ProductId,
    Guid? UnitOfMeasureId,
    decimal Quantity,
    decimal DiscountPercent,
    decimal TaxPercent,
    bool IsAlternative,
    string? AlternativeGroupKey,
    long BaseVersion);

public sealed record UpdateQuotationDetailsCommand(
    Guid QuotationId,
    Guid? SalesPriceListId,
    Guid? PaymentTermId,
    DateTime QuotationDate,
    DateTime ValidUntil,
    decimal ExchangeRate,
    string? Notes,
    string? TermsAndConditions,
    long BaseVersion);

public sealed record UpdateQuotationLineCommand(
    Guid QuotationId, Guid LineId, Guid ProductId, Guid? UnitOfMeasureId,
    decimal Quantity, decimal DiscountPercent, decimal TaxPercent,
    bool IsAlternative, string? AlternativeGroupKey, long BaseVersion);

public sealed record SubmitQuotationCommand(
    Guid QuotationId,
    long BaseVersion);

public sealed record ApproveQuotationCommand(
    Guid QuotationId,
    long BaseVersion);

public sealed record RejectQuotationCommand(
    Guid QuotationId,
    string Reason,
    long BaseVersion);

public sealed record CancelQuotationCommand(
    Guid QuotationId,
    string Reason,
    long BaseVersion);

public sealed record AcceptQuotationCommand(
    Guid QuotationId,
    IReadOnlyDictionary<Guid, decimal> AcceptedQuantities,
    long BaseVersion);

public sealed record QuotationResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static QuotationResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version);

    public static QuotationResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IQuotationService
{
    Task<QuotationResult> UpdateLineAsync(UpdateQuotationLineCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    Task<QuotationResult> CreateAsync(
        CreateQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> AddLineAsync(
        AddQuotationLineCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> UpdateDetailsAsync(
        UpdateQuotationDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> SubmitAsync(
        SubmitQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> ApproveAsync(
        ApproveQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> RejectAsync(
        RejectQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> CancelAsync(
        CancelQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<QuotationResult> AcceptAsync(
        AcceptQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
