using System.Security.Claims;

namespace SOPAPPLICATION.Core;

public sealed record AddQuotationToSalesOrderCommand(
    Guid SalesOrderId,
    Guid QuotationId,
    IReadOnlyDictionary<Guid, decimal> Quantities,
    long BaseVersion);

public sealed record LinkSalesOrdersToPurchaseRequestCommand(
    Guid PurchaseRequestId,
    IReadOnlyCollection<Guid> SalesOrderIds);

public sealed record LinkPurchaseRequestsToPurchaseOrderCommand(
    Guid PurchaseOrderId,
    IReadOnlyCollection<Guid> PurchaseRequestIds);

public sealed record LinkPurchaseOrdersToReceiptCommand(
    Guid PurchaseReceiptId,
    IReadOnlyCollection<Guid> PurchaseOrderIds);

public sealed record LinkPurchaseOrdersToPaymentCommand(
    Guid PaymentId,
    IReadOnlyDictionary<Guid, decimal> PurchaseOrderAllocations);

public sealed record CreateOrderDeliveryCommand(
    IReadOnlyCollection<Guid> SalesOrderIds,
    DateOnly DeliveryDate,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyCollection<CreateOrderDeliveryLineCommand> Lines,
    Guid? CustomerId = null,
    Guid? BranchId = null);

public sealed record CreateOrderDeliveryLineCommand(
    Guid SalesOrderLineId,
    decimal Quantity,
    Guid? ProductId = null);

public sealed record LinkOrderDeliveriesToGoodsIssueCommand(
    Guid SalesGoodsIssueId,
    IReadOnlyCollection<Guid> OrderDeliveryIds);

public sealed record LinkSalesOrdersToPaymentCommand(
    Guid PaymentId,
    IReadOnlyDictionary<Guid, decimal> SalesOrderAllocations);

public sealed record DocumentFlowResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    IReadOnlyList<string>? Errors = null)
{
    public static DocumentFlowResult Success(
        Guid id,
        string? number = null) =>
        new(true, id, number, Array.Empty<string>());

    public static DocumentFlowResult Failure(params string[] errors) =>
        new(false, Errors: errors);
}

public interface IDocumentFlowService
{
    Task<DocumentFlowResult> AddQuotationToSalesOrderAsync(
        AddQuotationToSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> LinkSalesOrdersToPurchaseRequestAsync(
        LinkSalesOrdersToPurchaseRequestCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> LinkPurchaseRequestsToPurchaseOrderAsync(
        LinkPurchaseRequestsToPurchaseOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> LinkPurchaseOrdersToReceiptAsync(
        LinkPurchaseOrdersToReceiptCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> LinkPurchaseOrdersToPaymentAsync(
        LinkPurchaseOrdersToPaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> CreateOrderDeliveryAsync(
        CreateOrderDeliveryCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> LinkOrderDeliveriesToGoodsIssueAsync(
        LinkOrderDeliveriesToGoodsIssueCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<DocumentFlowResult> LinkSalesOrdersToPaymentAsync(
        LinkSalesOrdersToPaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
