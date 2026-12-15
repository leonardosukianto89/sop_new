using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed partial class PriceListService : IPriceListService
{
    private readonly ApplicationDbContext db;
    private readonly IPermissionChecker permissionChecker;
    private readonly MasterCodeService codeService;
    private readonly AuditService audit;

    public PriceListService(
        ApplicationDbContext db,
        IPermissionChecker permissionChecker,
        MasterCodeService codeService,
        AuditService audit)
    {
        this.db = db;
        this.permissionChecker = permissionChecker;
        this.codeService = codeService;
        this.audit = audit;
    }

    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreatePriceListCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Create))
        {
            return Failure($"Tidak memiliki akses membuat {Label(kind)}.");
        }

        var normalized = NormalizeHeader(
            command.ReferenceCode,
            command.Name,
            command.CurrencyId,
            command.BranchId,
            command.TaxInclusive,
            true,
            command.InternalNote);
        var validation = await ValidateHeaderAsync(
            kind,
            normalized,
            null,
            cancellationToken);
        if (validation is not null) return Failure(validation);

        var actorId = RequiredActorId(principal);
        var now = DateTime.UtcNow;
        var resource = Resource(kind);
        var code = await codeService.NextCodeAsync(
            resource,
            kind == PriceListKinds.Sales ? "SPL" : "PPL",
            4);
        Guid entityId;
        object snapshot;
        if (kind == PriceListKinds.Sales)
        {
            var entity = new SalesPriceList
            {
                Code = code,
                ReferenceCode = normalized.ReferenceCode,
                Name = normalized.Name,
                CurrencyId = normalized.CurrencyId,
                BranchId = normalized.BranchId,
                TaxInclusive = normalized.TaxInclusive,
                IsActive = true,
                InternalNote = normalized.InternalNote,
                CreatedAt = now,
                CreatedBy = actorId,
                UpdatedAt = now,
                UpdatedBy = actorId
            };
            db.SalesPriceLists.Add(entity);
            entityId = entity.Id;
            snapshot = Snapshot(entity);
        }
        else
        {
            var entity = new PurchasePriceList
            {
                Code = code,
                ReferenceCode = normalized.ReferenceCode,
                Name = normalized.Name,
                CurrencyId = normalized.CurrencyId,
                BranchId = normalized.BranchId,
                TaxInclusive = normalized.TaxInclusive,
                IsActive = true,
                InternalNote = normalized.InternalNote,
                CreatedAt = now,
                CreatedBy = actorId,
                UpdatedAt = now,
                UpdatedBy = actorId
            };
            db.PurchasePriceLists.Add(entity);
            entityId = entity.Id;
            snapshot = Snapshot(entity);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                $"Kode atau Reference Code {Label(kind)} sudah digunakan.");
        }
        await audit.WriteAsync(
            principal,
            "CREATE",
            resource,
            entityId.ToString(),
            $"membuat {Label(kind)} {code}.",
            after: snapshot,
            cancellationToken: cancellationToken);
        return Success(entityId, code, 1);
    }

    public async Task<MasterMutationResult> UpdateAsync(
        ClaimsPrincipal principal,
        UpdatePriceListCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure($"Tidak memiliki akses mengubah {Label(kind)}.");
        }

        var normalized = NormalizeHeader(
            command.ReferenceCode,
            command.Name,
            command.CurrencyId,
            command.BranchId,
            command.TaxInclusive,
            command.IsActive,
            command.InternalNote);
        var validation = await ValidateHeaderAsync(
            kind,
            normalized,
            command.PriceListId,
            cancellationToken);
        if (validation is not null) return Failure(validation);

        var actorId = RequiredActorId(principal);
        object before;
        object after;
        string code;
        long version;
        if (kind == PriceListKinds.Sales)
        {
            var entity = await db.SalesPriceLists.SingleOrDefaultAsync(
                x => x.Id == command.PriceListId && !x.IsDeleted,
                cancellationToken);
            if (entity is null) return Failure("Sales Price List tidak ditemukan.");
            if (entity.Version != command.ExpectedVersion)
            {
                return Stale(Label(kind), entity.Version);
            }

            before = Snapshot(entity);
            Apply(entity, normalized, actorId);
            code = entity.Code;
            version = entity.Version;
            after = Snapshot(entity);
        }
        else
        {
            var entity = await db.PurchasePriceLists.SingleOrDefaultAsync(
                x => x.Id == command.PriceListId && !x.IsDeleted,
                cancellationToken);
            if (entity is null) return Failure("Purchase Price List tidak ditemukan.");
            if (entity.Version != command.ExpectedVersion)
            {
                return Stale(Label(kind), entity.Version);
            }

            before = Snapshot(entity);
            Apply(entity, normalized, actorId);
            code = entity.Code;
            version = entity.Version;
            after = Snapshot(entity);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure($"{Label(kind)} berubah oleh user lain.");
        }
        catch (DbUpdateException)
        {
            return Failure(
                $"Reference Code {Label(kind)} sudah digunakan.");
        }
        await audit.WriteAsync(
            principal,
            "UPDATE",
            Resource(kind),
            command.PriceListId.ToString(),
            $"mengubah {Label(kind)} {code}.",
            before,
            after,
            cancellationToken: cancellationToken);
        return Success(command.PriceListId, code, version);
    }

    public async Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        string kind,
        Guid priceListId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        kind = NormalizeKind(kind) ?? string.Empty;
        if (kind.Length == 0) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Delete))
        {
            return Failure($"Tidak memiliki akses menghapus {Label(kind)}.");
        }

        var actorId = RequiredActorId(principal);
        object before;
        object after;
        string code;
        long version;
        if (kind == PriceListKinds.Sales)
        {
            var entity = await db.SalesPriceLists.SingleOrDefaultAsync(
                x => x.Id == priceListId && !x.IsDeleted,
                cancellationToken);
            if (entity is null) return Failure("Sales Price List tidak ditemukan.");
            if (entity.Version != expectedVersion)
            {
                return Stale(Label(kind), entity.Version);
            }
            before = Snapshot(entity);
            SoftDelete(entity, actorId);
            after = Snapshot(entity);
            code = entity.Code;
            version = entity.Version;
        }
        else
        {
            var entity = await db.PurchasePriceLists.SingleOrDefaultAsync(
                x => x.Id == priceListId && !x.IsDeleted,
                cancellationToken);
            if (entity is null) return Failure("Purchase Price List tidak ditemukan.");
            if (entity.Version != expectedVersion)
            {
                return Stale(Label(kind), entity.Version);
            }
            before = Snapshot(entity);
            SoftDelete(entity, actorId);
            after = Snapshot(entity);
            code = entity.Code;
            version = entity.Version;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure($"{Label(kind)} berubah oleh user lain.");
        }
        await audit.WriteAsync(
            principal,
            "DELETE",
            Resource(kind),
            priceListId.ToString(),
            $"menghapus {Label(kind)} {code} secara soft delete.",
            before,
            after,
            cancellationToken: cancellationToken);
        return Success(priceListId, code, version);
    }

    public async Task<MasterMutationResult> CreateVersionAsync(
        ClaimsPrincipal principal,
        CreatePriceListVersionCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure($"Tidak memiliki akses membuat version {Label(kind)}.");
        }
        if (command.ValidFrom > command.ValidTo)
        {
            return Failure("Valid From tidak boleh setelah Valid To.");
        }

        return kind == PriceListKinds.Sales
            ? await CreateSalesVersionAsync(
                principal,
                command,
                cancellationToken)
            : await CreatePurchaseVersionAsync(
                principal,
                command,
                cancellationToken);
    }

    public async Task<MasterMutationResult> UpdateVersionAsync(
        ClaimsPrincipal principal,
        UpdatePriceListVersionCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure($"Tidak memiliki akses mengubah version {Label(kind)}.");
        }
        if (command.ValidFrom > command.ValidTo)
        {
            return Failure("Valid From tidak boleh setelah Valid To.");
        }

        if (kind == PriceListKinds.Sales)
        {
            var version = await db.SalesPriceListVersions.SingleOrDefaultAsync(
                x => x.Id == command.PriceListVersionId,
                cancellationToken);
            if (version is null) return Failure("Version Sales Price List tidak ditemukan.");
            var error = ValidateDraftVersion(
                version.Status,
                version.Version,
                command.ExpectedVersion);
            if (error is not null) return Failure(error);
            var before = Snapshot(version);
            version.ValidFrom = command.ValidFrom;
            version.ValidTo = command.ValidTo;
            version.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                principal,
                "UPDATE_VERSION",
                Resource(kind),
                version.Id.ToString(),
                $"mengubah periode Draft v{version.VersionNo}.",
                before,
                Snapshot(version),
                cancellationToken: cancellationToken);
            return Success(version.Id, $"V{version.VersionNo}", version.Version);
        }
        else
        {
            var version = await db.PurchasePriceListVersions.SingleOrDefaultAsync(
                x => x.Id == command.PriceListVersionId,
                cancellationToken);
            if (version is null) return Failure("Version Purchase Price List tidak ditemukan.");
            var error = ValidateDraftVersion(
                version.Status,
                version.Version,
                command.ExpectedVersion);
            if (error is not null) return Failure(error);
            var before = Snapshot(version);
            version.ValidFrom = command.ValidFrom;
            version.ValidTo = command.ValidTo;
            version.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                principal,
                "UPDATE_VERSION",
                Resource(kind),
                version.Id.ToString(),
                $"mengubah periode Draft v{version.VersionNo}.",
                before,
                Snapshot(version),
                cancellationToken: cancellationToken);
            return Success(version.Id, $"V{version.VersionNo}", version.Version);
        }
    }

    public async Task<MasterMutationResult> PublishVersionAsync(
        ClaimsPrincipal principal,
        PublishPriceListVersionCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Publish))
        {
            return Failure($"Tidak memiliki akses Publish {Label(kind)}.");
        }
        return kind == PriceListKinds.Sales
            ? await PublishSalesVersionAsync(
                principal,
                command,
                cancellationToken)
            : await PublishPurchaseVersionAsync(
                principal,
                command,
                cancellationToken);
    }

    public async Task<MasterMutationResult> CreateItemAsync(
        ClaimsPrincipal principal,
        CreatePriceListItemCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure($"Tidak memiliki akses mengubah item {Label(kind)}.");
        }
        var numericError = ValidateItemNumbers(
            command.MinimumQuantity,
            command.UnitPrice,
            command.ConfirmZeroPrice);
        if (numericError is not null) return Failure(numericError);

        return kind == PriceListKinds.Sales
            ? await CreateSalesItemAsync(
                principal,
                command,
                cancellationToken)
            : await CreatePurchaseItemAsync(
                principal,
                command,
                cancellationToken);
    }

    public async Task<MasterMutationResult> UpdateItemAsync(
        ClaimsPrincipal principal,
        UpdatePriceListItemCommand command,
        CancellationToken cancellationToken = default)
    {
        var kind = NormalizeKind(command.Kind);
        if (kind is null) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure($"Tidak memiliki akses mengubah item {Label(kind)}.");
        }
        var numericError = ValidateItemNumbers(
            command.MinimumQuantity,
            command.UnitPrice,
            command.ConfirmZeroPrice);
        if (numericError is not null) return Failure(numericError);

        return kind == PriceListKinds.Sales
            ? await UpdateSalesItemAsync(
                principal,
                command,
                cancellationToken)
            : await UpdatePurchaseItemAsync(
                principal,
                command,
                cancellationToken);
    }

    public async Task<MasterMutationResult> DeleteItemAsync(
        ClaimsPrincipal principal,
        string kind,
        Guid priceListItemId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        kind = NormalizeKind(kind) ?? string.Empty;
        if (kind.Length == 0) return Failure("Jenis Price List tidak valid.");
        if (!await CanAsync(principal, kind, PermissionActions.Edit))
        {
            return Failure($"Tidak memiliki akses menghapus item {Label(kind)}.");
        }

        var actorId = RequiredActorId(principal);
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        if (kind == PriceListKinds.Sales)
        {
            var item = await db.SalesPriceListItems.SingleOrDefaultAsync(
                x => x.Id == priceListItemId,
                cancellationToken);
            if (item is null) return Failure("Item Sales Price List tidak ditemukan.");
            if (item.Version != expectedVersion)
            {
                return Stale("Item Sales Price List", item.Version);
            }
            var version = await db.SalesPriceListVersions
                .SingleAsync(
                    x => x.Id == item.SalesPriceListVersionId,
                    cancellationToken);
            if (version.Status != PriceListVersionStatuses.Draft)
            {
                return Failure("Item Published/Superseded bersifat immutable.");
            }
            var before = Snapshot(item);
            item.IsDeleted = true;
            item.DeletedAt = item.UpdatedAt = DateTime.UtcNow;
            item.DeletedBy = item.UpdatedBy = actorId;
            item.ArchiveKey = item.Id;
            item.Version++;
            version.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                principal,
                "DELETE_ITEM",
                Resource(kind),
                item.Id.ToString(),
                $"menghapus item Draft Sales Price List v{version.VersionNo}.",
                before,
                Snapshot(item),
                cancellationToken: cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return Success(item.Id, null, null);
        }
        else
        {
            var item = await db.PurchasePriceListItems.SingleOrDefaultAsync(
                x => x.Id == priceListItemId,
                cancellationToken);
            if (item is null) return Failure("Item Purchase Price List tidak ditemukan.");
            if (item.Version != expectedVersion)
            {
                return Stale("Item Purchase Price List", item.Version);
            }
            var version = await db.PurchasePriceListVersions
                .SingleAsync(
                    x => x.Id == item.PurchasePriceListVersionId,
                    cancellationToken);
            if (version.Status != PriceListVersionStatuses.Draft)
            {
                return Failure("Item Published/Superseded bersifat immutable.");
            }
            var before = Snapshot(item);
            item.IsDeleted = true;
            item.DeletedAt = item.UpdatedAt = DateTime.UtcNow;
            item.DeletedBy = item.UpdatedBy = actorId;
            item.ArchiveKey = item.Id;
            item.Version++;
            version.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(
                principal,
                "DELETE_ITEM",
                Resource(kind),
                item.Id.ToString(),
                $"menghapus item Draft Purchase Price List v{version.VersionNo}.",
                before,
                Snapshot(item),
                cancellationToken: cancellationToken);
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
            return Success(item.Id, null, null);
        }
    }

    public async Task<PriceListResolution> ResolveSalesPriceAsync(
        Guid salesPriceListId,
        Guid productId,
        Guid unitOfMeasureId,
        decimal quantity,
        DateOnly documentDate,
        CancellationToken cancellationToken = default)
    {
        if (quantity < 0)
        {
            return ResolutionFailure("Quantity tidak boleh negatif.");
        }
        var header = await db.SalesPriceLists.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == salesPriceListId &&
                    x.IsActive &&
                    !x.IsDeleted,
                cancellationToken);
        if (header is null)
        {
            return ResolutionFailure(
                "Sales Price List tidak aktif atau tidak ditemukan.");
        }
        var version = await db.SalesPriceListVersions.AsNoTracking()
            .Where(x =>
                x.SalesPriceListId == header.Id &&
                x.Status == PriceListVersionStatuses.Published &&
                x.ValidFrom <= documentDate &&
                x.ValidTo >= documentDate)
            .OrderByDescending(x => x.VersionNo)
            .FirstOrDefaultAsync(cancellationToken);
        if (version is null)
        {
            return ResolutionFailure(
                $"Tidak ada Published version {header.Code} untuk tanggal {documentDate:yyyy-MM-dd}.",
                header);
        }
        var item = await db.SalesPriceListItems.AsNoTracking()
            .Where(x =>
                x.SalesPriceListVersionId == version.Id &&
                x.ProductId == productId &&
                x.UnitOfMeasureId == unitOfMeasureId &&
                x.MinimumQuantity <= quantity)
            .OrderByDescending(x => x.MinimumQuantity)
            .FirstOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            var productCode = await db.Products.AsNoTracking()
                .Where(x => x.Id == productId)
                .Select(x => x.Code)
                .SingleOrDefaultAsync(cancellationToken) ?? productId.ToString();
            var uomCode = await db.UnitsOfMeasure.AsNoTracking()
                .Where(x => x.Id == unitOfMeasureId)
                .Select(x => x.Code)
                .SingleOrDefaultAsync(cancellationToken) ??
                unitOfMeasureId.ToString();
            return ResolutionFailure(
                $"Harga Sales tidak ditemukan untuk SKU {productCode}, UOM {uomCode}, " +
                $"Price List {header.Code} v{version.VersionNo}, quantity " +
                $"{quantity.ToString(CultureInfo.InvariantCulture)}, tanggal " +
                $"{documentDate:yyyy-MM-dd}.",
                header,
                version.Id);
        }
        return new PriceListResolution(
            true,
            header.Id,
            version.Id,
            item.Id,
            header.CurrencyId,
            header.TaxInclusive,
            item.UnitPrice,
            null);
    }

    public async Task<PriceListResolution> ResolvePurchasePriceAsync(
        Guid purchasePriceListId,
        Guid productSupplierId,
        Guid unitOfMeasureId,
        decimal quantity,
        DateOnly documentDate,
        CancellationToken cancellationToken = default)
    {
        if (quantity < 0)
        {
            return ResolutionFailure("Quantity tidak boleh negatif.");
        }
        var header = await db.PurchasePriceLists.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == purchasePriceListId &&
                    x.IsActive &&
                    !x.IsDeleted,
                cancellationToken);
        if (header is null)
        {
            return ResolutionFailure(
                "Purchase Price List tidak aktif atau tidak ditemukan.");
        }
        var version = await db.PurchasePriceListVersions.AsNoTracking()
            .Where(x =>
                x.PurchasePriceListId == header.Id &&
                x.Status == PriceListVersionStatuses.Published &&
                x.ValidFrom <= documentDate &&
                x.ValidTo >= documentDate)
            .OrderByDescending(x => x.VersionNo)
            .FirstOrDefaultAsync(cancellationToken);
        if (version is null)
        {
            return ResolutionFailure(
                $"Tidak ada Published version {header.Code} untuk tanggal {documentDate:yyyy-MM-dd}.",
                header);
        }
        var item = await db.PurchasePriceListItems.AsNoTracking()
            .Where(x =>
                x.PurchasePriceListVersionId == version.Id &&
                x.ProductSupplierId == productSupplierId &&
                x.UnitOfMeasureId == unitOfMeasureId &&
                x.MinimumQuantity <= quantity)
            .OrderByDescending(x => x.MinimumQuantity)
            .FirstOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            return ResolutionFailure(
                $"Reference Purchase Price tidak ditemukan untuk Supplier-Product " +
                $"{productSupplierId}, UOM {unitOfMeasureId}, Price List " +
                $"{header.Code} v{version.VersionNo}, quantity " +
                $"{quantity.ToString(CultureInfo.InvariantCulture)}, tanggal " +
                $"{documentDate:yyyy-MM-dd}. RFQ tetap dapat dibuat tanpa reference price.",
                header,
                version.Id);
        }
        return new PriceListResolution(
            true,
            header.Id,
            version.Id,
            item.Id,
            header.CurrencyId,
            header.TaxInclusive,
            item.UnitPrice,
            null);
    }

    private async Task<MasterMutationResult> CreateSalesVersionAsync(
        ClaimsPrincipal principal,
        CreatePriceListVersionCommand command,
        CancellationToken cancellationToken)
    {
        var header = await db.SalesPriceLists.SingleOrDefaultAsync(
            x => x.Id == command.PriceListId &&
                x.IsActive &&
                !x.IsDeleted,
            cancellationToken);
        if (header is null)
        {
            return Failure("Sales Price List aktif tidak ditemukan.");
        }
        SalesPriceListVersion? source = null;
        if (command.SourceVersionId.HasValue)
        {
            source = await db.SalesPriceListVersions.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.SourceVersionId.Value &&
                        x.SalesPriceListId == header.Id,
                    cancellationToken);
            if (source is null)
            {
                return Failure("Source version tidak ditemukan pada Price List ini.");
            }
            if (source.Status != PriceListVersionStatuses.Published)
            {
                return Failure("Source version untuk koreksi harus Published.");
            }
            var correctionExists = await db.SalesPriceListVersions.AsNoTracking()
                .AnyAsync(
                    x => x.SalesPriceListId == header.Id &&
                        x.SupersedesVersionId == source.Id &&
                        x.Status == PriceListVersionStatuses.Draft,
                    cancellationToken);
            if (correctionExists)
            {
                return Failure(
                    "Source Published sudah memiliki Draft koreksi aktif.");
            }
        }
        var versionNo = (await db.SalesPriceListVersions
                .Where(x => x.SalesPriceListId == header.Id)
                .MaxAsync(x => (int?)x.VersionNo, cancellationToken) ?? 0) + 1;
        var actorId = RequiredActorId(principal);
        var version = new SalesPriceListVersion
        {
            SalesPriceListId = header.Id,
            VersionNo = versionNo,
            ValidFrom = command.ValidFrom,
            ValidTo = command.ValidTo,
            Status = PriceListVersionStatuses.Draft,
            SupersedesVersionId = source?.Id,
            CreatedBy = actorId
        };
        db.SalesPriceListVersions.Add(version);
        if (source is not null)
        {
            var sourceItems = await db.SalesPriceListItems.AsNoTracking()
                .Where(x => x.SalesPriceListVersionId == source.Id)
                .ToListAsync(cancellationToken);
            db.SalesPriceListItems.AddRange(sourceItems.Select(item =>
                new SalesPriceListItem
                {
                    SalesPriceListVersionId = version.Id,
                    ProductId = item.ProductId,
                    UnitOfMeasureId = item.UnitOfMeasureId,
                    MinimumQuantity = item.MinimumQuantity,
                    UnitPrice = item.UnitPrice,
                    InternalNote = item.InternalNote,
                    CreatedBy = actorId,
                    UpdatedBy = actorId
                }));
        }
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "CREATE_VERSION",
            Resource(PriceListKinds.Sales),
            version.Id.ToString(),
            $"membuat Draft {header.Code} v{version.VersionNo}" +
            (source is null ? "." : $" dari v{source.VersionNo}."),
            after: Snapshot(version),
            cancellationToken: cancellationToken);
        return Success(version.Id, $"V{version.VersionNo}", version.Version);
    }

    private async Task<MasterMutationResult> CreatePurchaseVersionAsync(
        ClaimsPrincipal principal,
        CreatePriceListVersionCommand command,
        CancellationToken cancellationToken)
    {
        var header = await db.PurchasePriceLists.SingleOrDefaultAsync(
            x => x.Id == command.PriceListId &&
                x.IsActive &&
                !x.IsDeleted,
            cancellationToken);
        if (header is null)
        {
            return Failure("Purchase Price List aktif tidak ditemukan.");
        }
        PurchasePriceListVersion? source = null;
        if (command.SourceVersionId.HasValue)
        {
            source = await db.PurchasePriceListVersions.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.SourceVersionId.Value &&
                        x.PurchasePriceListId == header.Id,
                    cancellationToken);
            if (source is null)
            {
                return Failure("Source version tidak ditemukan pada Price List ini.");
            }
            if (source.Status != PriceListVersionStatuses.Published)
            {
                return Failure("Source version untuk koreksi harus Published.");
            }
            var correctionExists = await db.PurchasePriceListVersions.AsNoTracking()
                .AnyAsync(
                    x => x.PurchasePriceListId == header.Id &&
                        x.SupersedesVersionId == source.Id &&
                        x.Status == PriceListVersionStatuses.Draft,
                    cancellationToken);
            if (correctionExists)
            {
                return Failure(
                    "Source Published sudah memiliki Draft koreksi aktif.");
            }
        }
        var versionNo = (await db.PurchasePriceListVersions
                .Where(x => x.PurchasePriceListId == header.Id)
                .MaxAsync(x => (int?)x.VersionNo, cancellationToken) ?? 0) + 1;
        var actorId = RequiredActorId(principal);
        var version = new PurchasePriceListVersion
        {
            PurchasePriceListId = header.Id,
            VersionNo = versionNo,
            ValidFrom = command.ValidFrom,
            ValidTo = command.ValidTo,
            Status = PriceListVersionStatuses.Draft,
            SupersedesVersionId = source?.Id,
            CreatedBy = actorId
        };
        db.PurchasePriceListVersions.Add(version);
        if (source is not null)
        {
            var sourceItems = await db.PurchasePriceListItems.AsNoTracking()
                .Where(x => x.PurchasePriceListVersionId == source.Id)
                .ToListAsync(cancellationToken);
            db.PurchasePriceListItems.AddRange(sourceItems.Select(item =>
                new PurchasePriceListItem
                {
                    PurchasePriceListVersionId = version.Id,
                    ProductSupplierId = item.ProductSupplierId,
                    UnitOfMeasureId = item.UnitOfMeasureId,
                    MinimumQuantity = item.MinimumQuantity,
                    UnitPrice = item.UnitPrice,
                    InternalNote = item.InternalNote,
                    CreatedBy = actorId,
                    UpdatedBy = actorId
                }));
        }
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "CREATE_VERSION",
            Resource(PriceListKinds.Purchase),
            version.Id.ToString(),
            $"membuat Draft {header.Code} v{version.VersionNo}" +
            (source is null ? "." : $" dari v{source.VersionNo}."),
            after: Snapshot(version),
            cancellationToken: cancellationToken);
        return Success(version.Id, $"V{version.VersionNo}", version.Version);
    }

    private async Task<MasterMutationResult> PublishSalesVersionAsync(
        ClaimsPrincipal principal,
        PublishPriceListVersionCommand command,
        CancellationToken cancellationToken)
    {
        var version = await db.SalesPriceListVersions.SingleOrDefaultAsync(
            x => x.Id == command.PriceListVersionId,
            cancellationToken);
        if (version is null) return Failure("Version Sales Price List tidak ditemukan.");
        var draftError = ValidateDraftVersion(
            version.Status,
            version.Version,
            command.ExpectedVersion);
        if (draftError is not null) return Failure(draftError);
        var header = await db.SalesPriceLists.SingleAsync(
            x => x.Id == version.SalesPriceListId,
            cancellationToken);
        var headerError = await ValidatePublishHeaderAsync(
            PriceListKinds.Sales,
            header.IsActive,
            header.IsDeleted,
            header.CurrencyId,
            header.BranchId,
            cancellationToken);
        if (headerError is not null) return Failure(headerError);
        var items = await db.SalesPriceListItems
            .Where(x => x.SalesPriceListVersionId == version.Id)
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            return Failure("Draft wajib memiliki minimal satu item sebelum Publish.");
        }
        if (items.Any(x => x.UnitPrice == 0) &&
            !command.ConfirmZeroPrices)
        {
            return Failure(
                "Draft memiliki harga nol. Konfirmasi harga nol sebelum Publish.");
        }

        SalesPriceListVersion? superseded = null;
        if (version.SupersedesVersionId.HasValue)
        {
            superseded = await db.SalesPriceListVersions.SingleOrDefaultAsync(
                x => x.Id == version.SupersedesVersionId.Value &&
                    x.SalesPriceListId == header.Id,
                cancellationToken);
            if (superseded?.Status != PriceListVersionStatuses.Published)
            {
                return Failure("Source koreksi bukan Published version aktif.");
            }
        }
        var overlap = await db.SalesPriceListVersions.AnyAsync(
            x => x.SalesPriceListId == header.Id &&
                x.Status == PriceListVersionStatuses.Published &&
                x.Id != version.SupersedesVersionId &&
                x.ValidFrom <= version.ValidTo &&
                x.ValidTo >= version.ValidFrom,
            cancellationToken);
        if (overlap)
        {
            return Failure(
                "Periode bertumpuk dengan Published version lain. " +
                "Sesuaikan periode atau buat koreksi dari version tersebut.");
        }

        var before = Snapshot(version);
        if (superseded is not null)
        {
            superseded.Status = PriceListVersionStatuses.Superseded;
            superseded.Version++;
        }
        version.Status = PriceListVersionStatuses.Published;
        version.PublishedAt = DateTime.UtcNow;
        version.PublishedBy = RequiredActorId(principal);
        version.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "PUBLISH",
            Resource(PriceListKinds.Sales),
            version.Id.ToString(),
            $"Publish {header.Code} v{version.VersionNo}" +
            (superseded is null
                ? "."
                : $" dan supersede v{superseded.VersionNo}."),
            before,
            Snapshot(version),
            cancellationToken: cancellationToken);
        return Success(version.Id, $"V{version.VersionNo}", version.Version);
    }

    private async Task<MasterMutationResult> PublishPurchaseVersionAsync(
        ClaimsPrincipal principal,
        PublishPriceListVersionCommand command,
        CancellationToken cancellationToken)
    {
        var version = await db.PurchasePriceListVersions.SingleOrDefaultAsync(
            x => x.Id == command.PriceListVersionId,
            cancellationToken);
        if (version is null) return Failure("Version Purchase Price List tidak ditemukan.");
        var draftError = ValidateDraftVersion(
            version.Status,
            version.Version,
            command.ExpectedVersion);
        if (draftError is not null) return Failure(draftError);
        var header = await db.PurchasePriceLists.SingleAsync(
            x => x.Id == version.PurchasePriceListId,
            cancellationToken);
        var headerError = await ValidatePublishHeaderAsync(
            PriceListKinds.Purchase,
            header.IsActive,
            header.IsDeleted,
            header.CurrencyId,
            header.BranchId,
            cancellationToken);
        if (headerError is not null) return Failure(headerError);
        var items = await db.PurchasePriceListItems
            .Where(x => x.PurchasePriceListVersionId == version.Id)
            .ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            return Failure("Draft wajib memiliki minimal satu item sebelum Publish.");
        }
        if (items.Any(x => x.UnitPrice == 0) &&
            !command.ConfirmZeroPrices)
        {
            return Failure(
                "Draft memiliki harga nol. Konfirmasi harga nol sebelum Publish.");
        }

        PurchasePriceListVersion? superseded = null;
        if (version.SupersedesVersionId.HasValue)
        {
            superseded = await db.PurchasePriceListVersions.SingleOrDefaultAsync(
                x => x.Id == version.SupersedesVersionId.Value &&
                    x.PurchasePriceListId == header.Id,
                cancellationToken);
            if (superseded?.Status != PriceListVersionStatuses.Published)
            {
                return Failure("Source koreksi bukan Published version aktif.");
            }
        }
        var overlap = await db.PurchasePriceListVersions.AnyAsync(
            x => x.PurchasePriceListId == header.Id &&
                x.Status == PriceListVersionStatuses.Published &&
                x.Id != version.SupersedesVersionId &&
                x.ValidFrom <= version.ValidTo &&
                x.ValidTo >= version.ValidFrom,
            cancellationToken);
        if (overlap)
        {
            return Failure(
                "Periode bertumpuk dengan Published version lain. " +
                "Sesuaikan periode atau buat koreksi dari version tersebut.");
        }

        var before = Snapshot(version);
        if (superseded is not null)
        {
            superseded.Status = PriceListVersionStatuses.Superseded;
            superseded.Version++;
        }
        version.Status = PriceListVersionStatuses.Published;
        version.PublishedAt = DateTime.UtcNow;
        version.PublishedBy = RequiredActorId(principal);
        version.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "PUBLISH",
            Resource(PriceListKinds.Purchase),
            version.Id.ToString(),
            $"Publish {header.Code} v{version.VersionNo}" +
            (superseded is null
                ? "."
                : $" dan supersede v{superseded.VersionNo}."),
            before,
            Snapshot(version),
            cancellationToken: cancellationToken);
        return Success(version.Id, $"V{version.VersionNo}", version.Version);
    }

    private async Task<MasterMutationResult> CreateSalesItemAsync(
        ClaimsPrincipal principal,
        CreatePriceListItemCommand command,
        CancellationToken cancellationToken)
    {
        if (!command.ProductId.HasValue)
        {
            return Failure("Product wajib dipilih.");
        }
        var version = await db.SalesPriceListVersions.SingleOrDefaultAsync(
            x => x.Id == command.PriceListVersionId,
            cancellationToken);
        if (version?.Status != PriceListVersionStatuses.Draft)
        {
            return Failure("Item hanya dapat ditambah pada Draft version.");
        }
        var relationError = await ValidateSalesRelationAsync(
            command.ProductId.Value,
            command.UnitOfMeasureId,
            cancellationToken);
        if (relationError is not null) return Failure(relationError);
        if (await db.SalesPriceListItems.AnyAsync(
                x => x.SalesPriceListVersionId == version.Id &&
                    x.ProductId == command.ProductId.Value &&
                    x.UnitOfMeasureId == command.UnitOfMeasureId &&
                    x.MinimumQuantity == command.MinimumQuantity,
                cancellationToken))
        {
            return Failure(
                "Tier Product, UOM, dan Minimum Quantity sudah ada pada version ini.");
        }

        var actorId = RequiredActorId(principal);
        var item = new SalesPriceListItem
        {
            SalesPriceListVersionId = version.Id,
            ProductId = command.ProductId.Value,
            UnitOfMeasureId = command.UnitOfMeasureId,
            MinimumQuantity = command.MinimumQuantity,
            UnitPrice = command.UnitPrice,
            InternalNote = Limit(command.InternalNote, 1000),
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.SalesPriceListItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "CREATE_ITEM",
            Resource(PriceListKinds.Sales),
            item.Id.ToString(),
            $"menambah item Sales Price List v{version.VersionNo}.",
            after: Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, null, item.Version);
    }

    private async Task<MasterMutationResult> CreatePurchaseItemAsync(
        ClaimsPrincipal principal,
        CreatePriceListItemCommand command,
        CancellationToken cancellationToken)
    {
        if (!command.ProductSupplierId.HasValue)
        {
            return Failure("Supplier-Product wajib dipilih.");
        }
        var version = await db.PurchasePriceListVersions.SingleOrDefaultAsync(
            x => x.Id == command.PriceListVersionId,
            cancellationToken);
        if (version?.Status != PriceListVersionStatuses.Draft)
        {
            return Failure("Item hanya dapat ditambah pada Draft version.");
        }
        var relationError = await ValidatePurchaseRelationAsync(
            command.ProductSupplierId.Value,
            command.UnitOfMeasureId,
            cancellationToken);
        if (relationError is not null) return Failure(relationError);
        if (await db.PurchasePriceListItems.AnyAsync(
                x => x.PurchasePriceListVersionId == version.Id &&
                    x.ProductSupplierId == command.ProductSupplierId.Value &&
                    x.UnitOfMeasureId == command.UnitOfMeasureId &&
                    x.MinimumQuantity == command.MinimumQuantity,
                cancellationToken))
        {
            return Failure(
                "Tier Supplier-Product, UOM, dan Minimum Quantity sudah ada pada version ini.");
        }

        var actorId = RequiredActorId(principal);
        var item = new PurchasePriceListItem
        {
            PurchasePriceListVersionId = version.Id,
            ProductSupplierId = command.ProductSupplierId.Value,
            UnitOfMeasureId = command.UnitOfMeasureId,
            MinimumQuantity = command.MinimumQuantity,
            UnitPrice = command.UnitPrice,
            InternalNote = Limit(command.InternalNote, 1000),
            CreatedBy = actorId,
            UpdatedBy = actorId
        };
        db.PurchasePriceListItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "CREATE_ITEM",
            Resource(PriceListKinds.Purchase),
            item.Id.ToString(),
            $"menambah item Purchase Price List v{version.VersionNo}.",
            after: Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, null, item.Version);
    }

    private async Task<MasterMutationResult> UpdateSalesItemAsync(
        ClaimsPrincipal principal,
        UpdatePriceListItemCommand command,
        CancellationToken cancellationToken)
    {
        var item = await db.SalesPriceListItems.SingleOrDefaultAsync(
            x => x.Id == command.PriceListItemId,
            cancellationToken);
        if (item is null) return Failure("Item Sales Price List tidak ditemukan.");
        if (item.Version != command.ExpectedVersion)
        {
            return Stale("Item Sales Price List", item.Version);
        }
        var version = await db.SalesPriceListVersions.SingleAsync(
            x => x.Id == item.SalesPriceListVersionId,
            cancellationToken);
        if (version.Status != PriceListVersionStatuses.Draft)
        {
            return Failure("Item Published/Superseded bersifat immutable.");
        }
        if (await db.SalesPriceListItems.AnyAsync(
                x => x.SalesPriceListVersionId == version.Id &&
                    x.ProductId == item.ProductId &&
                    x.UnitOfMeasureId == item.UnitOfMeasureId &&
                    x.MinimumQuantity == command.MinimumQuantity &&
                    x.Id != item.Id,
                cancellationToken))
        {
            return Failure("Minimum Quantity menghasilkan tier duplikat.");
        }
        var before = Snapshot(item);
        item.MinimumQuantity = command.MinimumQuantity;
        item.UnitPrice = command.UnitPrice;
        item.InternalNote = Limit(command.InternalNote, 1000);
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = RequiredActorId(principal);
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "UPDATE_ITEM",
            Resource(PriceListKinds.Sales),
            item.Id.ToString(),
            $"mengubah item Sales Price List v{version.VersionNo}.",
            before,
            Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, null, item.Version);
    }

    private async Task<MasterMutationResult> UpdatePurchaseItemAsync(
        ClaimsPrincipal principal,
        UpdatePriceListItemCommand command,
        CancellationToken cancellationToken)
    {
        var item = await db.PurchasePriceListItems.SingleOrDefaultAsync(
            x => x.Id == command.PriceListItemId,
            cancellationToken);
        if (item is null) return Failure("Item Purchase Price List tidak ditemukan.");
        if (item.Version != command.ExpectedVersion)
        {
            return Stale("Item Purchase Price List", item.Version);
        }
        var version = await db.PurchasePriceListVersions.SingleAsync(
            x => x.Id == item.PurchasePriceListVersionId,
            cancellationToken);
        if (version.Status != PriceListVersionStatuses.Draft)
        {
            return Failure("Item Published/Superseded bersifat immutable.");
        }
        if (await db.PurchasePriceListItems.AnyAsync(
                x => x.PurchasePriceListVersionId == version.Id &&
                    x.ProductSupplierId == item.ProductSupplierId &&
                    x.UnitOfMeasureId == item.UnitOfMeasureId &&
                    x.MinimumQuantity == command.MinimumQuantity &&
                    x.Id != item.Id,
                cancellationToken))
        {
            return Failure("Minimum Quantity menghasilkan tier duplikat.");
        }
        var before = Snapshot(item);
        item.MinimumQuantity = command.MinimumQuantity;
        item.UnitPrice = command.UnitPrice;
        item.InternalNote = Limit(command.InternalNote, 1000);
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = RequiredActorId(principal);
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "UPDATE_ITEM",
            Resource(PriceListKinds.Purchase),
            item.Id.ToString(),
            $"mengubah item Purchase Price List v{version.VersionNo}.",
            before,
            Snapshot(item),
            cancellationToken: cancellationToken);
        return Success(item.Id, null, item.Version);
    }

    private async Task<string?> ValidateHeaderAsync(
        string kind,
        HeaderValues values,
        Guid? existingId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(values.Name))
        {
            return "Nama Price List wajib diisi.";
        }
        var currency = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == values.CurrencyId &&
                    x.IsActive &&
                    !x.IsDeleted,
                cancellationToken);
        if (currency is null)
        {
            return "Currency aktif wajib dipilih.";
        }
        if (kind == PriceListKinds.Sales && !currency.IsSalesEnabled)
        {
            return "Currency tidak diaktifkan untuk proses Sales.";
        }
        if (kind == PriceListKinds.Purchase &&
            !currency.IsPurchaseEnabled)
        {
            return "Currency tidak diaktifkan untuk proses Purchase.";
        }
        if (values.BranchId.HasValue &&
            !await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == values.BranchId.Value && x.IsActive,
                cancellationToken))
        {
            return "Branch aktif wajib dipilih untuk scope Branch-specific.";
        }
        if (!string.IsNullOrWhiteSpace(values.ReferenceCode))
        {
            var duplicate = kind == PriceListKinds.Sales
                ? await db.SalesPriceLists.AsNoTracking().AnyAsync(
                    x => x.ReferenceCode == values.ReferenceCode &&
                        x.Id != existingId,
                    cancellationToken)
                : await db.PurchasePriceLists.AsNoTracking().AnyAsync(
                    x => x.ReferenceCode == values.ReferenceCode &&
                        x.Id != existingId,
                    cancellationToken);
            if (duplicate)
            {
                return "Reference Code sudah digunakan.";
            }
        }
        return null;
    }

    private async Task<string?> ValidatePublishHeaderAsync(
        string kind,
        bool isActive,
        bool isDeleted,
        Guid currencyId,
        Guid? branchId,
        CancellationToken cancellationToken)
    {
        if (!isActive || isDeleted)
        {
            return $"{Label(kind)} tidak aktif dan tidak dapat dipublish.";
        }
        var header = new HeaderValues(
            null,
            "Publish Validation",
            currencyId,
            branchId,
            false,
            true,
            null);
        return await ValidateHeaderAsync(
            kind,
            header,
            null,
            cancellationToken);
    }

    private async Task<string?> ValidateSalesRelationAsync(
        Guid productId,
        Guid unitOfMeasureId,
        CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == productId &&
                    x.IsActive &&
                    x.IsSellable,
                cancellationToken);
        if (product is null)
        {
            return "Product aktif dan sellable wajib dipilih.";
        }
        var validUom = await db.ProductUoms.AsNoTracking().AnyAsync(
            x => x.ProductId == productId &&
                x.UnitOfMeasureId == unitOfMeasureId &&
                x.IsCurrent &&
                x.IsActive &&
                x.IsSalesUom,
            cancellationToken);
        return validUom
            ? null
            : "UOM wajib merupakan Sales Product UOM aktif/current.";
    }

    private async Task<string?> ValidatePurchaseRelationAsync(
        Guid productSupplierId,
        Guid unitOfMeasureId,
        CancellationToken cancellationToken)
    {
        var relation = await db.ProductSuppliers.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == productSupplierId && x.IsActive,
                cancellationToken);
        if (relation is null)
        {
            return "Supplier-Product aktif wajib dipilih.";
        }
        var productValid = await db.Products.AsNoTracking().AnyAsync(
            x => x.Id == relation.ProductId &&
                x.IsActive &&
                x.IsPurchasable,
            cancellationToken);
        var supplierValid = await db.BusinessPartners.AsNoTracking().AnyAsync(
            x => x.Id == relation.BusinessPartnerId &&
                x.IsActive &&
                (x.PartnerType == "Supplier" || x.PartnerType == "Both"),
            cancellationToken);
        var uomValid = await db.ProductUoms.AsNoTracking().AnyAsync(
            x => x.ProductId == relation.ProductId &&
                x.UnitOfMeasureId == unitOfMeasureId &&
                x.IsCurrent &&
                x.IsActive &&
                x.IsPurchaseUom,
            cancellationToken);
        return productValid && supplierValid && uomValid
            ? null
            : "Supplier, Product, dan Purchase Product UOM wajib aktif/current.";
    }

    private static string? ValidateItemNumbers(
        decimal minimumQuantity,
        decimal unitPrice,
        bool confirmZeroPrice)
    {
        if (minimumQuantity < 0)
        {
            return "Minimum Quantity tidak boleh negatif.";
        }
        if (unitPrice < 0)
        {
            return "Unit Price tidak boleh negatif.";
        }
        if (!HasMaximumScale(minimumQuantity, 6) ||
            !HasMaximumScale(unitPrice, 6))
        {
            return "Minimum Quantity dan Unit Price maksimal 6 angka desimal.";
        }
        if (unitPrice == 0 && !confirmZeroPrice)
        {
            return "Harga nol memerlukan konfirmasi eksplisit.";
        }
        return null;
    }

    private static bool HasMaximumScale(decimal value, int maximumScale)
    {
        var bits = decimal.GetBits(value);
        var scale = (bits[3] >> 16) & 0x7F;
        return scale <= maximumScale;
    }

    private static string? ValidateDraftVersion(
        string status,
        long version,
        long expectedVersion)
    {
        if (version != expectedVersion)
        {
            return $"Data version sudah berubah. Version saat ini {version}.";
        }
        return status == PriceListVersionStatuses.Draft
            ? null
            : "Published/Superseded version bersifat immutable.";
    }

    private Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string kind,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            Resource(kind),
            action);

    private static string Resource(string kind) =>
        kind == PriceListKinds.Sales
            ? PermissionResources.SalesPriceList
            : PermissionResources.PurchasePriceList;

    private static string Label(string kind) =>
        kind == PriceListKinds.Sales
            ? "Sales Price List"
            : "Purchase Price List";

    public static string? NormalizeKind(string? kind)
    {
        if (string.Equals(
                kind,
                PriceListKinds.Sales,
                StringComparison.OrdinalIgnoreCase))
        {
            return PriceListKinds.Sales;
        }
        if (string.Equals(
                kind,
                PriceListKinds.Purchase,
                StringComparison.OrdinalIgnoreCase))
        {
            return PriceListKinds.Purchase;
        }
        return null;
    }

    private static HeaderValues NormalizeHeader(
        string? referenceCode,
        string name,
        Guid currencyId,
        Guid? branchId,
        bool taxInclusive,
        bool isActive,
        string? internalNote) =>
        new(
            Limit(referenceCode, 100)?.ToUpperInvariant(),
            Limit(name, 150) ?? string.Empty,
            currencyId,
            branchId,
            taxInclusive,
            isActive,
            Limit(internalNote, 1000));

    private static void Apply(
        SalesPriceList entity,
        HeaderValues values,
        Guid actorId)
    {
        entity.ReferenceCode = values.ReferenceCode;
        entity.Name = values.Name;
        entity.CurrencyId = values.CurrencyId;
        entity.BranchId = values.BranchId;
        entity.TaxInclusive = values.TaxInclusive;
        entity.IsActive = values.IsActive;
        entity.InternalNote = values.InternalNote;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actorId;
        entity.Version++;
    }

    private static void Apply(
        PurchasePriceList entity,
        HeaderValues values,
        Guid actorId)
    {
        entity.ReferenceCode = values.ReferenceCode;
        entity.Name = values.Name;
        entity.CurrencyId = values.CurrencyId;
        entity.BranchId = values.BranchId;
        entity.TaxInclusive = values.TaxInclusive;
        entity.IsActive = values.IsActive;
        entity.InternalNote = values.InternalNote;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actorId;
        entity.Version++;
    }

    private static void SoftDelete(SalesPriceList entity, Guid actorId)
    {
        entity.IsDeleted = true;
        entity.IsActive = false;
        entity.DeletedAt = DateTime.UtcNow;
        entity.DeletedBy = actorId;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actorId;
        entity.Version++;
    }

    private static void SoftDelete(PurchasePriceList entity, Guid actorId)
    {
        entity.IsDeleted = true;
        entity.IsActive = false;
        entity.DeletedAt = DateTime.UtcNow;
        entity.DeletedBy = actorId;
        entity.UpdatedAt = DateTime.UtcNow;
        entity.UpdatedBy = actorId;
        entity.Version++;
    }

    private static object Snapshot(SalesPriceList entity) => new
    {
        entity.Id,
        entity.Code,
        entity.ReferenceCode,
        entity.Name,
        entity.CurrencyId,
        entity.BranchId,
        entity.TaxInclusive,
        entity.IsActive,
        entity.InternalNote,
        entity.IsDeleted,
        entity.Version
    };

    private static object Snapshot(PurchasePriceList entity) => new
    {
        entity.Id,
        entity.Code,
        entity.ReferenceCode,
        entity.Name,
        entity.CurrencyId,
        entity.BranchId,
        entity.TaxInclusive,
        entity.IsActive,
        entity.InternalNote,
        entity.IsDeleted,
        entity.Version
    };

    private static object Snapshot(SalesPriceListVersion entity) => new
    {
        entity.Id,
        entity.SalesPriceListId,
        entity.VersionNo,
        entity.ValidFrom,
        entity.ValidTo,
        entity.Status,
        entity.SupersedesVersionId,
        entity.PublishedAt,
        entity.PublishedBy,
        entity.Version
    };

    private static object Snapshot(PurchasePriceListVersion entity) => new
    {
        entity.Id,
        entity.PurchasePriceListId,
        entity.VersionNo,
        entity.ValidFrom,
        entity.ValidTo,
        entity.Status,
        entity.SupersedesVersionId,
        entity.PublishedAt,
        entity.PublishedBy,
        entity.Version
    };

    private static object Snapshot(SalesPriceListItem entity) => new
    {
        entity.Id,
        entity.SalesPriceListVersionId,
        entity.ProductId,
        entity.UnitOfMeasureId,
        entity.MinimumQuantity,
        entity.UnitPrice,
        entity.InternalNote,
        entity.IsDeleted,
        entity.DeletedAt,
        entity.DeletedBy,
        entity.ArchiveKey,
        entity.Version
    };

    private static object Snapshot(PurchasePriceListItem entity) => new
    {
        entity.Id,
        entity.PurchasePriceListVersionId,
        entity.ProductSupplierId,
        entity.UnitOfMeasureId,
        entity.MinimumQuantity,
        entity.UnitPrice,
        entity.InternalNote,
        entity.IsDeleted,
        entity.DeletedAt,
        entity.DeletedBy,
        entity.ArchiveKey,
        entity.Version
    };

    private static Guid RequiredActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(value, out var actorId))
        {
            throw new InvalidOperationException(
                "Identitas user tidak valid.");
        }
        return actorId;
    }

    private static string? Limit(string? value, int maximumLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= maximumLength
            ? trimmed
            : trimmed[..maximumLength];
    }

    private static MasterMutationResult Success(
        Guid entityId,
        string? code,
        long? version) =>
        new(true, entityId, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    private static MasterMutationResult Stale(
        string label,
        long currentVersion) =>
        Failure(
            $"Data {label} sudah berubah. Version saat ini {currentVersion}.");

    private static PriceListResolution ResolutionFailure(
        string error,
        SalesPriceList? header = null,
        Guid? versionId = null) =>
        new(
            false,
            header?.Id,
            versionId,
            null,
            header?.CurrencyId ?? Guid.Empty,
            header?.TaxInclusive ?? false,
            0,
            error);

    private static PriceListResolution ResolutionFailure(
        string error,
        PurchasePriceList? header,
        Guid? versionId = null) =>
        new(
            false,
            header?.Id,
            versionId,
            null,
            header?.CurrencyId ?? Guid.Empty,
            header?.TaxInclusive ?? false,
            0,
            error);

    private sealed record HeaderValues(
        string? ReferenceCode,
        string Name,
        Guid CurrencyId,
        Guid? BranchId,
        bool TaxInclusive,
        bool IsActive,
        string? InternalNote);
}
