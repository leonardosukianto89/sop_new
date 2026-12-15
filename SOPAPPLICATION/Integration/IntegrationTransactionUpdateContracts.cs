using System.Security.Claims;

namespace SOPAPPLICATION.Integration;

public sealed record IntegrationTransactionUpdateCommand(
    string DocumentType,
    Guid Id,
    long BaseVersion,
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
    DateOnly? InvoiceDate = null,
    DateOnly? DueDate = null,
    decimal? FreightAmount = null,
    Guid? SupplierId = null,
    Guid? PaymentTermId = null,
    DateOnly? PurchaseOrderDate = null,
    string? SupplierInvoiceNumber = null,
    Guid? OpportunityId = null,
    Guid? SalesPriceListId = null,
    DateTime? QuotationDate = null,
    DateTime? ValidUntil = null,
    decimal? ExchangeRate = null,
    string? Notes = null,
    string? TermsAndConditions = null,
    Guid? QuotationId = null,
    DateTime? OrderDate = null);

public sealed record IntegrationTransactionUpdateResult(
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
    public static IntegrationTransactionUpdateResult Success(
        string resource,
        Guid id,
        string? number,
        IReadOnlyDictionary<string, object?> payload,
        long? version) =>
        new(true, 200, resource, id, number, null, null, payload, version);

    public static IntegrationTransactionUpdateResult Failure(
        int statusCode,
        string? resource,
        Guid? id,
        string? number,
        string errorCode,
        string errorMessage,
        long? version = null) =>
        new(false, statusCode, resource, id, number, errorCode, errorMessage, null, version);
}

public interface IIntegrationTransactionUpdateService
{
    Task<IntegrationTransactionUpdateResult> UpdateAsync(
        IntegrationTransactionUpdateCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
