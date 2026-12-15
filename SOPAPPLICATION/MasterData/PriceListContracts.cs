using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreatePriceListCommand(
    string Kind,
    string? ReferenceCode,
    string Name,
    Guid CurrencyId,
    Guid? BranchId,
    bool TaxInclusive,
    string? InternalNote);

public sealed record UpdatePriceListCommand(
    string Kind,
    Guid PriceListId,
    long ExpectedVersion,
    string? ReferenceCode,
    string Name,
    Guid CurrencyId,
    Guid? BranchId,
    bool TaxInclusive,
    bool IsActive,
    string? InternalNote);

public sealed record CreatePriceListVersionCommand(
    string Kind,
    Guid PriceListId,
    DateOnly ValidFrom,
    DateOnly ValidTo,
    Guid? SourceVersionId);

public sealed record UpdatePriceListVersionCommand(
    string Kind,
    Guid PriceListVersionId,
    long ExpectedVersion,
    DateOnly ValidFrom,
    DateOnly ValidTo);

public sealed record PublishPriceListVersionCommand(
    string Kind,
    Guid PriceListVersionId,
    long ExpectedVersion,
    bool ConfirmZeroPrices);

public sealed record CreatePriceListItemCommand(
    string Kind,
    Guid PriceListVersionId,
    Guid? ProductId,
    Guid? ProductSupplierId,
    Guid UnitOfMeasureId,
    decimal MinimumQuantity,
    decimal UnitPrice,
    string? InternalNote,
    bool ConfirmZeroPrice);

public sealed record UpdatePriceListItemCommand(
    string Kind,
    Guid PriceListItemId,
    long ExpectedVersion,
    decimal MinimumQuantity,
    decimal UnitPrice,
    string? InternalNote,
    bool ConfirmZeroPrice);

public sealed record PriceListImportRowResult(
    int RowNumber,
    string? SupplierCode,
    string ProductCode,
    string UomCode,
    decimal? MinimumQuantity,
    decimal? UnitPrice,
    string? InternalNote,
    Guid? ProductId,
    Guid? ProductSupplierId,
    Guid? UnitOfMeasureId,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)
{
    public bool IsValid => Errors.Count == 0;
}

public sealed record PriceListImportPreviewResult(
    bool Succeeded,
    Guid? BatchId,
    long? Version,
    int RowCount,
    int ErrorCount,
    int WarningCount,
    IReadOnlyList<PriceListImportRowResult> Rows,
    string? Error);

public sealed record PriceListResolution(
    bool Succeeded,
    Guid? PriceListId,
    Guid? PriceListVersionId,
    Guid? PriceListItemId,
    Guid CurrencyId,
    bool TaxInclusive,
    decimal UnitPrice,
    string? Error);

public interface IPriceListService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreatePriceListCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdatePriceListCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        string kind,
        Guid priceListId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CreateVersionAsync(
        ClaimsPrincipal principal,
        CreatePriceListVersionCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> UpdateVersionAsync(
        ClaimsPrincipal principal,
        UpdatePriceListVersionCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> PublishVersionAsync(
        ClaimsPrincipal principal,
        PublishPriceListVersionCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CreateItemAsync(
        ClaimsPrincipal principal,
        CreatePriceListItemCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> UpdateItemAsync(
        ClaimsPrincipal principal,
        UpdatePriceListItemCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> DeleteItemAsync(
        ClaimsPrincipal principal,
        string kind,
        Guid priceListItemId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<PriceListImportPreviewResult> PreviewImportAsync(
        ClaimsPrincipal principal,
        string kind,
        Guid priceListVersionId,
        string fileName,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> CommitImportAsync(
        ClaimsPrincipal principal,
        Guid importBatchId,
        long expectedVersion,
        bool confirmZeroPrices,
        CancellationToken cancellationToken = default);

    Task<PriceListResolution> ResolveSalesPriceAsync(
        Guid salesPriceListId,
        Guid productId,
        Guid unitOfMeasureId,
        decimal quantity,
        DateOnly documentDate,
        CancellationToken cancellationToken = default);

    Task<PriceListResolution> ResolvePurchasePriceAsync(
        Guid purchasePriceListId,
        Guid productSupplierId,
        Guid unitOfMeasureId,
        decimal quantity,
        DateOnly documentDate,
        CancellationToken cancellationToken = default);
}
