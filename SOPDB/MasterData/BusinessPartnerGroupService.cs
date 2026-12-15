using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed class BusinessPartnerGroupService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : IBusinessPartnerGroupService
{
    public const string CustomerGroupSequence = "CUSTOMER_GROUP";
    public const string SupplierGroupSequence = "SUPPLIER_GROUP";

    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateBusinessPartnerGroupCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Business Partner Group.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        NormalizedGroup normalized;
        try
        {
            normalized = await NormalizeAsync(
                command.GroupKind,
                command.ReferenceCode,
                command.Name,
                command.SalesPriceListId,
                command.PurchasePriceListId,
                command.PaymentTermId,
                true,
                command.InternalNote,
                null,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var group = new BusinessPartnerGroup
        {
            Code = await codeService.NextCodeAsync(
                normalized.GroupKind == BusinessPartnerGroupKinds.Customer
                    ? CustomerGroupSequence
                    : SupplierGroupSequence,
                normalized.GroupKind == BusinessPartnerGroupKinds.Customer
                    ? "CG"
                    : "SG",
                4),
            ReferenceCode = normalized.ReferenceCode,
            Name = normalized.Name,
            GroupKind = normalized.GroupKind,
            SalesPriceListId = normalized.SalesPriceListId,
            PurchasePriceListId = normalized.PurchasePriceListId,
            PaymentTermId = normalized.PaymentTermId,
            IsActive = true,
            InternalNote = normalized.InternalNote,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.BusinessPartnerGroups.Add(group);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Kode atau Reference Code Business Partner Group sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.BusinessPartnerGroup,
            group.Id.ToString(),
            $"membuat {Label(group.GroupKind)} {group.Code}.",
            after: Snapshot(group),
            cancellationToken: cancellationToken);
        return Success(group.Id, group.Code, group.Version);
    }

    public async Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdateBusinessPartnerGroupCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return Failure("Tidak memiliki akses mengubah Business Partner Group.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        var group = await db.BusinessPartnerGroups.SingleOrDefaultAsync(
            x => x.Id == command.GroupId && !x.IsDeleted,
            cancellationToken);
        if (group is null)
        {
            return Failure("Business Partner Group tidak ditemukan.");
        }
        if (group.Version != command.ExpectedVersion)
        {
            return Failure(
                $"Business Partner Group sudah berubah. Version saat ini {group.Version}.");
        }

        NormalizedGroup normalized;
        try
        {
            normalized = await NormalizeAsync(
                group.GroupKind,
                command.ReferenceCode,
                command.Name,
                command.SalesPriceListId,
                command.PurchasePriceListId,
                command.PaymentTermId,
                command.IsActive,
                command.InternalNote,
                group.Id,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var before = Snapshot(group);
        Apply(group, normalized, actorId.Value);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure("Business Partner Group berubah oleh user lain.");
        }
        catch (DbUpdateException)
        {
            return Failure("Reference Code Business Partner Group sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.BusinessPartnerGroup,
            group.Id.ToString(),
            $"mengubah {Label(group.GroupKind)} {group.Code}.",
            before,
            Snapshot(group),
            cancellationToken: cancellationToken);
        return Success(group.Id, group.Code, group.Version);
    }

    public async Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid groupId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete))
        {
            return Failure("Tidak memiliki akses mengarsipkan Business Partner Group.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var group = await db.BusinessPartnerGroups.SingleOrDefaultAsync(
            x => x.Id == groupId && !x.IsDeleted,
            cancellationToken);
        if (group is null)
        {
            return Failure("Business Partner Group tidak ditemukan.");
        }
        if (group.Version != expectedVersion)
        {
            return Failure(
                $"Business Partner Group sudah berubah. Version saat ini {group.Version}.");
        }
        var blockReason = await MasterArchiveRules.BlockReasonAsync(db, group, cancellationToken);
        if (blockReason is not null) return Failure(blockReason);

        var before = Snapshot(group);
        group.IsDeleted = true;
        group.IsActive = false;
        group.DeletedAt = DateTime.UtcNow;
        group.DeletedBy = actorId.Value;
        group.UpdatedAt = group.DeletedAt.Value;
        group.UpdatedBy = actorId.Value;
        group.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "DELETE",
            PermissionResources.BusinessPartnerGroup,
            group.Id.ToString(),
            $"mengarsipkan {Label(group.GroupKind)} {group.Code}.",
            before,
            Snapshot(group),
            cancellationToken: cancellationToken);
        return Success(group.Id, group.Code, group.Version);
    }

    public async Task<MasterMutationResult> AssignToPartnerAsync(
        ClaimsPrincipal principal,
        AssignBusinessPartnerGroupCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit) ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.BusinessPartner,
                PermissionActions.Edit))
        {
            return Failure("Tidak memiliki akses mengubah assignment group partner.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var partner = await db.BusinessPartners.SingleOrDefaultAsync(
            x => x.Id == command.BusinessPartnerId && x.IsActive,
            cancellationToken);
        if (partner is null)
        {
            return Failure("Business Partner tidak ditemukan.");
        }
        if (partner.Version != command.ExpectedPartnerVersion)
        {
            return Failure(
                $"Business Partner sudah berubah. Version saat ini {partner.Version}.");
        }

        try
        {
            await ValidatePartnerAssignmentAsync(
                partner,
                command.CustomerGroupId,
                command.SupplierGroupId,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var before = new
        {
            partner.CustomerGroupId,
            partner.SupplierGroupId,
            partner.Version
        };
        partner.CustomerGroupId = command.CustomerGroupId;
        partner.SupplierGroupId = command.SupplierGroupId;
        partner.UpdatedAt = DateTime.UtcNow;
        partner.UpdatedBy = actorId.Value;
        partner.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "ASSIGN_GROUP",
            PermissionResources.BusinessPartnerGroup,
            partner.Id.ToString(),
            $"mengubah group assignment Business Partner {partner.Code}.",
            before,
            after: new
            {
                partner.CustomerGroupId,
                partner.SupplierGroupId,
                partner.Version
            },
            cancellationToken: cancellationToken);
        return Success(partner.Id, partner.Code, partner.Version);
    }

    public async Task<BusinessPartnerCommercialDefaultsResult> ResolveDefaultsAsync(
        BusinessPartnerCommercialDefaultsRequest request,
        CancellationToken cancellationToken = default)
    {
        var kind = request.DocumentKind.Trim();
        if (kind is not (PriceListKinds.Sales or PriceListKinds.Purchase))
        {
            return DefaultsFailure(request, "Jenis dokumen harus Sales atau Purchase.");
        }

        var partner = await db.BusinessPartners.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == request.BusinessPartnerId && x.IsActive,
                cancellationToken);
        if (partner is null)
        {
            return DefaultsFailure(request, "Business Partner tidak ditemukan.");
        }
        if (kind == PriceListKinds.Sales &&
            partner.PartnerType is not ("Customer" or "Both"))
        {
            return DefaultsFailure(request, "Business Partner bukan customer.");
        }
        if (kind == PriceListKinds.Purchase &&
            partner.PartnerType is not ("Supplier" or "Both"))
        {
            return DefaultsFailure(request, "Business Partner bukan supplier.");
        }

        var groupId = kind == PriceListKinds.Sales
            ? partner.CustomerGroupId
            : partner.SupplierGroupId;
        if (!groupId.HasValue)
        {
            return DefaultsFailure(
                request,
                kind == PriceListKinds.Sales
                    ? "Customer Group belum di-assign."
                    : "Supplier Group belum di-assign.");
        }

        var group = await db.BusinessPartnerGroups.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == groupId.Value &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
        if (group is null)
        {
            return DefaultsFailure(request, "Business Partner Group tidak aktif.");
        }

        SalesPriceList? salesPriceList = null;
        PurchasePriceList? purchasePriceList = null;
        if (kind == PriceListKinds.Sales)
        {
            salesPriceList = group.SalesPriceListId.HasValue
                ? await db.SalesPriceLists.AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == group.SalesPriceListId.Value &&
                             x.IsActive &&
                             !x.IsDeleted,
                        cancellationToken)
                : null;
            if (salesPriceList is null)
            {
                return DefaultsFailure(request, "Sales Price List group tidak aktif.");
            }
        }
        else
        {
            purchasePriceList = group.PurchasePriceListId.HasValue
                ? await db.PurchasePriceLists.AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == group.PurchasePriceListId.Value &&
                             x.IsActive &&
                             !x.IsDeleted,
                        cancellationToken)
                : null;
            if (purchasePriceList is null)
            {
                return DefaultsFailure(request, "Purchase Price List group tidak aktif.");
            }
        }

        PaymentTerm? paymentTerm = null;
        if (group.PaymentTermId.HasValue)
        {
            paymentTerm = await db.PaymentTerms.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == group.PaymentTermId.Value &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken);
            if (paymentTerm is null ||
                !PaymentTermAppliesTo.Supports(paymentTerm.AppliesTo, kind))
            {
                return DefaultsFailure(request, "Payment Term group tidak aktif atau tidak cocok.");
            }
        }

        return new BusinessPartnerCommercialDefaultsResult(
            true,
            partner.Id,
            kind,
            group.Id,
            group.Code,
            group.Name,
            salesPriceList?.Id,
            salesPriceList?.Code,
            purchasePriceList?.Id,
            purchasePriceList?.Code,
            paymentTerm?.Id,
            paymentTerm?.Code,
            null);
    }

    private async Task<NormalizedGroup> NormalizeAsync(
        string groupKind,
        string? referenceCode,
        string name,
        Guid? salesPriceListId,
        Guid? purchasePriceListId,
        Guid? paymentTermId,
        bool isActive,
        string? internalNote,
        Guid? currentId,
        CancellationToken cancellationToken)
    {
        var kind = groupKind.Trim();
        if (!BusinessPartnerGroupKinds.IsValid(kind))
        {
            throw new InvalidOperationException("Jenis group harus Customer atau Supplier.");
        }
        var normalizedReference = NormalizeOptional(referenceCode, 100);
        var normalizedName = Required(name, "Nama group", 150);
        var normalizedNote = NormalizeOptional(internalNote, 1000);

        if (kind == BusinessPartnerGroupKinds.Customer)
        {
            if (!salesPriceListId.HasValue)
            {
                throw new InvalidOperationException("Customer Group wajib memiliki Sales Price List.");
            }
            if (purchasePriceListId.HasValue)
            {
                throw new InvalidOperationException("Customer Group tidak boleh memiliki Purchase Price List.");
            }
            if (!await db.SalesPriceLists.AsNoTracking().AnyAsync(
                    x => x.Id == salesPriceListId.Value &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken))
            {
                throw new InvalidOperationException("Sales Price List harus aktif.");
            }
            await ValidatePaymentTermAsync(
                paymentTermId,
                PriceListKinds.Sales,
                cancellationToken);
        }
        else
        {
            if (!purchasePriceListId.HasValue)
            {
                throw new InvalidOperationException("Supplier Group wajib memiliki Purchase Price List.");
            }
            if (salesPriceListId.HasValue)
            {
                throw new InvalidOperationException("Supplier Group tidak boleh memiliki Sales Price List.");
            }
            if (!await db.PurchasePriceLists.AsNoTracking().AnyAsync(
                    x => x.Id == purchasePriceListId.Value &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken))
            {
                throw new InvalidOperationException("Purchase Price List harus aktif.");
            }
            await ValidatePaymentTermAsync(
                paymentTermId,
                PriceListKinds.Purchase,
                cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(normalizedReference) &&
            await db.BusinessPartnerGroups.AsNoTracking().AnyAsync(
                x => x.Id != currentId &&
                     !x.IsDeleted &&
                     x.ReferenceCode == normalizedReference,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Reference Code Business Partner Group sudah digunakan.");
        }

        return new NormalizedGroup(
            kind,
            normalizedReference,
            normalizedName,
            salesPriceListId,
            purchasePriceListId,
            paymentTermId,
            isActive,
            normalizedNote);
    }

    private async Task ValidatePaymentTermAsync(
        Guid? paymentTermId,
        string documentKind,
        CancellationToken cancellationToken)
    {
        if (!paymentTermId.HasValue)
        {
            return;
        }
        var paymentTerm = await db.PaymentTerms.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == paymentTermId.Value &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
        if (paymentTerm is null)
        {
            throw new InvalidOperationException("Payment Term harus aktif.");
        }
        if (!PaymentTermAppliesTo.Supports(paymentTerm.AppliesTo, documentKind))
        {
            throw new InvalidOperationException(
                "Payment Term tidak cocok dengan jenis group.");
        }
    }

    private async Task ValidatePartnerAssignmentAsync(
        BusinessPartner partner,
        Guid? customerGroupId,
        Guid? supplierGroupId,
        CancellationToken cancellationToken)
    {
        if (partner.PartnerType is not ("Customer" or "Both") &&
            customerGroupId.HasValue)
        {
            throw new InvalidOperationException(
                "Partner bukan customer sehingga Customer Group harus kosong.");
        }
        if (partner.PartnerType is not ("Supplier" or "Both") &&
            supplierGroupId.HasValue)
        {
            throw new InvalidOperationException(
                "Partner bukan supplier sehingga Supplier Group harus kosong.");
        }

        if (customerGroupId.HasValue &&
            !await db.BusinessPartnerGroups.AsNoTracking().AnyAsync(
                x => x.Id == customerGroupId.Value &&
                     x.GroupKind == BusinessPartnerGroupKinds.Customer &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException("Customer Group tidak aktif.");
        }
        if (supplierGroupId.HasValue &&
            !await db.BusinessPartnerGroups.AsNoTracking().AnyAsync(
                x => x.Id == supplierGroupId.Value &&
                     x.GroupKind == BusinessPartnerGroupKinds.Supplier &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException("Supplier Group tidak aktif.");
        }
    }

    private static void Apply(
        BusinessPartnerGroup group,
        NormalizedGroup normalized,
        Guid actorId)
    {
        group.ReferenceCode = normalized.ReferenceCode;
        group.Name = normalized.Name;
        group.SalesPriceListId = normalized.SalesPriceListId;
        group.PurchasePriceListId = normalized.PurchasePriceListId;
        group.PaymentTermId = normalized.PaymentTermId;
        group.IsActive = normalized.IsActive;
        group.InternalNote = normalized.InternalNote;
        group.UpdatedAt = DateTime.UtcNow;
        group.UpdatedBy = actorId;
        group.Version++;
    }

    private Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.BusinessPartnerGroup,
            action);

    private static string Label(string kind) =>
        kind == BusinessPartnerGroupKinds.Customer
            ? "Customer Group"
            : "Supplier Group";

    private static string Required(string? value, string label, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException($"{label} wajib diisi.");
        }
        if (text.Length > maxLength)
        {
            throw new InvalidOperationException(
                $"{label} maksimal {maxLength} karakter.");
        }
        return text;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        if (text.Length > maxLength)
        {
            throw new InvalidOperationException(
                $"Nilai maksimal {maxLength} karakter.");
        }
        return text;
    }

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var id)
            ? id
            : null;

    private static object Snapshot(BusinessPartnerGroup group) => new
    {
        group.Id,
        group.Code,
        group.ReferenceCode,
        group.Name,
        group.GroupKind,
        group.SalesPriceListId,
        group.PurchasePriceListId,
        group.PaymentTermId,
        group.IsActive,
        group.IsDeleted,
        group.Version
    };

    private static MasterMutationResult Success(
        Guid id,
        string? code,
        long? version) => new(true, id, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    private static BusinessPartnerCommercialDefaultsResult DefaultsFailure(
        BusinessPartnerCommercialDefaultsRequest request,
        string error) =>
        new(
            false,
            request.BusinessPartnerId,
            request.DocumentKind,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            error);

    private sealed record NormalizedGroup(
        string GroupKind,
        string? ReferenceCode,
        string Name,
        Guid? SalesPriceListId,
        Guid? PurchasePriceListId,
        Guid? PaymentTermId,
        bool IsActive,
        string? InternalNote);
}
