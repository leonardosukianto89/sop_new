using System.Security.Claims;

namespace SOPAPPLICATION.Sales;

public sealed record CreateSalesOrderFromQuotationCommand(
    Guid QuotationId,
    DateTime OrderDate,
    Guid? WarehouseId,
    IReadOnlyDictionary<Guid, decimal> Quantities,
    string? Notes,
    string? IdempotencyKey);

public sealed record UpdateSalesOrderDetailsCommand(
    Guid SalesOrderId,
    Guid? SalesPriceListId,
    Guid? PaymentTermId,
    DateTime OrderDate,
    decimal ExchangeRate,
    string? Notes,
    long BaseVersion);

public sealed record UpdateSalesOrderLineWarehouseCommand(
    Guid SalesOrderId,
    Guid SalesOrderLineId,
    Guid WarehouseId,
    long BaseVersion);

public sealed record SubmitSalesOrderCommand(
    Guid SalesOrderId,
    long BaseVersion);

public sealed record ApproveSalesOrderCommand(
    Guid SalesOrderId,
    long BaseVersion);

public sealed record ReserveSalesOrderStockCommand(
    Guid SalesOrderId,
    long BaseVersion);

public sealed record CancelSalesOrderCommand(
    Guid SalesOrderId,
    string Reason,
    long BaseVersion);

public sealed record CloseSalesOrderCommand(
    Guid SalesOrderId,
    string Reason,
    long BaseVersion);

public sealed record CreateSalesGoodsIssueCommand(
    Guid SalesOrderId,
    long BaseVersion,
    DateOnly IssueDate,
    string? Note,
    string? IdempotencyKey,
    IReadOnlyList<CreateSalesGoodsIssueLineCommand> Lines,
    Guid? DeliveryId = null);

public sealed record CreateSalesGoodsIssueLineCommand(
    Guid SalesOrderLineId,
    decimal Quantity,
    IReadOnlyList<Guid>? SerialUnitIds = null);

public sealed record SalesOrderResult(
    bool Succeeded,
    Guid? Id = null,
    string? Number = null,
    long? Version = null,
    IReadOnlyList<string>? Errors = null)
{
    public static SalesOrderResult Success(
        Guid id,
        string number,
        long version) =>
        new(true, id, number, version);

    public static SalesOrderResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface ISalesOrderService
{
    Task<SalesOrderResult> CreateDirectAsync(CreateDirectSalesOrderCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default);

    Task<SalesOrderResult> CreateFromQuotationAsync(
        CreateSalesOrderFromQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> UpdateDetailsAsync(
        UpdateSalesOrderDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> UpdateLineWarehouseAsync(
        UpdateSalesOrderLineWarehouseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> SubmitAsync(
        SubmitSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> ApproveAsync(
        ApproveSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> ReserveAvailableStockAsync(
        ReserveSalesOrderStockCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> CancelAsync(
        CancelSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> CloseAsync(
        CloseSalesOrderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<SalesOrderResult> CreateGoodsIssueAsync(
        CreateSalesGoodsIssueCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
