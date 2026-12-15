using System.Security.Claims;

namespace SOPAPPLICATION.Integration;

public sealed record IntegrationTransactionCreateCommand(
    string DocumentType,
    string IdempotencyKey,
    string? Fields,
    string? Direction,
    Guid? BranchId,
    Guid? BusinessPartnerId,
    Guid? CurrencyId,
    Guid? PaymentMethodId,
    Guid? CashBankAccountId,
    Guid? PartnerBankAccountId,
    DateOnly? TransactionDate,
    DateOnly? ValueDate,
    decimal? Amount,
    decimal? ExchangeRateSnapshot,
    string? ReferenceNumber,
    string? Note,
    Guid? DepartmentId,
    Guid? WarehouseId,
    Guid? RequesterUserId,
    DateOnly? RequestDate,
    DateOnly? RequiredDate,
    string? SourceType,
    string? SourceReference,
    Guid? OpportunityId = null,
    Guid? SalesPriceListId = null,
    Guid? PaymentTermId = null,
    DateTime? QuotationDate = null,
    DateTime? ValidUntil = null,
    decimal? ExchangeRate = null,
    string? Notes = null,
    string? TermsAndConditions = null,
    Guid? QuotationId = null,
    DateTime? OrderDate = null,
    IReadOnlyDictionary<Guid, decimal>? Quantities = null,
    DateOnly? InvoiceDate = null,
    DateOnly? DueDate = null,
    decimal? FreightAmount = null,
    Guid? PurchaseRequestId = null,
    Guid? SupplierId = null,
    Guid? PurchaseOrderId = null,
    DateOnly? PurchaseOrderDate = null,
    string? ReceiptType = null,
    DateOnly? ReceiptDate = null,
    string? SupplierInvoiceNumber = null,
    IReadOnlyDictionary<Guid, decimal>? UnitPrices = null,
    IReadOnlyDictionary<Guid, decimal>? UnitCosts = null,
    IReadOnlyDictionary<Guid, decimal>? DiscountAmounts = null,
    IReadOnlyDictionary<Guid, decimal>? TaxAmounts = null,
    IReadOnlyDictionary<Guid, decimal>? AcceptedQuantities = null,
    IReadOnlyDictionary<Guid, decimal>? RejectedQuantities = null,
    IReadOnlyDictionary<Guid, Guid>? PurchaseReceiptLineIds = null);

public sealed record IntegrationTransactionCreateResult(
    bool Succeeded,
    int StatusCode,
    string? Resource,
    Guid? Id,
    string? Number,
    string? ErrorCode,
    string? ErrorMessage,
    IReadOnlyDictionary<string, object?>? Payload,
    long? Version)
{
    public static IntegrationTransactionCreateResult Success(
        string resource,
        Guid id,
        string? number,
        IReadOnlyDictionary<string, object?> payload,
        long? version) =>
        new(true, 201, resource, id, number, null, null, payload, version);

    public static IntegrationTransactionCreateResult Failure(
        int statusCode,
        string? resource,
        string errorCode,
        string errorMessage) =>
        new(false, statusCode, resource, null, null, errorCode, errorMessage, null, null);
}

public interface IIntegrationTransactionCreateService
{
    Task<IntegrationTransactionCreateResult> CreateAsync(
        IntegrationTransactionCreateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
