using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Configuration;
using System.Text.Json.Nodes;
using SOPMODEL.Entities.Finance;

namespace SOPDB.MasterData;

public sealed partial class OperationalMasterService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : IOperationalMasterService
{
    public async Task<OperationalMasterResult> UpdateBranchAsync(
        UpdateBranchCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.Branch))
            return Denied();
        var item = await db.Branches.SingleOrDefaultAsync(
            x => x.Id == command.Id, cancellationToken);
        if (item is null) return Missing("Branch");
        if (command.ExpectedVersion > 0 && item.Version != command.ExpectedVersion)
            return Conflict();
        if (item.CompanyId != command.CompanyId)
            return Invalid("Company pada Branch yang sudah tersimpan tidak dapat diubah.");
        if (!await db.Companies.AnyAsync(x => x.Id == item.CompanyId && !x.IsDeleted, cancellationToken))
            return Invalid("Company tidak valid.");
        if (command.IsActive && command.IsHeadOffice && await db.Branches.AnyAsync(
                x => x.Id != command.Id && x.CompanyId == command.CompanyId &&
                     x.IsHeadOffice && x.IsActive, cancellationToken))
            return Invalid("Company sudah mempunyai head office aktif.");
        var errors = ValidateRequired(command.Name, "Nama branch", 200)
            .Concat(ValidateRequired(command.Address, "Alamat branch", 500)).ToArray();
        if (errors.Length > 0) return Invalid(errors);

        if (command.UpdateCoordinates)
        {
            if (!SOPMODEL.Entities.Core.Branch.ValidCoordinates(command.Latitude, command.Longitude))
                return Invalid("Isi latitude dan longitude yang valid, atau kosongkan keduanya.");
            item.Latitude = command.Latitude;
            item.Longitude = command.Longitude;
        }

        item.Name = command.Name.Trim();
        item.Address = command.Address.Trim();
        item.Phone = Clean(command.Phone);
        item.Email = Clean(command.Email);
        item.IsHeadOffice = command.IsHeadOffice;
        item.IsActive = command.IsActive;
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(principal, PermissionResources.Branch, item.Id, item.Code);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public async Task<OperationalMasterResult> UpdateWarehouseAsync(
        UpdateWarehouseCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.Warehouse))
            return Denied();
        var item = await db.Warehouses.SingleOrDefaultAsync(
            x => x.Id == command.Id, cancellationToken);
        if (item is null) return Missing("Warehouse");
        if (command.ExpectedVersion > 0 && item.Version != command.ExpectedVersion)
            return Conflict();
        if (!await db.Branches.AnyAsync(
                x => x.Id == command.BranchId && x.IsActive, cancellationToken))
            return Invalid("Branch tidak valid.");
        var errors = ValidateRequired(command.Name, "Nama warehouse", 200)
            .Concat(ValidateRequired(command.Address, "Alamat warehouse", 500))
            .Concat(ValidateAllowed(command.WarehouseType, "Tipe warehouse", ["Physical", "Transit", "Virtual"]))
            .ToArray();
        if (errors.Length > 0) return Invalid(errors);

        item.BranchId = command.BranchId;
        item.Name = command.Name.Trim();
        item.WarehouseType = command.WarehouseType;
        item.Address = command.Address.Trim();
        item.AllowNegativeStock = command.AllowNegativeStock;
        item.IsDefaultReceipt = command.IsDefaultReceipt;
        item.IsDefaultIssue = command.IsDefaultIssue;
        item.IsActive = command.IsActive;
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(principal, PermissionResources.Warehouse, item.Id, item.Code);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public async Task<OperationalMasterResult> UpdateDepartmentAsync(
        UpdateDepartmentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.Department))
            return Denied();
        var item = await db.Departments.SingleOrDefaultAsync(
            x => x.Id == command.Id, cancellationToken);
        if (item is null) return Missing("Department");
        if (command.ExpectedVersion > 0 && item.Version != command.ExpectedVersion)
            return Conflict();
        if (!await db.Companies.AnyAsync(
                x => x.Id == command.CompanyId && !x.IsDeleted, cancellationToken))
            return Invalid("Company tidak valid.");
        if (command.BranchId.HasValue && !await db.Branches.AnyAsync(
                x => x.Id == command.BranchId && x.CompanyId == command.CompanyId && x.IsActive,
                cancellationToken))
            return Invalid("Branch harus berada pada company yang dipilih.");
        var errors = ValidateRequired(command.Name, "Nama department", 200).ToArray();
        if (errors.Length > 0) return Invalid(errors);

        item.CompanyId = command.CompanyId;
        item.BranchId = command.BranchId;
        item.Name = command.Name.Trim();
        item.InternalNote = Clean(command.InternalNote);
        item.IsActive = command.IsActive;
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(principal, PermissionResources.Department, item.Id, item.Code);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public async Task<OperationalMasterResult> UpdateBusinessPartnerAsync(
        UpdateBusinessPartnerCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.BusinessPartner))
            return Denied();
        using var partnerScope = new RecordCommandScope(db, PermissionResources.BusinessPartner, PermissionActions.Edit);
        var item = await db.BusinessPartners.SingleOrDefaultAsync(
            x => x.Id == command.Id, cancellationToken);
        if (item is null) return Missing("Business Partner");
        if (item.Version != command.ExpectedVersion) return Conflict();
        var errors = ValidatePartner(command.Name, command.PartnerType, command.TaxId, command.Phone, command.Email, command.Address);
        if (errors.Length > 0) return Invalid(errors);
        if (!await CanChangePartnerFieldsAsync(principal, item, command, cancellationToken))
            return Invalid("Satu atau lebih field Business Partner tidak dapat diedit.");

        var customResult = await PartnerCustomFields.PrepareMutationAsync(principal, PermissionResources.BusinessPartner,
            item.Id, command.CustomDataPatch, item.CustomData, command.IsActive, PermissionActions.Edit, cancellationToken);
        if (!customResult.Succeeded) return Invalid(customResult.Errors.ToArray());
        var beforeCustom = item.CustomData;
        item.CustomData = customResult.NormalizedJson;
        item.Name = command.Name.Trim();
        item.PartnerType = command.PartnerType;
        item.TaxId = Clean(command.TaxId);
        item.Phone = Clean(command.Phone);
        item.Email = Clean(command.Email);
        item.Address = Clean(command.Address);
        item.IsActive = command.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        item.Version++;
        await WritePartnerAuditAsync(principal, "UPDATE", item, beforeCustom, cancellationToken);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public async Task<OperationalMasterResult> UpdateProductAsync(
        UpdateProductCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.Product))
            return Denied();
        var item = await db.Products.SingleOrDefaultAsync(
            x => x.Id == command.Id, cancellationToken);
        if (item is null) return Missing("Product");
        if (item.Version != command.ExpectedVersion) return Conflict();
        if (!await db.ProductCategories.AnyAsync(x => x.Id == command.CategoryId && x.IsActive, cancellationToken))
            return Invalid("Product Category tidak valid.");
        if (!await db.ProductBrands.AnyAsync(x => x.Id == command.BrandId && x.IsActive, cancellationToken))
            return Invalid("Brand tidak valid.");
        if (!await db.ProductTypes.AnyAsync(x => x.Id == command.ProductTypeMasterId && x.IsActive, cancellationToken))
            return Invalid("Product Type tidak valid.");
        var unit = await db.UnitsOfMeasure.SingleOrDefaultAsync(
            x => x.Id == command.BaseUomId && x.IsActive, cancellationToken);
        if (unit is null) return Invalid("Base UOM tidak valid.");
        var errors = ValidateRequired(command.Name, "Nama product", 200)
            .Concat(ValidateAllowed(command.ProductType, "Tipe product", ["Stock", "NonStock", "Service"]))
            .Concat(ValidateAllowed(command.TrackingType, "Tracking", ["None", "Lot", "Serial"]))
            .ToList();
        if (command.ProductType != "Stock" && command.TrackingType != "None")
            errors.Add("Product NonStock atau Service harus menggunakan tracking None.");
        if (command.UnitPrice < 0) errors.Add("Harga tidak boleh negatif.");
        if (errors.Count > 0) return Invalid(errors.ToArray());

        var custom = await new CustomFieldRuntimeService(db, new FieldAccessService(db), permissionChecker)
            .PrepareMutationAsync(principal, PermissionResources.Product, item.Id, command.CustomDataPatch,
                item.CustomData, command.IsActive, PermissionActions.Edit, cancellationToken);
        if (!custom.Succeeded) return Invalid(custom.Errors.ToArray());
        var beforeCustom = item.CustomData;
        var beforeDescription = item.Description;
        item.CustomData = custom.NormalizedJson;
        item.Name = command.Name.Trim();
        item.CategoryId = command.CategoryId;
        item.BrandId = command.BrandId;
        item.ProductTypeMasterId = command.ProductTypeMasterId;
        item.ProductType = command.ProductType;
        item.DefaultUom = unit.Code;
        item.TrackingType = command.TrackingType;
        item.ValuationMethod = command.IsInventoryItem ? command.ValuationMethod : "None";
        item.PickingStrategy = command.IsInventoryItem ? command.PickingStrategy : "None";
        item.Description = Clean(command.Description);
        item.UnitPrice = command.UnitPrice;
        item.IsSellable = command.IsSellable;
        item.IsPurchasable = command.IsPurchasable;
        item.IsInventoryItem = command.IsInventoryItem;
        item.IsActive = command.IsActive;
        item.UpdatedAt = DateTime.UtcNow;
        item.Version++;

        var productUoms = await db.ProductUoms
            .Where(x => x.ProductId == item.Id && x.IsCurrent)
            .ToListAsync(cancellationToken);
        foreach (var productUom in productUoms) productUom.IsBaseUom = false;
        var baseUom = productUoms.FirstOrDefault(x => x.UnitOfMeasureId == unit.Id);
        if (baseUom is null)
        {
            baseUom = new SOPMODEL.Entities.MasterData.ProductUom
            {
                ProductId = item.Id,
                UnitOfMeasureId = unit.Id,
                ConversionFactorToBase = 1,
                IsCurrent = true,
                IsActive = true
            };
            db.ProductUoms.Add(baseUom);
        }
        baseUom.IsBaseUom = true;
        baseUom.IsSalesUom = command.IsSellable;
        baseUom.IsPurchaseUom = command.IsPurchasable;
        baseUom.IsInventoryUom = command.IsInventoryItem;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "UPDATE", PermissionResources.Product, item.Id.ToString(),
            $"mengubah Product {item.Code}.",
            before: new { item.Id, item.Code, Version = item.Version - 1, Description = beforeDescription, CustomFields = JsonNode.Parse(beforeCustom) },
            after: new { item.Id, item.Code, item.Version, item.Description, CustomFields = JsonNode.Parse(item.CustomData) },
            cancellationToken: cancellationToken, retainFullPayload: true);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public async Task<OperationalMasterResult> UpdatePaymentMethodAsync(
        UpdatePaymentMethodCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.PaymentMethod))
            return Denied();
        var item = await db.PaymentMethods.SingleOrDefaultAsync(
            x => x.Id == command.Id && !x.IsDeleted, cancellationToken);
        if (item is null) return Missing("Payment Method");
        if (item.Version != command.ExpectedVersion) return Conflict();
        var errors = ValidateRequired(command.Name, "Nama payment method", 200)
            .Concat(ValidateAllowed(command.MethodType, "Tipe method", PaymentMethodTypes.All))
            .ToList();
        if (!command.SupportsInbound && !command.SupportsOutbound)
            errors.Add("Payment Method harus mendukung inbound atau outbound.");
        if (command.ClearingDays is < 0 or > 365)
            errors.Add("Clearing Days harus 0 sampai 365.");
        if (errors.Count > 0) return Invalid(errors.ToArray());

        item.ReferenceCode = Clean(command.ReferenceCode);
        item.Name = command.Name.Trim();
        item.MethodType = command.MethodType;
        item.SupportsInbound = command.SupportsInbound;
        item.SupportsOutbound = command.SupportsOutbound;
        item.RequiresBankAccount = command.RequiresBankAccount;
        item.RequiresInstrument = command.RequiresInstrument;
        item.SupportsGateway = command.SupportsGateway;
        item.ClearingDays = command.ClearingDays;
        item.IsActive = command.IsActive;
        item.InternalNote = Clean(command.InternalNote);
        item.UpdatedAt = DateTime.UtcNow;
        item.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(principal, PermissionResources.PaymentMethod, item.Id, item.Code);
        return OperationalMasterResult.Success(item.Id, item.Code, item.Version);
    }

    public async Task<OperationalMasterResult> UpdateProductCatalogAsync(
        UpdateProductCatalogCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanEditAsync(principal, PermissionResources.Product)) return Denied();
        var nameErrors = ValidateRequired(command.Name, "Nama", 200).ToArray();
        if (nameErrors.Length > 0) return Invalid(nameErrors);

        Guid id;
        string code;
        switch (command.Type)
        {
            case "brand":
                var brand = await db.ProductBrands.SingleOrDefaultAsync(
                    x => x.Id == command.Id, cancellationToken);
                if (brand is null) return Missing("Brand");
                if (command.ExpectedVersion > 0 && brand.Version != command.ExpectedVersion)
                    return Conflict();
                if (command.Description?.Trim().Length > 1000)
                    return Invalid("Deskripsi maksimal 1000 karakter.");
                brand.Name = command.Name.Trim();
                brand.Description = Clean(command.Description);
                brand.IsActive = command.IsActive;
                brand.Version++;
                id = brand.Id; code = brand.Code;
                break;
            case "product-type":
                var productType = await db.ProductTypes.SingleOrDefaultAsync(
                    x => x.Id == command.Id, cancellationToken);
                if (productType is null) return Missing("Product Type");
                if (command.ExpectedVersion > 0 && productType.Version != command.ExpectedVersion)
                    return Conflict();
                if (!new[] { "Stock", "NonStock", "Service", "Bundle" }
                    .Contains(command.ItemKind, StringComparer.Ordinal))
                    return Invalid("Item Kind tidak valid.");
                productType.Name = command.Name.Trim();
                productType.AllowedItemKind = command.ItemKind;
                productType.DefaultSellable = command.IsSellable;
                productType.DefaultPurchasable = command.IsPurchasable;
                productType.DefaultInventoryItem = command.IsInventoryItem;
                productType.IsActive = command.IsActive;
                productType.Version++;
                id = productType.Id; code = productType.Code;
                break;
            case "uom-category":
                var uomCategory = await db.UomCategories.SingleOrDefaultAsync(
                    x => x.Id == command.Id, cancellationToken);
                if (uomCategory is null) return Missing("UOM Category");
                if (command.ExpectedVersion > 0 && uomCategory.Version != command.ExpectedVersion)
                    return Conflict();
                if (command.Name.Trim().Length > 100) return Invalid("Nama maksimal 100 karakter.");
                uomCategory.Name = command.Name.Trim();
                uomCategory.IsActive = command.IsActive;
                uomCategory.Version++;
                id = uomCategory.Id; code = uomCategory.Code;
                break;
            case "uom":
                var unit = await db.UnitsOfMeasure.SingleOrDefaultAsync(
                    x => x.Id == command.Id, cancellationToken);
                if (unit is null) return Missing("Unit of Measure");
                if (command.ExpectedVersion > 0 && unit.Version != command.ExpectedVersion)
                    return Conflict();
                if (!command.RelatedId.HasValue || !await db.UomCategories.AnyAsync(
                        x => x.Id == command.RelatedId && x.IsActive, cancellationToken))
                    return Invalid("UOM Category tidak valid.");
                if (string.IsNullOrWhiteSpace(command.Symbol) || command.Symbol.Trim().Length > 20)
                    return Invalid("Simbol wajib diisi dan maksimal 20 karakter.");
                if (command.DecimalPrecision is < 0 or > 9)
                    return Invalid("Digit Decimal harus 0 sampai 9.");
                if (!command.IsReference && (!command.Factor.HasValue || command.Factor <= 0))
                    return Invalid("Factor ke Reference wajib lebih besar dari nol.");
                unit.UomCategoryId = command.RelatedId.Value;
                unit.Name = command.Name.Trim();
                unit.Symbol = command.Symbol.Trim();
                unit.DecimalPrecision = command.DecimalPrecision;
                unit.AllowFraction = command.AllowFraction;
                unit.IsReferenceUom = command.IsReference;
                unit.FactorToReference = command.IsReference ? 1 : command.Factor;
                unit.IsActive = command.IsActive;
                unit.Version++;
                id = unit.Id; code = unit.Code;
                break;
            default:
                var category = await db.ProductCategories.SingleOrDefaultAsync(
                    x => x.Id == command.Id, cancellationToken);
                if (category is null) return Missing("Product Category");
                if (command.ExpectedVersion > 0 && category.Version != command.ExpectedVersion)
                    return Conflict();
                if (command.Description?.Trim().Length > 1000)
                    return Invalid("Deskripsi maksimal 1000 karakter.");
                var hierarchy = await db.ProductCategories.AsNoTracking()
                    .Where(x => x.IsActive)
                    .ToDictionaryAsync(x => x.Id, x => x.ParentId, cancellationToken);
                var parentId = command.RelatedId;
                if (parentId.HasValue && !hierarchy.ContainsKey(parentId.Value))
                    return Invalid("Parent Category tidak valid.");
                while (parentId.HasValue)
                {
                    if (parentId.Value == category.Id)
                        return Invalid("Hierarchy Product Category tidak boleh membentuk siklus.");
                    parentId = hierarchy.TryGetValue(parentId.Value, out var next)
                        ? next
                        : null;
                }
                category.ParentId = command.RelatedId;
                category.Name = command.Name.Trim();
                category.Description = Clean(command.Description);
                category.IsActive = command.IsActive;
                category.Version++;
                id = category.Id; code = category.Code;
                break;
        }

        await db.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(principal, PermissionResources.Product, id, code);
        var version = command.Type switch
        {
            "brand" => await db.ProductBrands.Where(x => x.Id == id).Select(x => x.Version).SingleAsync(cancellationToken),
            "product-type" => await db.ProductTypes.Where(x => x.Id == id).Select(x => x.Version).SingleAsync(cancellationToken),
            "uom-category" => await db.UomCategories.Where(x => x.Id == id).Select(x => x.Version).SingleAsync(cancellationToken),
            "uom" => await db.UnitsOfMeasure.Where(x => x.Id == id).Select(x => x.Version).SingleAsync(cancellationToken),
            _ => await db.ProductCategories.Where(x => x.Id == id).Select(x => x.Version).SingleAsync(cancellationToken)
        };
        return OperationalMasterResult.Success(id, code, version);
    }

    private Task<bool> CanEditAsync(ClaimsPrincipal principal, string resource) =>
        permissionChecker.HasPermissionAsync(principal, resource, PermissionActions.Edit);

    private async Task WriteAuditAsync(
        ClaimsPrincipal principal,
        string resource,
        Guid id,
        string code) =>
        await audit.WriteAsync(principal, "UPDATE", resource, id.ToString(), $"mengubah {resource} {code}.");

    private static OperationalMasterResult Denied() => Invalid("Akses edit tidak diberikan.");
    private static OperationalMasterResult Missing(string name) => Invalid($"{name} tidak ditemukan.");
    private static OperationalMasterResult Conflict() => Invalid("Data sudah berubah. Muat ulang lalu coba kembali.");
    private static OperationalMasterResult Invalid(params string[] errors) => OperationalMasterResult.Failure(errors);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IEnumerable<string> ValidateRequired(string? value, string label, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) yield return $"{label} wajib diisi.";
        else if (value.Trim().Length > maxLength) yield return $"{label} maksimal {maxLength} karakter.";
    }

    private static IEnumerable<string> ValidateAllowed(string? value, string label, IEnumerable<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(value) || !allowed.Contains(value, StringComparer.Ordinal))
            yield return $"{label} tidak valid.";
    }
}
