using System.Security.Claims;

namespace SOPAPPLICATION.Purchasing;

public sealed record RfqSourceQuantity(Guid PurchaseRequestLineId, decimal Quantity, long ExpectedLineVersion);
public sealed record CreatePurchaseRfqCommand(string Title, DateOnly RequestDate, DateOnly ResponseDeadline,
    IReadOnlyList<RfqSourceQuantity> Lines, IReadOnlyList<Guid> SupplierIds, string? Note, string IdempotencyKey);
public sealed record IssuePurchaseRfqCommand(Guid Id, long ExpectedVersion, string IdempotencyKey);
public sealed record SupplierBidLineInput(Guid RfqLineId, Guid UnitOfMeasureId, decimal Quantity, decimal UnitPrice,
    decimal DiscountAmount, int LeadTimeDays, string? Note);
public sealed record RecordSupplierBidCommand(Guid RfqId, Guid SupplierId, string SupplierReference, Guid CurrencyId,
    DateOnly QuotationDate, DateOnly ValidUntil, Guid? PaymentTermId, int LeadTimeDays, decimal FreightAmount,
    IReadOnlyList<Guid> TaxCodeIds, IReadOnlyList<SupplierBidLineInput> Lines, string? Note,
    long ExpectedRfqVersion, string IdempotencyKey, Guid? PreviousBidId = null);
public sealed record RfqItemAward(Guid RfqLineId, Guid BidId, string Reason);
public sealed record SelectRfqBidCommand(Guid RfqId, Guid BidId, long ExpectedVersion, string Reason, string IdempotencyKey, IReadOnlyList<RfqItemAward>? Items = null);
public sealed record DecideRfqCommand(Guid RfqId, long ExpectedVersion, long ExpectedWorkflowVersion, string Action,
    string? Reason, string IdempotencyKey);
public sealed record CreateRfqOrderCommand(Guid RfqId, long ExpectedVersion, DateOnly OrderDate, DateOnly RequiredDate,
    IReadOnlyList<RfqSourceQuantity> Lines, string IdempotencyKey);
public sealed record PurchaseRfqResult(bool Succeeded, Guid? Id = null, string? Number = null, IReadOnlyList<string>? Errors = null)
{
    public static PurchaseRfqResult Success(Guid id, string number) => new(true, id, number);
    public static PurchaseRfqResult Failure(params string[] errors) => new(false, Errors: errors);
}
public interface IPurchaseRfqService
{
    Task<PurchaseRfqResult> CreateAsync(CreatePurchaseRfqCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PurchaseRfqResult> IssueAsync(IssuePurchaseRfqCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PurchaseRfqResult> RecordBidAsync(RecordSupplierBidCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PurchaseRfqResult> SelectBidAsync(SelectRfqBidCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PurchaseRfqResult> DecideAsync(DecideRfqCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<PurchaseRfqResult> CreateOrderAsync(CreateRfqOrderCommand command, ClaimsPrincipal user, CancellationToken token = default);
    Task<RfqComparisonSnapshot> CompareAsync(Guid rfqId, ClaimsPrincipal user, CancellationToken token = default);
}

// Comparison inputs are immutable snapshots loaded only after record/field access.
public sealed record RfqDemandSnapshot(Guid LineId, Guid ProductId, decimal Quantity, string Uom,
    decimal ConversionFactorToBase, DateOnly RequiredDate);
public sealed record BidLineSnapshot(Guid RfqLineId, decimal Quantity, string Uom, decimal ConversionFactorToBase,
    decimal UnitPrice, decimal DiscountAmount, decimal TaxAmount, int LeadTimeDays);
public sealed record BidComparisonInput(Guid BidId, Guid SupplierId, string CurrencyCode, int CurrencyDigits,
    decimal ExchangeRateToBase, DateOnly QuotationDate, DateOnly ValidUntil, string Status, string PaymentTerms,
    int LeadTimeDays, decimal FreightAmount, IReadOnlyList<BidLineSnapshot> Lines, decimal CurrencyRoundingIncrement = 0);
public sealed record ComparedBidLine(Guid RfqLineId, decimal RequestedBaseQuantity, decimal OfferedBaseQuantity,
    string QuotedUom, decimal QuotedUnitPrice, decimal BaseUnitPrice, decimal NetAmount, decimal TaxAmount,
    decimal TotalBaseAmount, int LeadTimeDays, bool ExactQuantity);
public sealed record ComparedSupplierBid(Guid BidId, Guid SupplierId, string CurrencyCode, decimal ExchangeRateToBase,
    DateOnly ValidUntil, string PaymentTerms, decimal NetAmount, decimal TaxAmount, decimal FreightAmount,
    decimal TotalAmount, decimal TotalBaseAmount, bool Comparable, bool MeetsRequiredDates,
    IReadOnlyList<string> Issues, IReadOnlyList<ComparedBidLine> Lines);
public sealed record RfqComparisonSnapshot(DateOnly ComparedOn, string BaseCurrency, int BaseCurrencyDigits,
    IReadOnlyList<ComparedSupplierBid> Bids, Guid? LowestComparableBidId, IReadOnlyList<RfqItemAward>? Awards = null);
