using System.Security.Claims;

namespace SOPAPPLICATION.MasterData;

public sealed record CreateBusinessPartnerGroupCommand(
    string GroupKind,
    string? ReferenceCode,
    string Name,
    Guid? SalesPriceListId,
    Guid? PurchasePriceListId,
    Guid? PaymentTermId,
    string? InternalNote);

public sealed record UpdateBusinessPartnerGroupCommand(
    Guid GroupId,
    long ExpectedVersion,
    string? ReferenceCode,
    string Name,
    Guid? SalesPriceListId,
    Guid? PurchasePriceListId,
    Guid? PaymentTermId,
    bool IsActive,
    string? InternalNote);

public sealed record AssignBusinessPartnerGroupCommand(
    Guid BusinessPartnerId,
    long ExpectedPartnerVersion,
    Guid? CustomerGroupId,
    Guid? SupplierGroupId);

public sealed record BusinessPartnerCommercialDefaultsRequest(
    Guid BusinessPartnerId,
    string DocumentKind);

public sealed record BusinessPartnerCommercialDefaultsResult(
    bool Succeeded,
    Guid BusinessPartnerId,
    string DocumentKind,
    Guid? GroupId,
    string? GroupCode,
    string? GroupName,
    Guid? SalesPriceListId,
    string? SalesPriceListCode,
    Guid? PurchasePriceListId,
    string? PurchasePriceListCode,
    Guid? PaymentTermId,
    string? PaymentTermCode,
    string? Error);

public interface IBusinessPartnerGroupService
{
    Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateBusinessPartnerGroupCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdateBusinessPartnerGroupCommand command,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid groupId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<MasterMutationResult> AssignToPartnerAsync(
        ClaimsPrincipal principal,
        AssignBusinessPartnerGroupCommand command,
        CancellationToken cancellationToken = default);

    Task<BusinessPartnerCommercialDefaultsResult> ResolveDefaultsAsync(
        BusinessPartnerCommercialDefaultsRequest request,
        CancellationToken cancellationToken = default);
}
