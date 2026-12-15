using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record UpdateBranchCommand(
    Guid Id,
    Guid CompanyId,
    string Name,
    string Address,
    string? Phone,
    string? Email,
    bool IsHeadOffice,
    bool IsActive = true,
    long ExpectedVersion = 0,
    bool UpdateCoordinates = false,
    double? Latitude = null,
    double? Longitude = null);

public sealed record UpdateWarehouseCommand(
    Guid Id,
    Guid BranchId,
    string Name,
    string WarehouseType,
    string Address,
    bool AllowNegativeStock,
    bool IsDefaultReceipt,
    bool IsDefaultIssue,
    bool IsActive = true,
    long ExpectedVersion = 0);

public sealed record UpdateDepartmentCommand(
    Guid Id,
    Guid CompanyId,
    Guid? BranchId,
    string Name,
    string? InternalNote,
    bool IsActive = true,
    long ExpectedVersion = 0);

public sealed record UpdateBusinessPartnerCommand(
    Guid Id,
    long ExpectedVersion,
    string Name,
    string PartnerType,
    string? TaxId,
    string? Phone,
    string? Email,
    string? Address,
    bool IsActive = true,
    string? CustomDataPatch = null);

public sealed record CreateBusinessPartnerCommand(
    Guid RequestId, string Name, string PartnerType, string? TaxId,
    string? Phone, string? Email, string? Address, bool IsActive = true,
    string? CustomDataPatch = null);

public sealed record UpdateProductCommand(
    Guid Id,
    long ExpectedVersion,
    string Name,
    Guid CategoryId,
    Guid BrandId,
    Guid ProductTypeMasterId,
    Guid BaseUomId,
    string ProductType,
    string TrackingType,
    string ValuationMethod,
    string PickingStrategy,
    string? Description,
    decimal UnitPrice,
    bool IsSellable,
    bool IsPurchasable,
    bool IsInventoryItem,
    bool IsActive = true,
    string? CustomDataPatch = null);

public sealed record UpdatePaymentMethodCommand(
    Guid Id,
    long ExpectedVersion,
    string? ReferenceCode,
    string Name,
    string MethodType,
    bool SupportsInbound,
    bool SupportsOutbound,
    bool RequiresBankAccount,
    bool RequiresInstrument,
    bool SupportsGateway,
    int ClearingDays,
    bool IsActive,
    string? InternalNote);

public sealed record UpdateProductCatalogCommand(
    string Type,
    Guid Id,
    string Name,
    Guid? RelatedId,
    string? Description,
    string ItemKind,
    bool IsSellable,
    bool IsPurchasable,
    bool IsInventoryItem,
    string? Symbol,
    int DecimalPrecision,
    bool AllowFraction,
    bool IsReference,
    decimal? Factor,
    bool IsActive = true,
    long ExpectedVersion = 0);

public sealed record OperationalMasterResult(
    bool Succeeded,
    Guid? Id,
    string? Code,
    long? Version,
    IReadOnlyList<string>? Errors)
{
    public static OperationalMasterResult Success(
        Guid id,
        string code,
        long? version = null) =>
        new(true, id, code, version, null);

    public static OperationalMasterResult Failure(params string[] errors) =>
        new(false, null, null, null, errors);
}

public interface IOperationalMasterService
{
    Task<OperationalMasterResult> CreateBusinessPartnerAsync(
        CreateBusinessPartnerCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
    Task<OperationalMasterResult> UpdateBranchAsync(
        UpdateBranchCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OperationalMasterResult> UpdateWarehouseAsync(
        UpdateWarehouseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OperationalMasterResult> UpdateDepartmentAsync(
        UpdateDepartmentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OperationalMasterResult> UpdateBusinessPartnerAsync(
        UpdateBusinessPartnerCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OperationalMasterResult> UpdateProductAsync(
        UpdateProductCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OperationalMasterResult> UpdatePaymentMethodAsync(
        UpdatePaymentMethodCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);

    Task<OperationalMasterResult> UpdateProductCatalogAsync(
        UpdateProductCatalogCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}
