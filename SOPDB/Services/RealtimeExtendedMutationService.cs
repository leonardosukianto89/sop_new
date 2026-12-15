using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPAPPLICATION.Configuration;
using SOPAPPLICATION.Crm;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Realtime;
using SOPAPPLICATION.Sales;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Services;

public interface IRealtimeExtendedMutationService
{
    string ResolvePermissionResource(string resource);
    bool CanHandle(string resource);
    Task<RealtimeMutationResult> ApplyAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation,
        CancellationToken cancellationToken = default);
}

public sealed class RealtimeExtendedMutationService(
    ApplicationDbContext db,
    IOperationalMasterService operationalMasterService,
    IPositionService positionService,
    IOpportunityService opportunityService,
    IQuotationService quotationService,
    ISalesOrderService salesOrderService,
    ISalesInvoiceService salesInvoiceService,
    IGeneralJournalService generalJournalService,
    IInventoryPostingService inventoryPostingService,
    ICustomFieldConfigurationService customFieldService,
    IFormConfigurationService formConfigurationService,
    IWorkflowConfigurationService workflowConfigurationService) : IRealtimeExtendedMutationService
{
    public const string ProductCategoryResource = "PRODUCT_CATEGORY";
    public const string ProductBrandResource = "PRODUCT_BRAND";
    public const string ProductTypeResource = "PRODUCT_TYPE_MASTER";
    public const string UomCategoryResource = "UOM_CATEGORY";
    public const string UnitOfMeasureResource = "UNIT_OF_MEASURE";
    public const string InventoryTransferResource = "INVENTORY_TRANSFER";
    public const string InventoryAdjustmentResource = "INVENTORY_ADJUSTMENT";
    public const string InventoryStockCountResource = "INVENTORY_STOCK_COUNT";
    public const string InventoryAdjustmentReasonResource = "INVENTORY_ADJUSTMENT_REASON";
    public const string InventoryReorderResource = "INVENTORY_REORDER_POLICY";
    public const string SupplierInvoiceResource = "SUPPLIER_INVOICE";

    private static readonly HashSet<string> Resources =
    [
        PermissionResources.Branch,
        PermissionResources.Warehouse,
        PermissionResources.Department,
        PermissionResources.BusinessPartner,
        PermissionResources.Product,
        PermissionResources.PaymentMethod,
        PermissionResources.Position,
        PermissionResources.Opportunity,
        PermissionResources.Quotation,
        PermissionResources.SalesOrder,
        PermissionResources.SalesInvoice,
        PermissionResources.GeneralJournal,
        PermissionResources.CustomField,
        PermissionResources.FormConfiguration,
        PermissionResources.Workflow,
        ProductCategoryResource,
        ProductBrandResource,
        ProductTypeResource,
        UomCategoryResource,
        UnitOfMeasureResource,
        InventoryTransferResource,
        InventoryAdjustmentResource,
        InventoryStockCountResource,
        InventoryAdjustmentReasonResource,
        InventoryReorderResource,
        SupplierInvoiceResource
    ];

    public bool CanHandle(string resource) => Resources.Contains(resource);

    public string ResolvePermissionResource(string resource) => resource switch
    {
        ProductCategoryResource or ProductBrandResource or ProductTypeResource or
            UomCategoryResource or UnitOfMeasureResource => PermissionResources.Product,
        InventoryTransferResource or InventoryAdjustmentResource or
            InventoryStockCountResource or InventoryAdjustmentReasonResource or
            InventoryReorderResource => PermissionResources.Inventory,
        SupplierInvoiceResource => PermissionResources.Purchasing,
        _ => resource
    };

    public Task<RealtimeMutationResult> ApplyAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation,
        CancellationToken cancellationToken = default) => mutation.Resource switch
    {
        PermissionResources.Branch => UpdateBranchAsync(principal, mutation, cancellationToken),
        PermissionResources.Warehouse => UpdateWarehouseAsync(principal, mutation, cancellationToken),
        PermissionResources.Department => UpdateDepartmentAsync(principal, mutation, cancellationToken),
        PermissionResources.BusinessPartner => UpdateBusinessPartnerAsync(principal, mutation, cancellationToken),
        PermissionResources.Product => UpdateProductAsync(principal, mutation, cancellationToken),
        PermissionResources.PaymentMethod => UpdatePaymentMethodAsync(principal, mutation, cancellationToken),
        PermissionResources.Position => UpdatePositionAsync(principal, mutation, cancellationToken),
        PermissionResources.Opportunity => UpdateOpportunityAsync(principal, mutation, cancellationToken),
        PermissionResources.Quotation => UpdateQuotationAsync(principal, mutation, cancellationToken),
        PermissionResources.SalesOrder => UpdateSalesOrderAsync(principal, mutation, cancellationToken),
        PermissionResources.SalesInvoice => UpdateSalesInvoiceAsync(principal, mutation, cancellationToken),
        PermissionResources.GeneralJournal => UpdateGeneralJournalAsync(principal, mutation, cancellationToken),
        PermissionResources.CustomField => UpdateCustomFieldAsync(principal, mutation, cancellationToken),
        PermissionResources.FormConfiguration => UpdateFormConfigurationAsync(principal, mutation, cancellationToken),
        PermissionResources.Workflow => UpdateWorkflowAsync(principal, mutation, cancellationToken),
        ProductCategoryResource => UpdateCatalogAsync("category", principal, mutation, cancellationToken),
        ProductBrandResource => UpdateCatalogAsync("brand", principal, mutation, cancellationToken),
        ProductTypeResource => UpdateCatalogAsync("product-type", principal, mutation, cancellationToken),
        UomCategoryResource => UpdateCatalogAsync("uom-category", principal, mutation, cancellationToken),
        UnitOfMeasureResource => UpdateCatalogAsync("uom", principal, mutation, cancellationToken),
        InventoryTransferResource => UpdateInventoryAsync("transfer", principal, mutation, cancellationToken),
        InventoryAdjustmentResource => UpdateInventoryAsync("adjustment", principal, mutation, cancellationToken),
        InventoryStockCountResource => UpdateInventoryAsync("stock-count", principal, mutation, cancellationToken),
        InventoryAdjustmentReasonResource => UpdateInventoryAsync("adjustment-reason", principal, mutation, cancellationToken),
        InventoryReorderResource => UpdateInventoryAsync("reorder", principal, mutation, cancellationToken),
        SupplierInvoiceResource => UpdateSupplierInvoiceAsync(principal, mutation, cancellationToken),
        _ => Task.FromResult(Failure("Resource realtime belum didukung.", mutation.BaseVersion))
    };

    private async Task<RealtimeMutationResult> UpdateBranchAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Branches.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Branch tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "companyId", "name", "address", "phone", "email", "isHeadOffice", "isActive");
        var result = await operationalMasterService.UpdateBranchAsync(
            new UpdateBranchCommand(
                item.Id,
                mutation.Field == "companyId" ? RequiredGuid(mutation.Value, "Company") : item.CompanyId,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : item.Name,
                mutation.Field == "address" ? RequiredText(mutation.Value, "Alamat", 500) : item.Address,
                mutation.Field == "phone" ? OptionalText(mutation.Value, 50) : item.Phone,
                mutation.Field == "email" ? OptionalText(mutation.Value, 254) : item.Email,
                mutation.Field == "isHeadOffice" ? Boolean(mutation.Value) : item.IsHeadOffice,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateWarehouseAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Warehouses.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Warehouse tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "branchId", "name", "warehouseType", "address",
            "allowNegativeStock", "isDefaultReceipt", "isDefaultIssue", "isActive");
        var result = await operationalMasterService.UpdateWarehouseAsync(
            new UpdateWarehouseCommand(
                item.Id,
                mutation.Field == "branchId" ? RequiredGuid(mutation.Value, "Branch") : item.BranchId,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : item.Name,
                mutation.Field == "warehouseType" ? RequiredText(mutation.Value, "Tipe", 30) : item.WarehouseType,
                mutation.Field == "address" ? RequiredText(mutation.Value, "Alamat", 500) : item.Address,
                mutation.Field == "allowNegativeStock" ? Boolean(mutation.Value) : item.AllowNegativeStock,
                mutation.Field == "isDefaultReceipt" ? Boolean(mutation.Value) : item.IsDefaultReceipt,
                mutation.Field == "isDefaultIssue" ? Boolean(mutation.Value) : item.IsDefaultIssue,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateDepartmentAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Departments.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Department tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "companyId", "optionalBranchId", "name", "internalNote", "isActive");
        var result = await operationalMasterService.UpdateDepartmentAsync(
            new UpdateDepartmentCommand(
                item.Id,
                mutation.Field == "companyId" ? RequiredGuid(mutation.Value, "Company") : item.CompanyId,
                mutation.Field == "optionalBranchId" ? OptionalGuid(mutation.Value) : item.BranchId,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : item.Name,
                mutation.Field == "internalNote" ? OptionalText(mutation.Value, 500) : item.InternalNote,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateBusinessPartnerAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Business Partner tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        string? customPatch = null;
        if (mutation.Field.StartsWith("custom.", StringComparison.Ordinal))
        {
            var key = mutation.Field[7..];
            var definition = await db.CustomFieldDefinitions.AsNoTracking().SingleOrDefaultAsync(
                x => x.Resource == PermissionResources.BusinessPartner && x.FieldKey == key, cancellationToken);
            if (definition is null) return Failure("Custom field tidak terdaftar.", item.Version);
            var version = await db.CustomFieldVersions.AsNoTracking().Where(x => x.CustomFieldDefinitionId == definition.Id && x.Status == "Published")
                .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(cancellationToken);
            if (version is null) return Failure("Custom field belum Published.", item.Version);
            JsonNode? value;
            try
            {
                value = mutation.Value.ValueKind == JsonValueKind.String
                    ? SOPDB.Configuration.RuntimeFormFields.ConvertInput(definition.DataType, version.AllowMultiple, [mutation.Value.GetString()!])
                    : JsonNode.Parse(mutation.Value.GetRawText());
            }
            catch (Exception exception) when (exception is FormatException or OverflowException or JsonException)
            { return Failure("Format custom field tidak valid.", item.Version); }
            customPatch = new JsonObject { [definition.FieldKey] = value }.ToJsonString();
        }
        else EnsureField(mutation, "name", "partnerType", "taxId", "phone", "email", "address", "isActive");
        var result = await operationalMasterService.UpdateBusinessPartnerAsync(
            new UpdateBusinessPartnerCommand(
                item.Id, item.Version,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : item.Name,
                mutation.Field == "partnerType" ? RequiredText(mutation.Value, "Tipe", 30) : item.PartnerType,
                mutation.Field == "taxId" ? OptionalText(mutation.Value, 30) : item.TaxId,
                mutation.Field == "phone" ? OptionalText(mutation.Value, 50) : item.Phone,
                mutation.Field == "email" ? OptionalText(mutation.Value, 254) : item.Email,
                mutation.Field == "address" ? OptionalText(mutation.Value, 500) : item.Address,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive, customPatch),
            principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateProductAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Products.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Product tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        string? customPatch = null;
        if (mutation.Field.StartsWith("custom.", StringComparison.Ordinal))
        {
            var key = mutation.Field[7..];
            var definition = await db.CustomFieldDefinitions.AsNoTracking().SingleOrDefaultAsync(
                x => x.Resource == PermissionResources.Product && x.FieldKey == key, cancellationToken);
            if (definition is null) return Failure("Custom field tidak terdaftar.", item.Version);
            var version = await db.CustomFieldVersions.AsNoTracking()
                .Where(x => x.CustomFieldDefinitionId == definition.Id && x.Status == "Published")
                .OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync(cancellationToken);
            if (version is null) return Failure("Custom field belum Published.", item.Version);
            JsonNode? value;
            try
            {
                value = mutation.Value.ValueKind == JsonValueKind.String
                    ? SOPDB.Configuration.RuntimeFormFields.ConvertInput(definition.DataType, version.AllowMultiple, [mutation.Value.GetString()!])
                    : JsonNode.Parse(mutation.Value.GetRawText());
            }
            catch (Exception exception) when (exception is FormatException or OverflowException or JsonException)
            { return Failure("Format custom field tidak valid.", item.Version); }
            customPatch = new JsonObject { [definition.FieldKey] = value }.ToJsonString();
        }
        else EnsureField(mutation, "name", "categoryId", "brandId", "productTypeMasterId", "baseUomId",
            "productType", "trackingType", "valuationMethod", "pickingStrategy", "description",
            "unitPrice", "isSellable", "isPurchasable", "isInventoryItem", "isActive");
        var baseUomId = await db.ProductUoms.AsNoTracking()
            .Where(x => x.ProductId == item.Id && x.IsCurrent && x.IsBaseUom)
            .Select(x => (Guid?)x.UnitOfMeasureId).SingleOrDefaultAsync(cancellationToken) ?? Guid.Empty;
        var result = await operationalMasterService.UpdateProductAsync(
            new UpdateProductCommand(
                item.Id, item.Version,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : item.Name,
                mutation.Field == "categoryId" ? RequiredGuid(mutation.Value, "Category") : item.CategoryId ?? Guid.Empty,
                mutation.Field == "brandId" ? RequiredGuid(mutation.Value, "Brand") : item.BrandId ?? Guid.Empty,
                mutation.Field == "productTypeMasterId" ? RequiredGuid(mutation.Value, "Product Type") : item.ProductTypeMasterId ?? Guid.Empty,
                mutation.Field == "baseUomId" ? RequiredGuid(mutation.Value, "Base UOM") : baseUomId,
                mutation.Field == "productType" ? RequiredText(mutation.Value, "Tipe", 30) : item.ProductType,
                mutation.Field == "trackingType" ? RequiredText(mutation.Value, "Tracking", 30) : item.TrackingType,
                mutation.Field == "valuationMethod" ? RequiredText(mutation.Value, "Valuasi", 30) : item.ValuationMethod,
                mutation.Field == "pickingStrategy" ? RequiredText(mutation.Value, "Picking", 30) : item.PickingStrategy,
                mutation.Field == "description" ? OptionalText(mutation.Value, 1000) : item.Description,
                mutation.Field == "unitPrice" ? Decimal(mutation.Value, 0, decimal.MaxValue) : item.UnitPrice,
                mutation.Field == "isSellable" ? Boolean(mutation.Value) : item.IsSellable,
                mutation.Field == "isPurchasable" ? Boolean(mutation.Value) : item.IsPurchasable,
                mutation.Field == "isInventoryItem" ? Boolean(mutation.Value) : item.IsInventoryItem,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive, customPatch),
            principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdatePaymentMethodAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.PaymentMethods.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted, cancellationToken);
        if (item is null) return Failure("Payment Method tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "referenceCode", "name", "methodType", "supportsInbound", "supportsOutbound",
            "requiresBankAccount", "requiresInstrument", "supportsGateway", "clearingDays", "isActive", "internalNote");
        var result = await operationalMasterService.UpdatePaymentMethodAsync(
            new UpdatePaymentMethodCommand(
                item.Id, item.Version,
                mutation.Field == "referenceCode" ? OptionalText(mutation.Value, 50) : item.ReferenceCode,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : item.Name,
                mutation.Field == "methodType" ? RequiredText(mutation.Value, "Tipe", 30) : item.MethodType,
                mutation.Field == "supportsInbound" ? Boolean(mutation.Value) : item.SupportsInbound,
                mutation.Field == "supportsOutbound" ? Boolean(mutation.Value) : item.SupportsOutbound,
                mutation.Field == "requiresBankAccount" ? Boolean(mutation.Value) : item.RequiresBankAccount,
                mutation.Field == "requiresInstrument" ? Boolean(mutation.Value) : item.RequiresInstrument,
                mutation.Field == "supportsGateway" ? Boolean(mutation.Value) : item.SupportsGateway,
                mutation.Field == "clearingDays" ? Integer(mutation.Value, 0, 365) : item.ClearingDays,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive,
                mutation.Field == "internalNote" ? OptionalText(mutation.Value, 1000) : item.InternalNote),
            principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateCatalogAsync(
        string type, ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var current = await LoadCatalogAsync(type, mutation.EntityId, cancellationToken);
        if (current is null) return Failure("Master Product Catalog tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(current.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "name", "relatedId", "description", "itemKind", "isSellable",
            "isPurchasable", "isInventoryItem", "symbol", "decimalPrecision", "allowFraction", "isReference", "factor", "isActive");
        var result = await operationalMasterService.UpdateProductCatalogAsync(
            new UpdateProductCatalogCommand(
                type, mutation.EntityId,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 200) : current.Name,
                mutation.Field == "relatedId" ? OptionalGuid(mutation.Value) : current.RelatedId,
                mutation.Field == "description" ? OptionalText(mutation.Value, 1000) : current.Description,
                mutation.Field == "itemKind" ? RequiredText(mutation.Value, "Item Kind", 30) : current.ItemKind,
                mutation.Field == "isSellable" ? Boolean(mutation.Value) : current.IsSellable,
                mutation.Field == "isPurchasable" ? Boolean(mutation.Value) : current.IsPurchasable,
                mutation.Field == "isInventoryItem" ? Boolean(mutation.Value) : current.IsInventoryItem,
                mutation.Field == "symbol" ? OptionalText(mutation.Value, 20) : current.Symbol,
                mutation.Field == "decimalPrecision" ? Integer(mutation.Value, 0, 9) : current.DecimalPrecision,
                mutation.Field == "allowFraction" ? Boolean(mutation.Value) : current.AllowFraction,
                mutation.Field == "isReference" ? Boolean(mutation.Value) : current.IsReference,
                mutation.Field == "factor" ? OptionalDecimal(mutation.Value) : current.Factor,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : current.IsActive,
                current.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<CatalogSnapshot?> LoadCatalogAsync(
        string type, Guid id, CancellationToken cancellationToken) => type switch
    {
        "brand" => await db.ProductBrands.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CatalogSnapshot(x.Version, x.Name, null, x.Description, "Stock", true, true, true, null, 0, false, false, 1, x.IsActive)).SingleOrDefaultAsync(cancellationToken),
        "product-type" => await db.ProductTypes.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CatalogSnapshot(x.Version, x.Name, null, null, x.AllowedItemKind ?? "Stock", x.DefaultSellable, x.DefaultPurchasable, x.DefaultInventoryItem, null, 0, false, false, 1, x.IsActive)).SingleOrDefaultAsync(cancellationToken),
        "uom-category" => await db.UomCategories.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CatalogSnapshot(x.Version, x.Name, null, null, "Stock", true, true, true, null, 0, false, false, 1, x.IsActive)).SingleOrDefaultAsync(cancellationToken),
        "uom" => await db.UnitsOfMeasure.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CatalogSnapshot(x.Version, x.Name, x.UomCategoryId, null, "Stock", true, true, true, x.Symbol, x.DecimalPrecision, x.AllowFraction, x.IsReferenceUom, x.FactorToReference, x.IsActive)).SingleOrDefaultAsync(cancellationToken),
        _ => await db.ProductCategories.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new CatalogSnapshot(x.Version, x.Name, x.ParentId, x.Description, "Stock", true, true, true, null, 0, false, false, 1, x.IsActive)).SingleOrDefaultAsync(cancellationToken)
    };

    private async Task<RealtimeMutationResult> UpdatePositionAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Positions.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted, cancellationToken);
        if (item is null) return Failure("Position tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "companyId", "departmentId", "referenceCode", "name", "description", "level", "isManagerial", "isActive", "internalNote");
        var result = await positionService.UpdateAsync(principal,
            new UpdatePositionCommand(
                item.Id, item.Version,
                mutation.Field == "companyId" ? RequiredGuid(mutation.Value, "Company") : item.CompanyId,
                mutation.Field == "departmentId" ? OptionalGuid(mutation.Value) : item.DepartmentId,
                mutation.Field == "referenceCode" ? OptionalText(mutation.Value, 100) : item.ReferenceCode,
                mutation.Field == "name" ? RequiredText(mutation.Value, "Nama", 150) : item.Name,
                mutation.Field == "description" ? OptionalText(mutation.Value, 1000) : item.Description,
                mutation.Field == "level" ? OptionalInteger(mutation.Value, 0, 999) : item.Level,
                mutation.Field == "isManagerial" ? Boolean(mutation.Value) : item.IsManagerial,
                mutation.Field == "internalNote" ? OptionalText(mutation.Value, 1000) : item.InternalNote,
                mutation.Field == "isActive" ? Boolean(mutation.Value) : item.IsActive),
            cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Error is null ? null : [result.Error], mutation);
    }

    private async Task<RealtimeMutationResult> UpdateOpportunityAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Opportunities.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted, cancellationToken);
        if (item is null) return Failure("Opportunity tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "businessPartnerId", "currencyId", "title", "estimatedValue", "source", "leadScore");
        var result = await opportunityService.UpdateDetailsAsync(
            new UpdateOpportunityDetailsCommand(
                item.Id,
                mutation.Field == "businessPartnerId" ? RequiredGuid(mutation.Value, "Business Partner") : item.BusinessPartnerId,
                mutation.Field == "currencyId" ? RequiredGuid(mutation.Value, "Currency") : item.CurrencyId,
                mutation.Field == "title" ? RequiredText(mutation.Value, "Judul", 200) : item.Title,
                mutation.Field == "estimatedValue" ? Decimal(mutation.Value, 0, decimal.MaxValue) : item.EstimatedValue,
                mutation.Field == "source" ? RequiredText(mutation.Value, "Source", 100) : item.Source,
                mutation.Field == "leadScore" ? Integer(mutation.Value, 0, 100) : item.LeadScore,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateQuotationAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.Quotations.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted, cancellationToken);
        if (item is null) return Failure("Quotation tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "salesPriceListId", "paymentTermId", "quotationDate", "validUntil", "exchangeRate", "notes", "termsAndConditions");
        var result = await quotationService.UpdateDetailsAsync(
            new UpdateQuotationDetailsCommand(
                item.Id,
                mutation.Field == "salesPriceListId" ? OptionalGuid(mutation.Value) : item.SalesPriceListId,
                mutation.Field == "paymentTermId" ? OptionalGuid(mutation.Value) : item.PaymentTermId,
                mutation.Field == "quotationDate" ? DateTimeValue(mutation.Value, "Quotation Date") : item.QuotationDate,
                mutation.Field == "validUntil" ? DateTimeValue(mutation.Value, "Valid Until") : item.ValidUntil,
                mutation.Field == "exchangeRate" ? Decimal(mutation.Value, 0.000001m, decimal.MaxValue) : item.ExchangeRate,
                mutation.Field == "notes" ? OptionalText(mutation.Value, 2000) : item.Notes,
                mutation.Field == "termsAndConditions" ? OptionalText(mutation.Value, 4000) : item.TermsAndConditions,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateSalesOrderAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.SalesOrders.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted, cancellationToken);
        if (item is null) return Failure("Sales Order tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "salesPriceListId", "paymentTermId", "orderDate", "exchangeRate", "notes");
        var result = await salesOrderService.UpdateDetailsAsync(
            new UpdateSalesOrderDetailsCommand(
                item.Id,
                mutation.Field == "salesPriceListId" ? OptionalGuid(mutation.Value) : item.SalesPriceListId,
                mutation.Field == "paymentTermId" ? OptionalGuid(mutation.Value) : item.PaymentTermId,
                mutation.Field == "orderDate" ? DateTimeValue(mutation.Value, "Order Date") : item.OrderDate,
                mutation.Field == "exchangeRate" ? Decimal(mutation.Value, 0.000001m, decimal.MaxValue) : item.ExchangeRate,
                mutation.Field == "notes" ? OptionalText(mutation.Value, 2000) : item.Notes,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateSalesInvoiceAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Sales Invoice tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "invoiceDate", "dueDate", "freightAmount", "note");
        var result = await salesInvoiceService.UpdateDetailsAsync(
            new UpdateSalesInvoiceDetailsCommand(
                item.Id,
                mutation.Field == "invoiceDate" ? Date(mutation.Value, "Invoice Date") : item.InvoiceDate,
                mutation.Field == "dueDate" ? Date(mutation.Value, "Due Date") : item.DueDate,
                mutation.Field == "freightAmount" ? Decimal(mutation.Value, 0, decimal.MaxValue) : item.FreightAmount,
                mutation.Field == "note" ? OptionalText(mutation.Value, 1000) : item.Note,
                item.Version), principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<RealtimeMutationResult> UpdateGeneralJournalAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.JournalEntries.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("General Journal tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "branchId", "currencyId", "documentDate", "postingDate", "referenceNumber", "description");
        var result = await generalJournalService.UpdateHeaderAsync(
            new UpdateJournalEntryHeaderCommand(
                item.Id, item.Version,
                mutation.Field == "branchId" ? RequiredGuid(mutation.Value, "Branch") : item.BranchId,
                mutation.Field == "documentDate" ? Date(mutation.Value, "Document Date") : item.DocumentDate,
                mutation.Field == "postingDate" ? Date(mutation.Value, "Posting Date") : item.PostingDate,
                mutation.Field == "currencyId" ? OptionalGuid(mutation.Value) : item.CurrencyId,
                mutation.Field == "referenceNumber" ? OptionalText(mutation.Value, 70) : item.ReferenceNumber,
                mutation.Field == "description" ? RequiredText(mutation.Value, "Description", 500) : item.Description),
            principal, cancellationToken);
        if (!result.Succeeded) return Failure(Errors(result.Errors), item.Version);
        var version = await db.JournalEntries.AsNoTracking().Where(x => x.Id == item.Id)
            .Select(x => x.Version).SingleAsync(cancellationToken);
        return Success(version, mutation.Value.Clone());
    }

    private async Task<RealtimeMutationResult> UpdateInventoryAsync(
        string type, ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var current = await LoadInventoryAsync(type, mutation.EntityId, cancellationToken);
        if (current is null) return Failure("Record Inventory tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(current.Version, mutation, out var conflict)) return conflict;
        EnsureField(mutation, "productId", "warehouseId", "destinationWarehouseId", "reasonId", "documentDate",
            "name", "method", "sourceType", "note", "minimumQuantity", "maximumQuantity", "reorderPoint",
            "safetyStock", "orderMultiple", "leadTimeDays", "flagA", "flagB");
        var result = await inventoryPostingService.UpdateRecordAsync(
            new UpdateInventoryRecordCommand(
                type, mutation.EntityId, current.Version,
                mutation.Field == "productId" ? OptionalGuid(mutation.Value) : current.ProductId,
                mutation.Field == "warehouseId" ? RequiredGuid(mutation.Value, "Warehouse") : current.WarehouseId,
                mutation.Field == "destinationWarehouseId" ? OptionalGuid(mutation.Value) : current.DestinationWarehouseId,
                mutation.Field == "reasonId" ? OptionalGuid(mutation.Value) : current.ReasonId,
                mutation.Field == "documentDate" ? Date(mutation.Value, "Tanggal Dokumen") : current.DocumentDate,
                mutation.Field == "name" ? OptionalText(mutation.Value, 200) : current.Name,
                mutation.Field == "method" ? OptionalText(mutation.Value, 30) : current.Method,
                mutation.Field == "sourceType" ? OptionalText(mutation.Value, 30) : current.SourceType,
                mutation.Field == "note" ? OptionalText(mutation.Value, 1000) : current.Note,
                mutation.Field == "minimumQuantity" ? Decimal(mutation.Value, 0, decimal.MaxValue) : current.MinimumQuantity,
                mutation.Field == "maximumQuantity" ? Decimal(mutation.Value, 0, decimal.MaxValue) : current.MaximumQuantity,
                mutation.Field == "reorderPoint" ? Decimal(mutation.Value, 0, decimal.MaxValue) : current.ReorderPoint,
                mutation.Field == "safetyStock" ? Decimal(mutation.Value, 0, decimal.MaxValue) : current.SafetyStock,
                mutation.Field == "orderMultiple" ? Decimal(mutation.Value, 0.000001m, decimal.MaxValue) : current.OrderMultiple,
                mutation.Field == "leadTimeDays" ? Integer(mutation.Value, 0, int.MaxValue) : current.LeadTimeDays,
                mutation.Field == "flagA" ? Boolean(mutation.Value) : current.FlagA,
                mutation.Field == "flagB" ? Boolean(mutation.Value) : current.FlagB),
            principal, cancellationToken);
        return DomainResult(result.Succeeded, result.Version, result.Errors, mutation);
    }

    private async Task<InventorySnapshot?> LoadInventoryAsync(
        string type, Guid id, CancellationToken cancellationToken) => type switch
    {
        "transfer" => await db.InventoryTransfers.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new InventorySnapshot(x.Version, null, x.SourceWarehouseId, x.DestinationWarehouseId, null, x.TransferDate, null, null, null, x.Note, 0, 0, 0, 0, 1, 0, false, false)).SingleOrDefaultAsync(cancellationToken),
        "adjustment" => await db.InventoryAdjustments.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new InventorySnapshot(x.Version, null, x.WarehouseId, null, x.ReasonId, x.AdjustmentDate, null, null, null, x.Note, 0, 0, 0, 0, 1, 0, false, false)).SingleOrDefaultAsync(cancellationToken),
        "stock-count" => await db.InventoryStockCounts.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new InventorySnapshot(x.Version, null, x.WarehouseId, null, null, x.CountDate, null, x.CountType, x.FreezePolicy, null, 0, 0, 0, 0, 1, 0, x.IsBlindCount, false)).SingleOrDefaultAsync(cancellationToken),
        "adjustment-reason" => await db.InventoryAdjustmentReasons.AsNoTracking().Where(x => x.Id == id && x.IsActive)
            .Select(x => new InventorySnapshot(x.Version, null, Guid.Empty, null, null, DateOnly.FromDateTime(DateTime.UtcNow), x.Name, x.AllowedType, null, null, 0, 0, 0, 0, 1, 0, x.RequiresAttachment, x.RequiresApproval)).SingleOrDefaultAsync(cancellationToken),
        "reorder" => await db.ReorderPolicies.AsNoTracking().Where(x => x.Id == id && x.IsActive)
            .Select(x => new InventorySnapshot(x.Version, x.ProductId, x.WarehouseId, x.SourceWarehouseId, null, DateOnly.FromDateTime(DateTime.UtcNow), null, x.Method, x.SourceType, null, x.MinimumQuantity, x.MaximumQuantity, x.ReorderPoint, x.SafetyStock, x.OrderMultiple, x.LeadTimeDays, false, false)).SingleOrDefaultAsync(cancellationToken),
        _ => null
    };

    private async Task<RealtimeMutationResult> UpdateSupplierInvoiceAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.SupplierInvoices.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Supplier Invoice tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        if (item.Status != SupplierInvoiceStatuses.Draft)
            return Failure("Hanya Supplier Invoice Draft yang dapat diedit.", item.Version);
        EnsureField(mutation, "supplierInvoiceNumber", "invoiceDate", "dueDate", "invoiceFreightAmount", "invoiceNote");
        switch (mutation.Field)
        {
            case "supplierInvoiceNumber": item.SupplierInvoiceNumber = RequiredText(mutation.Value, "Supplier Invoice Number", 80); break;
            case "invoiceDate": item.InvoiceDate = Date(mutation.Value, "Invoice Date"); break;
            case "dueDate": item.DueDate = Date(mutation.Value, "Due Date"); break;
            case "invoiceFreightAmount": item.FreightAmount = Decimal(mutation.Value, 0, decimal.MaxValue); break;
            case "invoiceNote": item.Note = OptionalText(mutation.Value, 1000); break;
        }
        if (item.DueDate < item.InvoiceDate)
            return Failure("Due Date tidak boleh sebelum Invoice Date.", item.Version);
        item.TotalAmount = item.SubtotalAmount + item.TaxAmount + item.FreightAmount;
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = ActorId(principal);
        item.Version++;
        db.AuditLogs.Add(new SOPMODEL.Entities.AuditLog
        {
            ActorUserId = ActorId(principal),
            ActorName = principal.Identity?.Name ?? "System",
            Action = "AUTOSAVE",
            Resource = PermissionResources.Purchasing,
            EntityId = item.Id.ToString(),
            Summary = $"memperbarui field {mutation.Field} pada Supplier Invoice {item.Number}."
        });
        await db.SaveChangesAsync(cancellationToken);
        return Success(item.Version, mutation.Value.Clone());
    }

    private async Task<RealtimeMutationResult> UpdateCustomFieldAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.CustomFieldVersions.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Draft Custom Field tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        if (item.Status != CustomFieldVersionStatuses.Draft)
            return Failure("Hanya Custom Field Draft yang dapat diedit.", item.Version);
        EnsureField(mutation, "label", "description", "numberPrecision", "numberScale", "defaultKind",
            "defaultValueJson", "optionsJson", "referenceResource", "allowMultiple", "isRequired",
            "isSortable", "isFilterable", "isSearchable", "isExportable", "isSensitive", "isUnique");
        var result = await customFieldService.UpdateDraftAsync(
            principal, item.Id, item.Version,
            new CustomFieldVersionCommand(
                mutation.Field == "label" ? RequiredText(mutation.Value, "Label", 150) : item.Label,
                mutation.Field == "description" ? OptionalText(mutation.Value, 1000) : item.Description,
                mutation.Field == "numberPrecision" ? OptionalInteger(mutation.Value, 1, 38) : item.NumberPrecision,
                mutation.Field == "numberScale" ? OptionalInteger(mutation.Value, 0, 38) : item.NumberScale,
                mutation.Field == "defaultKind" ? RequiredText(mutation.Value, "Default Kind", 30) : item.DefaultKind,
                mutation.Field == "defaultValueJson" ? OptionalText(mutation.Value, 100_000) : item.DefaultValueJson,
                mutation.Field == "optionsJson" ? RequiredText(mutation.Value, "Options JSON", 100_000) : item.OptionsJson,
                mutation.Field == "referenceResource" ? OptionalText(mutation.Value, 50) : item.ReferenceResource,
                mutation.Field == "allowMultiple" ? Boolean(mutation.Value) : item.AllowMultiple,
                mutation.Field == "isRequired" ? Boolean(mutation.Value) : item.IsRequired,
                mutation.Field == "isSortable" ? Boolean(mutation.Value) : item.IsSortable,
                mutation.Field == "isFilterable" ? Boolean(mutation.Value) : item.IsFilterable,
                mutation.Field == "isSearchable" ? Boolean(mutation.Value) : item.IsSearchable,
                mutation.Field == "isExportable" ? Boolean(mutation.Value) : item.IsExportable,
                mutation.Field == "isSensitive" ? Boolean(mutation.Value) : item.IsSensitive,
                mutation.Field == "isUnique" ? Boolean(mutation.Value) : item.IsUnique),
            cancellationToken);
        if (!result.Succeeded) return Failure(result.Error ?? "Custom Field gagal disimpan.", item.Version);
        var version = await db.CustomFieldVersions.AsNoTracking().Where(x => x.Id == item.Id)
            .Select(x => x.Version).SingleAsync(cancellationToken);
        return Success(version, mutation.Value.Clone());
    }

    private async Task<RealtimeMutationResult> UpdateFormConfigurationAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.FormVersions.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Draft Form tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        if (item.Status != FormVersionStatuses.Draft)
            return Failure("Hanya Form Draft yang dapat diedit.", item.Version);
        EnsureField(mutation, "layoutJson");
        var layoutJson = RequiredText(mutation.Value, "Layout JSON", 1_000_000);
        var result = await formConfigurationService.UpdateDraftAsync(
            principal, item.Id, item.Version, layoutJson, cancellationToken);
        if (!result.Succeeded) return Failure(result.Error ?? "Form gagal disimpan.", item.Version);
        var version = await db.FormVersions.AsNoTracking().Where(x => x.Id == item.Id)
            .Select(x => x.Version).SingleAsync(cancellationToken);
        return Success(version, layoutJson);
    }

    private async Task<RealtimeMutationResult> UpdateWorkflowAsync(
        ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken)
    {
        var item = await db.WorkflowVersions.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId, cancellationToken);
        if (item is null) return Failure("Workflow Draft tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(item.Version, mutation, out var conflict)) return conflict;
        if (item.Status != WorkflowVersionStatuses.Draft)
            return Failure("Hanya Workflow Draft yang dapat diedit.", item.Version);
        EnsureField(mutation, "draftJson");
        var payloadJson = RequiredText(mutation.Value, "Workflow Draft", 1_000_000);
        var payload = JsonSerializer.Deserialize<WorkflowDraftPayload>(
            payloadJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Payload Workflow tidak valid.");
        var command = new CreateWorkflowDefinitionCommand(
            payload.Name ?? string.Empty,
            payload.Resource ?? string.Empty,
            payload.EventCode ?? string.Empty,
            payload.Description,
            payload.MatchConditionJson ?? "{}",
            payload.EffectiveFrom,
            payload.EffectiveTo,
            payload.AllowDelegation,
            (payload.Steps ?? []).Select(step => new CreateWorkflowStepCommand(
                step.Name ?? string.Empty,
                step.ConditionJson ?? "{}",
                step.ApproverType ?? WorkflowApproverTypes.User,
                step.ApproverReference,
                step.DecisionMethod ?? WorkflowDecisionMethods.AnyOne,
                step.MinimumCount,
                step.MinimumPercentage,
                step.DueMinutes,
                step.ReminderOffsetMinutes,
                step.ReminderRepeatMinutes,
                step.EscalationMinutes,
                step.AllowDelegation)).ToList());
        var result = await workflowConfigurationService.UpdateDraftAsync(
            principal, item.Id, item.Version, command, cancellationToken);
        if (!result.Succeeded) return Failure(result.Error ?? "Workflow gagal disimpan.", item.Version);
        return Success(result.Version ?? item.Version + 1, payloadJson);
    }

    private static RealtimeMutationResult DomainResult(
        bool succeeded, long? version, IReadOnlyList<string>? errors, RealtimeMutation mutation) =>
        succeeded
            ? Success(version ?? mutation.BaseVersion + 1, mutation.Value.Clone())
            : Failure(Errors(errors), mutation.BaseVersion);

    private static string Errors(IReadOnlyList<string>? errors) =>
        errors is { Count: > 0 } ? string.Join(" ", errors) : "Perubahan gagal disimpan.";

    private static bool Conflict(long currentVersion, RealtimeMutation mutation, out RealtimeMutationResult result)
    {
        if (mutation.BaseVersion > 0 && mutation.BaseVersion != currentVersion)
        {
            result = new RealtimeMutationResult(false, true,
                "Data telah berubah di sesi lain. Muat ulang snapshot terbaru.", currentVersion, null);
            return true;
        }
        result = default!;
        return false;
    }

    private static RealtimeMutationResult Success(long version, object? value) =>
        new(true, false, null, version, value);

    private static RealtimeMutationResult Failure(string error, long version) =>
        new(false, false, error, version, null);

    private static void EnsureField(RealtimeMutation mutation, params string[] fields)
    {
        if (!fields.Contains(mutation.Field, StringComparer.Ordinal))
            throw new InvalidOperationException("Field tidak dapat diubah melalui realtime edit.");
    }

    private static string RequiredText(JsonElement element, string label, int maxLength)
    {
        var value = OptionalText(element, maxLength);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{label} wajib diisi.")
            : value;
    }

    private static string? OptionalText(JsonElement element, int maxLength)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        var value = (element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString())?.Trim();
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Length > maxLength) throw new InvalidOperationException($"Nilai maksimal {maxLength} karakter.");
        return value;
    }

    private static bool Boolean(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String when bool.TryParse(element.GetString(), out var parsed) => parsed,
        _ => throw new InvalidOperationException("Nilai boolean tidak valid.")
    };

    private static int Integer(JsonElement element, int min, int max)
    {
        var value = element.ValueKind == JsonValueKind.Number
            ? element.GetInt32()
            : int.TryParse(element.GetString(), out var parsed) ? parsed : throw new InvalidOperationException("Nilai angka tidak valid.");
        return value < min || value > max
            ? throw new InvalidOperationException($"Nilai harus antara {min} dan {max}.")
            : value;
    }

    private static int? OptionalInteger(JsonElement element, int min, int max) =>
        element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ||
        (element.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(element.GetString()))
            ? null
            : Integer(element, min, max);

    private static decimal Decimal(JsonElement element, decimal min, decimal max)
    {
        var value = element.ValueKind == JsonValueKind.Number
            ? element.GetDecimal()
            : decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
                ? parsed : throw new InvalidOperationException("Nilai decimal tidak valid.");
        return value < min || value > max
            ? throw new InvalidOperationException($"Nilai harus antara {min} dan {max}.")
            : value;
    }

    private static decimal? OptionalDecimal(JsonElement element) =>
        element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ||
        (element.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(element.GetString()))
            ? null
            : Decimal(element, decimal.MinValue, decimal.MaxValue);

    private static Guid? OptionalGuid(JsonElement element)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        var value = element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString();
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Guid.TryParse(value, out var parsed)
            ? parsed : throw new InvalidOperationException("ID referensi tidak valid.");
    }

    private static Guid RequiredGuid(JsonElement element, string label) =>
        OptionalGuid(element) ?? throw new InvalidOperationException($"{label} wajib dipilih.");

    private static DateOnly Date(JsonElement element, string label)
    {
        var value = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        return DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed : throw new InvalidOperationException($"{label} tidak valid.");
    }

    private static DateTime DateTimeValue(JsonElement element, string label) =>
        Date(element, label).ToDateTime(TimeOnly.MinValue);

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var parsed)
            ? parsed : null;

    private sealed record CatalogSnapshot(
        long Version, string Name, Guid? RelatedId, string? Description, string ItemKind,
        bool IsSellable, bool IsPurchasable, bool IsInventoryItem, string? Symbol,
        int DecimalPrecision, bool AllowFraction, bool IsReference, decimal? Factor,
        bool IsActive);

    private sealed record InventorySnapshot(
        long Version, Guid? ProductId, Guid WarehouseId, Guid? DestinationWarehouseId,
        Guid? ReasonId, DateOnly DocumentDate, string? Name, string? Method, string? SourceType,
        string? Note, decimal MinimumQuantity, decimal MaximumQuantity, decimal ReorderPoint,
        decimal SafetyStock, decimal OrderMultiple, int LeadTimeDays, bool FlagA, bool FlagB);

    private sealed class WorkflowDraftPayload
    {
        public string? Name { get; set; }
        public string? Resource { get; set; }
        public string? EventCode { get; set; }
        public string? Description { get; set; }
        public string? MatchConditionJson { get; set; }
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public bool AllowDelegation { get; set; }
        public List<WorkflowStepPayload>? Steps { get; set; }
    }

    private sealed class WorkflowStepPayload
    {
        public string? Name { get; set; }
        public string? ConditionJson { get; set; }
        public string? ApproverType { get; set; }
        public string? ApproverReference { get; set; }
        public string? DecisionMethod { get; set; }
        public int? MinimumCount { get; set; }
        public decimal? MinimumPercentage { get; set; }
        public int? DueMinutes { get; set; }
        public int? ReminderOffsetMinutes { get; set; }
        public int? ReminderRepeatMinutes { get; set; }
        public int? EscalationMinutes { get; set; }
        public bool AllowDelegation { get; set; }
    }
}
