using System.Security.Claims;

namespace SOPAPPLICATION.Purchasing;

public sealed record SupplierRefundSource(
    Guid ReceiptId, Guid ReceiptLineId, string ReceiptNumber, DateOnly ReceiptDate,
    Guid SupplierId, string Supplier, Guid ProductId, string Product, Guid? CompanyId, Guid BranchId, Guid WarehouseId,
    Guid CurrencyId, string Currency, int CurrencyDigits, string Uom, bool IsSerial,
    decimal OriginalUnitPrice, decimal StockQuantity, decimal EligibleQuantity);

public sealed record CreateSupplierRefundCommand(
    Guid RequestId, Guid ReceiptLineId, DateOnly Date, decimal Quantity,
    decimal NewUnitPrice, string? ReferenceNumber, string? Note);

public sealed record ApplySupplierRefundCommand(
    Guid RequestId, Guid RefundId, Guid TargetOpenItemId, DateOnly Date, decimal Amount);

public interface ISupplierRefundService
{
    Task<IReadOnlyList<SupplierRefundSource>> GetSourcesAsync(
        ClaimsPrincipal user, Guid? supplierId = null, Guid? productId = null,
        Guid? receiptLineId = null, CancellationToken token = default);

    Task<PurchasingResult> CreateAsync(
        CreateSupplierRefundCommand command, ClaimsPrincipal user, CancellationToken token = default);

    Task<PurchasingResult> ApplyAsync(
        ApplySupplierRefundCommand command, ClaimsPrincipal user, CancellationToken token = default);
}
