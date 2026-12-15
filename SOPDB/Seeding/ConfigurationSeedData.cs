using Microsoft.EntityFrameworkCore;
using SOPDB.Crm;
using SOPDB.Finance;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Sales;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOPDB.Seeding;

public static class ConfigurationSeedData
{
    public static async Task EnsureAsync(
        ApplicationDbContext db,
        Guid administratorRoleId)
    {
        await EnsureSequencesAsync(db);
        await EnsureFieldDefinitionsAsync(db);
        await EnsureRoleFieldAccessAsync(db, administratorRoleId);
        await EnsureScopePoliciesAsync(db, administratorRoleId);
    }

    private static async Task EnsureSequencesAsync(ApplicationDbContext db)
    {
        var codeDefinitions = new[]
        {
            new SequenceSeed("COMPANY", "CMP", 4, await NextNumberAsync(db.Companies.Select(x => x.Code), "CMP")),
            new SequenceSeed("ROLE", "RL", 4, await NextNumberAsync(db.Roles.Select(x => x.Code), "RL")),
            new SequenceSeed("BRANCH", "BR", 4, await NextNumberAsync(db.Branches.Select(x => x.Code), "BR")),
            new SequenceSeed("WAREHOUSE", "WH", 4, await NextNumberAsync(db.Warehouses.Select(x => x.Code), "WH")),
            new SequenceSeed("DEPARTMENT", "DP", 4, await NextNumberAsync(db.Departments.Select(x => x.Code), "DP")),
            new SequenceSeed("CURRENCY", "CUR", 4, await NextNumberAsync(db.Currencies.Select(x => x.Code), "CUR")),
            new SequenceSeed(
                PermissionResources.SalesPriceList,
                "SPL",
                4,
                await NextNumberAsync(
                    db.SalesPriceLists.Select(x => x.Code),
                    "SPL")),
            new SequenceSeed(
                PermissionResources.PurchasePriceList,
                "PPL",
                4,
                await NextNumberAsync(
                    db.PurchasePriceLists.Select(x => x.Code),
                    "PPL")),
            new SequenceSeed(
                PermissionResources.Bank,
                "BNK",
                4,
                await NextNumberAsync(
                    db.Banks.Select(x => x.Code),
                    "BNK")),
            new SequenceSeed(
                PermissionResources.PartnerBankAccount,
                "PBA",
                5,
                await NextNumberAsync(
                    db.PartnerBankAccounts.Select(x => x.Code),
                    "PBA")),
            new SequenceSeed(
                PermissionResources.PaymentTerm,
                "PTM",
                4,
                await NextNumberAsync(
                    db.PaymentTerms.Select(x => x.Code),
                    "PTM")),
            new SequenceSeed(
                PaymentService.PaymentMethodSequence,
                "PM",
                4,
                await NextNumberAsync(
                    db.PaymentMethods.Select(x => x.Code),
                    "PM")),
            new SequenceSeed(
                PermissionResources.FinanceAccount,
                "ACC",
                5,
                await NextNumberAsync(
                    db.FinanceAccounts.Select(x => x.Code),
                    "ACC")),
            new SequenceSeed(
                PermissionResources.TaxCode,
                "TAX",
                4,
                await NextNumberAsync(
                    db.TaxCodes.Select(x => x.Code),
                    "TAX")),
            new SequenceSeed(
                PermissionResources.FiscalPeriod,
                "FY",
                4,
                await NextNumberAsync(
                    db.FiscalYears.Select(x => x.Code),
                    "FY")),
            new SequenceSeed("BUSINESS_PARTNER", "BP", 4, await NextNumberAsync(db.BusinessPartners.Select(x => x.Code), "BP")),
            new SequenceSeed(
                BusinessPartnerGroupService.CustomerGroupSequence,
                "CG",
                4,
                await NextNumberAsync(
                    db.BusinessPartnerGroups
                        .Where(x => x.GroupKind == "Customer")
                        .Select(x => x.Code),
                    "CG")),
            new SequenceSeed(
                BusinessPartnerGroupService.SupplierGroupSequence,
                "SG",
                4,
                await NextNumberAsync(
                    db.BusinessPartnerGroups
                        .Where(x => x.GroupKind == "Supplier")
                        .Select(x => x.Code),
                    "SG")),
            new SequenceSeed(
                HolidayCalendarService.SequenceName,
                "HLD",
                4,
                await NextNumberAsync(
                    db.HolidayCalendarEvents.Select(x => x.Code),
                    "HLD")),
            new SequenceSeed(
                ReportingService.ReportDefinitionSequence,
                "RPT",
                4,
                await NextNumberAsync(
                    db.ReportDefinitions.Select(x => x.Code),
                    "RPT")),
            new SequenceSeed(
                ReportingService.SavedViewSequence,
                "RV",
                5,
                await NextNumberAsync(
                    db.ReportSavedViews.Select(x => x.Code),
                    "RV")),
            new SequenceSeed(
                ReportingService.DashboardSequence,
                "DB",
                4,
                await NextNumberAsync(
                    db.Dashboards.Select(x => x.Code),
                    "DB")),
            new SequenceSeed(
                ReportingService.ReportScheduleSequence,
                "RSC",
                5,
                await NextNumberAsync(
                    db.ReportSchedules.Select(x => x.Code),
                    "RSC")),
            new SequenceSeed("PRODUCT", "PR", 4, await NextNumberAsync(db.Products.Select(x => x.Code), "PR")),
            new SequenceSeed("PRODUCT_CATEGORY", "PC", 4, await NextNumberAsync(db.ProductCategories.Select(x => x.Code), "PC")),
            new SequenceSeed("PRODUCT_BRAND", "PB", 4, await NextNumberAsync(db.ProductBrands.Select(x => x.Code), "PB")),
            new SequenceSeed("PRODUCT_TYPE", "PT", 4, await NextNumberAsync(db.ProductTypes.Select(x => x.Code), "PT")),
            new SequenceSeed("UOM_CATEGORY", "UC", 4, await NextNumberAsync(db.UomCategories.Select(x => x.Code), "UC")),
            new SequenceSeed("UOM", "UOM", 3, await NextNumberAsync(db.UnitsOfMeasure.Select(x => x.Code), "UOM")),
            new SequenceSeed("ADJUSTMENT_REASON", "AR", 3, await NextNumberAsync(db.InventoryAdjustmentReasons.Select(x => x.Code), "AR")),
            new SequenceSeed("POSITION", "POS", 4, await NextNumberAsync(db.Positions.Select(x => x.Code), "POS")),
            new SequenceSeed("WORKFLOW", "WF", 4, await NextNumberAsync(db.WorkflowDefinitions.Select(x => x.Code), "WF")),
            new SequenceSeed("FORM", "FRM", 4, await NextNumberAsync(db.FormDefinitions.Select(x => x.Code), "FRM"))
        };

        foreach (var definition in codeDefinitions)
        {
            var sequence = await db.CodeSequences.SingleOrDefaultAsync(
                x => x.EntityType == definition.Type);
            if (sequence is null)
            {
                db.CodeSequences.Add(new CodeSequence
                {
                    EntityType = definition.Type,
                    Prefix = definition.Prefix,
                    NumericLength = definition.NumericLength,
                    NextNumber = definition.NextNumber
                });
            }
            else if (sequence.NextNumber < definition.NextNumber)
            {
                sequence.NextNumber = definition.NextNumber;
                sequence.UpdatedAt = DateTime.UtcNow;
                sequence.Version++;
            }
        }

        var transactionDefinitions = new[]
        {
            new SequenceSeed(LeadService.LeadDocumentType, "LD", 5, await db.Leads.CountAsync() + 1L),
            new SequenceSeed("OPPORTUNITY", "OPP", 4, await db.Opportunities.CountAsync() + 1L),
            new SequenceSeed("QUOTATION", "QT", 4, await db.Quotations.CountAsync() + 1L),
            new SequenceSeed("SALES_ORDER", "SO", 4, await db.SalesOrders.CountAsync() + 1L),
            new SequenceSeed(DocumentFlowService.OrderDeliveryDocumentType, "OD", 5, await db.OrderDeliveries.CountAsync() + 1L),
            new SequenceSeed(SalesInvoiceService.SalesInvoiceDocumentType, "SI", 5, await db.SalesInvoices.CountAsync() + 1L),
            new SequenceSeed(SalesInvoiceService.SalesInvoiceOpenItemDocumentType, "OIAR", 5, await db.OpenItems.CountAsync(x => x.SourceType == SalesInvoiceService.SalesInvoiceOpenItemSourceType) + 1L),
            new SequenceSeed("INVENTORY_RESERVATION", "RSV", 5, await db.InventoryReservations.CountAsync() + 1L),
            new SequenceSeed("INVENTORY_TRANSFER", "TR", 5, await db.InventoryTransfers.CountAsync() + 1L),
            new SequenceSeed("INVENTORY_ADJUSTMENT", "ADJ", 5, await db.InventoryAdjustments.CountAsync() + 1L),
            new SequenceSeed("STOCK_COUNT", "SC", 5, await db.InventoryStockCounts.CountAsync() + 1L),
            new SequenceSeed(GeneralJournalService.JournalEntryDocumentType, "GL", 5, await db.JournalEntries.CountAsync() + 1L),
            new SequenceSeed(PaymentService.PaymentDocumentType, "PAY", 5, await db.Payments.CountAsync() + 1L),
            new SequenceSeed(PurchasingService.PurchaseRequestDocumentType, "PRQ", 5, await db.PurchaseRequests.CountAsync() + 1L),
            new SequenceSeed(PurchasingService.PurchaseOrderDocumentType, "PO", 5, await db.PurchaseOrders.CountAsync() + 1L),
            new SequenceSeed(PurchasingService.PurchaseReceiptDocumentType, "GR", 5, await db.PurchaseReceipts.CountAsync() + 1L),
            new SequenceSeed(PurchasingService.SupplierInvoiceDocumentType, "API", 5, await db.SupplierInvoices.CountAsync() + 1L),
            new SequenceSeed(PurchasingService.SupplierInvoiceDocumentType + "_OPEN_ITEM", "OIAP", 5, await db.OpenItems.CountAsync(x => x.SourceType == "SupplierInvoice") + 1L),
            new SequenceSeed(ReportingService.ReportExecutionDocumentType, "REX", 6, await db.ReportExecutions.CountAsync() + 1L),
            new SequenceSeed("TASK", "TSK", 6, await db.WorkTasks.CountAsync() + 1L)
        };
        foreach (var definition in transactionDefinitions)
        {
            var sequence = await db.TransactionSequences.SingleOrDefaultAsync(
                x => x.DocumentType == definition.Type);
            if (sequence is null)
            {
                db.TransactionSequences.Add(new TransactionSequence
                {
                    DocumentType = definition.Type,
                    Prefix = definition.Prefix,
                    NumericLength = definition.NumericLength,
                    NextNumber = definition.NextNumber
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task EnsureFieldDefinitionsAsync(ApplicationDbContext db)
    {
        var definitions = new[]
        {
            Field(PermissionResources.Company, "code", "Kode", required: true),
            Field(PermissionResources.Company, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.Company, "legalName", "Nama Legal", required: true),
            Field(PermissionResources.Company, "displayName", "Nama Tampilan", required: true),
            Field(PermissionResources.Company, "taxId", "NPWP", sensitive: true),
            Field(PermissionResources.Company, "registrationNo", "Nomor Registrasi"),
            Field(PermissionResources.Company, "isPkp", "Status PKP", "Boolean"),
            Field(PermissionResources.Company, "businessEntityType", "Bentuk Usaha"),
            Field(PermissionResources.Company, "baseCurrencyId", "Mata Uang Dasar", "Reference", required: true),
            Field(PermissionResources.Company, "timezone", "Zona Waktu"),
            Field(PermissionResources.Company, "defaultLanguage", "Bahasa"),
            Field(PermissionResources.Company, "fiscalYearStartMonth", "Awal Tahun Fiskal", "Number"),
            Field(PermissionResources.Company, "address", "Alamat"),
            Field(PermissionResources.Company, "phone", "Telepon"),
            Field(PermissionResources.Company, "email", "Email"),
            Field(PermissionResources.Company, "website", "Website"),
            Field(PermissionResources.Company, "internalNote", "Catatan Internal"),

            Field(PermissionResources.Role, "code", "Kode", required: true),
            Field(PermissionResources.Role, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.Role, "name", "Nama", required: true),
            Field(PermissionResources.Role, "description", "Deskripsi"),
            Field(PermissionResources.Role, "isDefault", "Role Default", "Boolean"),
            Field(PermissionResources.Role, "priority", "Prioritas", "Number"),
            Field(PermissionResources.Role, "internalNote", "Catatan Internal"),

            Field(PermissionResources.User, "username", "Username", required: true),
            Field(PermissionResources.User, "email", "Email", required: true, sensitive: true),
            Field(PermissionResources.User, "fullName", "Nama Lengkap", required: true),
            Field(PermissionResources.User, "phone", "Telepon", sensitive: true),
            Field(PermissionResources.User, "defaultCompanyId", "Default Company", "Reference"),
            Field(PermissionResources.User, "defaultBranchId", "Default Branch", "Reference"),
            Field(PermissionResources.User, "defaultWarehouseId", "Default Warehouse", "Reference"),
            Field(PermissionResources.User, "preferredLanguage", "Bahasa"),
            Field(PermissionResources.User, "preferredTimezone", "Zona Waktu"),
            Field(PermissionResources.User, "status", "Status"),
            Field(PermissionResources.User, "mustChangePassword", "Wajib Ganti Password", "Boolean"),
            Field(PermissionResources.User, "internalNote", "Catatan Internal"),

            Field(PermissionResources.Setting, "module", "Modul", required: true),
            Field(PermissionResources.Setting, "settingKey", "Setting Key", required: true),
            Field(PermissionResources.Setting, "label", "Label", required: true),
            Field(PermissionResources.Setting, "dataType", "Tipe Data"),
            Field(PermissionResources.Setting, "scope", "Scope"),
            Field(PermissionResources.Setting, "value", "Nilai"),
            Field(PermissionResources.Setting, "prefix", "Awalan nomor"),
            Field(PermissionResources.Setting, "numericLength", "Jumlah digit nomor", "Number"),
            Field(PermissionResources.Setting, "isCritical", "Kritis", "Boolean"),

            Field(PermissionResources.Branch, "code", "Kode", required: true),
            Field(PermissionResources.Branch, "name", "Nama", required: true),
            Field(PermissionResources.Branch, "address", "Alamat"),
            Field(PermissionResources.Branch, "phone", "Telepon"),
            Field(PermissionResources.Branch, "email", "Email"),
            Field(PermissionResources.Branch, "isHeadOffice", "Head Office", "Boolean"),
            Field(PermissionResources.Warehouse, "code", "Kode", required: true),
            Field(PermissionResources.Warehouse, "name", "Nama", required: true),
            Field(PermissionResources.Warehouse, "warehouseType", "Tipe"),
            Field(PermissionResources.Warehouse, "address", "Alamat"),
            Field(PermissionResources.Warehouse, "allowNegativeStock", "Izinkan Stok Negatif", "Boolean"),
            Field(PermissionResources.Department, "code", "Kode", required: true),
            Field(PermissionResources.Department, "name", "Nama", required: true),
            Field(PermissionResources.Department, "managerUserId", "Manager", "Reference"),
            Field(PermissionResources.BusinessPartner, "code", "Kode", required: true),
            Field(PermissionResources.BusinessPartner, "name", "Nama", required: true),
            Field(PermissionResources.BusinessPartner, "partnerType", "Tipe Partner"),
            Field(PermissionResources.BusinessPartner, "taxId", "NPWP", sensitive: true),
            Field(PermissionResources.BusinessPartner, "phone", "Telepon"),
            Field(PermissionResources.BusinessPartner, "email", "Email"),
            Field(PermissionResources.BusinessPartner, "address", "Alamat"),
            Field(PermissionResources.BusinessPartner, "customerGroupId", "Customer Group", "Reference"),
            Field(PermissionResources.BusinessPartner, "supplierGroupId", "Supplier Group", "Reference"),
            Field(PermissionResources.SupplierQualification, "number", "Review number", required: true),
            Field(PermissionResources.SupplierQualification, "status", "Qualification status"),
            Field(PermissionResources.SupplierQualification, "validFrom", "Valid from", "Date"),
            Field(PermissionResources.SupplierQualification, "validTo", "Valid to", "Date"),
            Field(PermissionResources.SupplierQualification, "criteria", "Assessment and evidence", sensitive: true),
            Field(PermissionResources.SupplierQualification, "summary", "Review summary", sensitive: true),
            Field(PermissionResources.PurchaseRfq, "number", "RFQ number", required: true),
            Field(PermissionResources.PurchaseRfq, "status", "RFQ status"),
            Field(PermissionResources.PurchaseRfq, "lines", "RFQ source quantities", sensitive: true),
            Field(PermissionResources.PurchaseRfq, "bids", "Supplier commercial responses", sensitive: true),
            Field(PermissionResources.PurchaseRfq, "selectionReason", "Supplier selection reason", sensitive: true),
            Field(PermissionResources.BusinessPartnerGroup, "code", "Kode", required: true),
            Field(PermissionResources.BusinessPartnerGroup, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.BusinessPartnerGroup, "name", "Nama", required: true),
            Field(PermissionResources.BusinessPartnerGroup, "groupKind", "Jenis Group", required: true),
            Field(PermissionResources.BusinessPartnerGroup, "salesPriceListId", "Sales Price List", "Reference"),
            Field(PermissionResources.BusinessPartnerGroup, "purchasePriceListId", "Purchase Price List", "Reference"),
            Field(PermissionResources.BusinessPartnerGroup, "paymentTermId", "Payment Term", "Reference"),
            Field(PermissionResources.BusinessPartnerGroup, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.BusinessPartnerGroup, "internalNote", "Catatan Internal"),
            Field(PermissionResources.HolidayCalendar, "code", "Kode", required: true),
            Field(PermissionResources.HolidayCalendar, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.HolidayCalendar, "name", "Nama", required: true),
            Field(PermissionResources.HolidayCalendar, "companyId", "Company", "Reference", required: true),
            Field(PermissionResources.HolidayCalendar, "branchId", "Branch", "Reference"),
            Field(PermissionResources.HolidayCalendar, "holidayDate", "Tanggal", "Date", required: true),
            Field(PermissionResources.HolidayCalendar, "holidayType", "Tipe Holiday", required: true),
            Field(PermissionResources.HolidayCalendar, "isRecurringAnnual", "Berulang Tahunan", "Boolean"),
            Field(PermissionResources.HolidayCalendar, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.HolidayCalendar, "description", "Deskripsi"),
            Field(PermissionResources.Product, "code", "Kode", required: true),
            Field(PermissionResources.Product, "name", "Nama", required: true),
            Field(PermissionResources.Product, "description", "Deskripsi"),
            Field(PermissionResources.Product, "productType", "Tipe Produk"),
            Field(PermissionResources.Product, "defaultUom", "UOM"),
            Field(PermissionResources.Product, "trackingType", "Tracking"),
            Field(PermissionResources.Product, "unitPrice", "Harga", "Number"),
            Field(PermissionResources.Product, "categoryId", "Kategori", "Reference"),
            Field(PermissionResources.Product, "brandId", "Brand", "Reference"),
            Field(PermissionResources.Product, "productTypeMasterId", "Product Type", "Reference"),
            Field(PermissionResources.Product, "valuationMethod", "Metode Valuasi"),
            Field(PermissionResources.Product, "pickingStrategy", "Strategi Picking"),
            Field(PermissionResources.Product, "isSellable", "Dapat Dijual", "Boolean"),
            Field(PermissionResources.Product, "isPurchasable", "Dapat Dibeli", "Boolean"),
            Field(PermissionResources.Product, "isInventoryItem", "Item Inventory", "Boolean"),
            Field(PermissionResources.Inventory, "warehouseId", "Warehouse", "Reference", required: true),
            Field(PermissionResources.Inventory, "productId", "Product", "Reference", required: true),
            Field(PermissionResources.Inventory, "status", "Status"),
            Field(PermissionResources.Inventory, "quantity", "Quantity", "Number"),
            Field(PermissionResources.Inventory, "lotSerial", "Lot/Serial"),
            Field(PermissionResources.Inventory, "number", "Number"),
            Field(PermissionResources.Inventory, "uom", "UOM"),
            // Inventory editors share this domain registry, including planning and reason fields.
            Field(PermissionResources.Inventory, "destinationWarehouseId", "Transfer Warehouse", "Reference"),
            Field(PermissionResources.Inventory, "reasonId", "Adjustment Reason", "Reference"),
            Field(PermissionResources.Inventory, "documentDate", "Document Date", "Date"),
            Field(PermissionResources.Inventory, "name", "Adjustment Reason Name"),
            Field(PermissionResources.Inventory, "method", "Method / Allowed Type"),
            Field(PermissionResources.Inventory, "sourceType", "Source Type / Freeze Policy"),
            Field(PermissionResources.Inventory, "minimumQuantity", "Minimum Quantity", "Number"),
            Field(PermissionResources.Inventory, "maximumQuantity", "Maximum Quantity", "Number"),
            Field(PermissionResources.Inventory, "reorderPoint", "Reorder Point", "Number"),
            Field(PermissionResources.Inventory, "safetyStock", "Safety Stock", "Number"),
            Field(PermissionResources.Inventory, "orderMultiple", "Order Multiple", "Number"),
            Field(PermissionResources.Inventory, "leadTimeDays", "Lead Time Days", "Number"),
            Field(PermissionResources.Inventory, "flagA", "Blind Count / Attachment Required", "Boolean"),
            Field(PermissionResources.Inventory, "flagB", "Approval Required", "Boolean"),
            Field(PermissionResources.WorkOrder, "number", "Number"),
            Field(PermissionResources.WorkOrder, "status", "Status"),
            Field(PermissionResources.WorkOrder, "createdAt", "Created At", "DateTime"),
            Field(PermissionResources.WorkOrder, "branchId", "Branch", "Reference"),
            Field(PermissionResources.WorkOrder, "serviceCaseId", "Case", "Reference"),
            Field(PermissionResources.WorkOrder, "subject", "Subject"),
            Field(PermissionResources.WorkOrder, "description", "Description"),
            Field(PermissionResources.WorkOrder, "completionNote", "Completion Note"),
            Field(PermissionResources.WorkOrder, "serviceAddress", "Service Address"),
            Field(PermissionResources.WorkOrder, "workType", "Work Type"),
            Field(PermissionResources.WorkOrder, "priority", "Priority"),
            Field(PermissionResources.WorkOrder, "scheduledStart", "Scheduled Start", "DateTime"),
            Field(PermissionResources.WorkOrder, "scheduledEnd", "Scheduled End", "DateTime"),
            Field(PermissionResources.WorkOrder, "ownerUserId", "Owner", "Reference"),
            Field(PermissionResources.WorkOrderLineItem, "productId", "Product", "Reference"),
            Field(PermissionResources.WorkOrderLineItem, "description", "Description"),
            Field(PermissionResources.WorkOrderLineItem, "itemType", "Item Type"),
            Field(PermissionResources.WorkOrderLineItem, "plannedQuantity", "Planned Quantity", "Number"),
            Field(PermissionResources.WorkOrderLineItem, "actualQuantity", "Actual Quantity", "Number"),
            Field(PermissionResources.WorkOrderLineItem, "uom", "UOM"),
            Field(PermissionResources.WorkOrderLineItem, "outcomeNote", "Outcome Note"),
            Field(PermissionResources.WorkOrderLineItem, "unitCost", "Unit Cost", "Number", sensitive: true),
            Field(PermissionResources.WorkOrderLineItem, "plannedCost", "Planned Cost", "Number", sensitive: true),
            Field(PermissionResources.WorkOrderLineItem, "actualCost", "Actual Cost", "Number", sensitive: true),
            Field(PermissionResources.WorkOrderLineItem, "materialActualUnitCost", "Actual Material Unit Cost", "Number", sensitive: true),
            Field(PermissionResources.Opportunity, "number", "Nomor", required: true),
            Field(PermissionResources.Opportunity, "title", "Judul", required: true),
            Field(PermissionResources.Opportunity, "businessPartnerId", "Business Partner", "Reference", required: true),
            Field(PermissionResources.Opportunity, "ownerUserId", "Owner Sales", "Reference", required: true),
            Field(PermissionResources.Opportunity, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.Opportunity, "stage", "Pipeline Stage", required: true),
            Field(PermissionResources.Opportunity, "status", "Status", required: true),
            Field(PermissionResources.Opportunity, "probability", "Probability", "Number"),
            Field(PermissionResources.Opportunity, "estimatedValue", "Estimated Value", "Number"),
            Field(PermissionResources.Opportunity, "expectedCloseDate", "Expected Close Date", "Date", required: true),
            Field(PermissionResources.Opportunity, "source", "Source"),
            Field(PermissionResources.Opportunity, "leadScore", "Lead Score", "Number"),
            Field(PermissionResources.Opportunity, "wonLostReason", "Won/Lost Reason"),
            Field(PermissionResources.Opportunity, "activity.type", "Activity Type"),
            Field(PermissionResources.Opportunity, "activity.subject", "Activity Subject"),
            Field(PermissionResources.Opportunity, "activity.dueAt", "Activity Due", "DateTime"),
            Field(PermissionResources.Quotation, "number", "Nomor", required: true),
            Field(PermissionResources.Quotation, "opportunityId", "Opportunity", "Reference", required: true),
            Field(PermissionResources.Quotation, "customerId", "Customer", "Reference", required: true),
            Field(PermissionResources.Quotation, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.Quotation, "salesPriceListId", "Sales Price List", "Reference"),
            Field(PermissionResources.Quotation, "paymentTermId", "Payment Term", "Reference"),
            Field(PermissionResources.Quotation, "status", "Status", required: true),
            Field(PermissionResources.Quotation, "revisionNumber", "Revision", "Number"),
            Field(PermissionResources.Quotation, "quotationDate", "Quotation Date", "Date", required: true),
            Field(PermissionResources.Quotation, "validUntil", "Valid Until", "Date", required: true),
            Field(PermissionResources.Quotation, "exchangeRate", "Exchange Rate", "Number", required: true),
            Field(PermissionResources.Quotation, "subtotal", "Subtotal", "Number"),
            Field(PermissionResources.Quotation, "headerDiscountAmount", "Header Discount", "Number"),
            Field(PermissionResources.Quotation, "taxAmount", "Tax Amount", "Number"),
            Field(PermissionResources.Quotation, "grandTotal", "Grand Total", "Number"),
            Field(PermissionResources.Quotation, "requiresApproval", "Requires Approval", "Boolean"),
            Field(PermissionResources.Quotation, "approvalReason", "Approval Reason"),
            Field(PermissionResources.Quotation, "notes", "Notes"),
            Field(PermissionResources.Quotation, "termsAndConditions", "Terms and Conditions"),
            Field(PermissionResources.Quotation, "line.productId", "Line Product", "Reference", required: true),
            Field(PermissionResources.Quotation, "line.unitOfMeasureId", "Line UOM", "Reference"),
            Field(PermissionResources.Quotation, "line.quantity", "Line Quantity", "Number", required: true),
            Field(PermissionResources.Quotation, "line.baseUnitPrice", "Line Base Price", "Number", required: true),
            Field(PermissionResources.Quotation, "line.discountPercent", "Line Discount %", "Number"),
            Field(PermissionResources.Quotation, "line.taxPercent", "Line Tax %", "Number"),
            Field(PermissionResources.Quotation, "line.acceptedQuantity", "Line Accepted Quantity", "Number"),
            Field(PermissionResources.Quotation, "line.isAlternative", "Line Alternative", "Boolean"),
            Field(PermissionResources.SalesOrder, "number", "Nomor", required: true),
            Field(PermissionResources.SalesOrder, "quotationId", "Quotation", "Reference", required: true),
            Field(PermissionResources.SalesOrder, "customerId", "Customer", "Reference", required: true),
            Field(PermissionResources.SalesOrder, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.SalesOrder, "salesPriceListId", "Sales Price List", "Reference"),
            Field(PermissionResources.SalesOrder, "paymentTermId", "Payment Term", "Reference"),
            Field(PermissionResources.SalesOrder, "status", "Status", required: true),
            Field(PermissionResources.SalesOrder, "orderDate", "Order Date", "Date", required: true),
            Field(PermissionResources.SalesOrder, "exchangeRate", "Exchange Rate", "Number", required: true),
            Field(PermissionResources.SalesOrder, "subtotal", "Subtotal", "Number"),
            Field(PermissionResources.SalesOrder, "headerDiscountAmount", "Header Discount", "Number"),
            Field(PermissionResources.SalesOrder, "taxAmount", "Tax Amount", "Number"),
            Field(PermissionResources.SalesOrder, "grandTotal", "Grand Total", "Number"),
            Field(PermissionResources.SalesOrder, "requiresApproval", "Requires Approval", "Boolean"),
            Field(PermissionResources.SalesOrder, "approvalReason", "Approval/Close Reason"),
            Field(PermissionResources.SalesOrder, "notes", "Notes"),
            Field(PermissionResources.SalesOrder, "submittedAt", "Submitted At", "DateTime"),
            Field(PermissionResources.SalesOrder, "confirmedAt", "Confirmed At", "DateTime"),
            Field(PermissionResources.SalesOrder, "cancelledAt", "Cancelled At", "DateTime"),
            Field(PermissionResources.SalesOrder, "closedAt", "Closed At", "DateTime"),
            Field(PermissionResources.SalesOrder, "line.quotationLineId", "Line Quotation Line", "Reference"),
            Field(PermissionResources.SalesOrder, "line.productId", "Line Product", "Reference", required: true),
            Field(PermissionResources.SalesOrder, "line.unitOfMeasureId", "Line UOM", "Reference"),
            Field(PermissionResources.SalesOrder, "line.warehouseId", "Line Warehouse", "Reference"),
            Field(PermissionResources.SalesOrder, "line.quantity", "Line Quantity", "Number", required: true),
            Field(PermissionResources.SalesOrder, "line.baseUnitPrice", "Line Base Price", "Number", required: true),
            Field(PermissionResources.SalesOrder, "line.discountPercent", "Line Discount %", "Number"),
            Field(PermissionResources.SalesOrder, "line.taxPercent", "Line Tax %", "Number"),
            Field(PermissionResources.SalesOrder, "line.fulfillmentStatus", "Line Fulfillment Status"),
            Field(PermissionResources.SalesInvoice, "number", "Nomor", required: true),
            Field(PermissionResources.SalesInvoice, "branchId", "Branch", "Reference", required: true),
            Field(PermissionResources.SalesInvoice, "customerId", "Customer", "Reference", required: true),
            Field(PermissionResources.SalesInvoice, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.SalesInvoice, "paymentTermId", "Payment Term", "Reference"),
            Field(PermissionResources.SalesInvoice, "invoiceDate", "Invoice Date", "Date", required: true),
            Field(PermissionResources.SalesInvoice, "dueDate", "Due Date", "Date", required: true),
            Field(PermissionResources.SalesInvoice, "exchangeRateSnapshot", "Exchange Rate", "Number", required: true),
            Field(PermissionResources.SalesInvoice, "subtotalAmount", "Subtotal", "Number"),
            Field(PermissionResources.SalesInvoice, "discountAmount", "Discount", "Number"),
            Field(PermissionResources.SalesInvoice, "taxAmount", "Tax", "Number"),
            Field(PermissionResources.SalesInvoice, "freightAmount", "Freight", "Number"),
            Field(PermissionResources.SalesInvoice, "totalAmount", "Total", "Number"),
            Field(PermissionResources.SalesInvoice, "openItemId", "Open Item AR", "Reference"),
            Field(PermissionResources.SalesInvoice, "status", "Status", required: true),
            Field(PermissionResources.SalesInvoice, "note", "Notes"),
            Field(PermissionResources.SalesInvoice, "cancellationReason", "Cancel Reason"),
            Field(PermissionResources.SalesInvoice, "approvedAt", "Approved At", "DateTime"),
            Field(PermissionResources.SalesInvoice, "postedAt", "Posted At", "DateTime"),
            Field(PermissionResources.SalesInvoice, "cancelledAt", "Cancelled At", "DateTime"),
            Field(PermissionResources.SalesInvoice, "line.salesOrderId", "Line Sales Order", "Reference", required: true),
            Field(PermissionResources.SalesInvoice, "line.salesOrderLineId", "Line Sales Order Line", "Reference", required: true),
            Field(PermissionResources.SalesInvoice, "line.productId", "Line Product", "Reference", required: true),
            Field(PermissionResources.SalesInvoice, "line.unitOfMeasureId", "Line UOM", "Reference"),
            Field(PermissionResources.SalesInvoice, "line.warehouseId", "Line Warehouse", "Reference"),
            Field(PermissionResources.SalesInvoice, "line.quantity", "Line Quantity", "Number", required: true),
            Field(PermissionResources.SalesInvoice, "line.unitPrice", "Line Unit Price", "Number", required: true),
            Field(PermissionResources.SalesInvoice, "line.discountPercent", "Line Discount %", "Number"),
            Field(PermissionResources.SalesInvoice, "line.taxPercent", "Line Tax %", "Number"),
            Field(PermissionResources.SalesInvoice, "line.lineTotal", "Line Total", "Number"),
            Field(PermissionResources.Task, "number", "Nomor", required: true),
            Field(PermissionResources.Task, "title", "Judul", required: true),
            Field(PermissionResources.Task, "description", "Deskripsi"),
            Field(PermissionResources.Task, "sourceType", "Source Type"),
            Field(PermissionResources.Task, "priority", "Prioritas"),
            Field(PermissionResources.Task, "status", "Status"),
            Field(PermissionResources.Task, "startAt", "Waktu Mulai", "DateTime"),
            Field(PermissionResources.Task, "dueAt", "Due Date", "DateTime"),
            Field(PermissionResources.Task, "completedAt", "Waktu Selesai", "DateTime"),
            Field(PermissionResources.Position, "code", "Kode", required: true),
            Field(PermissionResources.Position, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.Position, "name", "Nama", required: true),
            Field(PermissionResources.Position, "departmentId", "Department", "Reference"),
            Field(PermissionResources.Position, "level", "Level", "Number"),
            Field(PermissionResources.Position, "isManagerial", "Managerial", "Boolean"),
            Field(PermissionResources.CustomField, "label", "Label"),
            Field(PermissionResources.CustomField, "description", "Description"),
            Field(PermissionResources.CustomField, "numberPrecision", "Number Precision", "Number"),
            Field(PermissionResources.CustomField, "numberScale", "Number Scale", "Number"),
            Field(PermissionResources.CustomField, "defaultKind", "Default Kind"),
            Field(PermissionResources.CustomField, "defaultValueJson", "Default Value"),
            Field(PermissionResources.CustomField, "optionsJson", "Options"),
            Field(PermissionResources.CustomField, "referenceResource", "Reference Resource"),
            Field(PermissionResources.CustomField, "allowMultiple", "Allow Multiple", "Boolean"),
            Field(PermissionResources.CustomField, "isRequired", "Required", "Boolean"),
            Field(PermissionResources.CustomField, "isSortable", "Sortable", "Boolean"),
            Field(PermissionResources.CustomField, "isFilterable", "Filterable", "Boolean"),
            Field(PermissionResources.CustomField, "isSearchable", "Searchable", "Boolean"),
            Field(PermissionResources.CustomField, "isExportable", "Exportable", "Boolean"),
            Field(PermissionResources.CustomField, "isSensitive", "Sensitive", "Boolean"),
            Field(PermissionResources.CustomField, "isUnique", "Unique", "Boolean"),
            Field(PermissionResources.FormConfiguration, "layoutJson", "Form Layout"),
            Field(PermissionResources.Workflow, "code", "Kode", required: true),
            Field(PermissionResources.Workflow, "name", "Nama", required: true),
            Field(PermissionResources.Workflow, "resource", "Resource", required: true),
            Field(PermissionResources.Workflow, "eventCode", "Event", required: true),
            Field(PermissionResources.Workflow, "status", "Status"),
            Field(PermissionResources.Workflow, "draftJson", "Draft Configuration"),
            Field(PermissionResources.Currency, "code", "Kode", required: true),
            Field(PermissionResources.Currency, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.Currency, "currencyCode", "Currency Code", required: true),
            Field(PermissionResources.Currency, "isoCode", "ISO Alpha Code"),
            Field(PermissionResources.Currency, "isoNumericCode", "ISO Numeric Code"),
            Field(PermissionResources.Currency, "name", "Nama", required: true),
            Field(PermissionResources.Currency, "symbol", "Simbol", required: true),
            Field(PermissionResources.Currency, "minorUnitDigits", "Digit Desimal", "Number", required: true),
            Field(PermissionResources.Currency, "roundingIncrement", "Rounding Increment", "Number", required: true),
            Field(PermissionResources.Currency, "symbolPosition", "Posisi Simbol", required: true),
            Field(PermissionResources.Currency, "isIsoCurrency", "ISO Currency", "Boolean"),
            Field(PermissionResources.Currency, "isSalesEnabled", "Sales Enabled", "Boolean"),
            Field(PermissionResources.Currency, "isPurchaseEnabled", "Purchase Enabled", "Boolean"),
            Field(PermissionResources.Currency, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.Currency, "internalNote", "Catatan Internal"),
            Field(PermissionResources.ExchangeRate, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.ExchangeRate, "baseCurrencyId", "Base Currency", "Reference", required: true),
            Field(PermissionResources.ExchangeRate, "rateDate", "Tanggal Rate", "Date", required: true),
            Field(PermissionResources.ExchangeRate, "rate", "Rate", "Number", required: true),
            Field(PermissionResources.ExchangeRate, "sourceType", "Sumber", required: true),
            Field(PermissionResources.ExchangeRate, "versionNo", "Version", "Number", required: true),
            Field(PermissionResources.ExchangeRate, "effectiveAt", "Effective At", "DateTime", required: true),
            Field(PermissionResources.ExchangeRate, "isCurrent", "Current", "Boolean"),

            Field(PermissionResources.SalesPriceList, "code", "Kode", required: true),
            Field(PermissionResources.SalesPriceList, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.SalesPriceList, "name", "Nama", required: true),
            Field(PermissionResources.SalesPriceList, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.SalesPriceList, "branchId", "Branch", "Reference"),
            Field(PermissionResources.SalesPriceList, "taxInclusive", "Tax Inclusive", "Boolean"),
            Field(PermissionResources.SalesPriceList, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.SalesPriceList, "internalNote", "Catatan Internal"),
            Field(PermissionResources.SalesPriceList, "version.validFrom", "Version Valid From", "Date", required: true),
            Field(PermissionResources.SalesPriceList, "version.validTo", "Version Valid To", "Date", required: true),
            Field(PermissionResources.SalesPriceList, "item.minimumQuantity", "Item Minimum Quantity", "Number", required: true),
            Field(PermissionResources.SalesPriceList, "item.unitPrice", "Item Unit Price", "Number", required: true),
            Field(PermissionResources.SalesPriceList, "item.internalNote", "Item Catatan Internal"),

            Field(PermissionResources.PurchasePriceList, "code", "Kode", required: true),
            Field(PermissionResources.PurchasePriceList, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.PurchasePriceList, "name", "Nama", required: true),
            Field(PermissionResources.PurchasePriceList, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.PurchasePriceList, "branchId", "Branch", "Reference"),
            Field(PermissionResources.PurchasePriceList, "taxInclusive", "Tax Inclusive", "Boolean"),
            Field(PermissionResources.PurchasePriceList, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.PurchasePriceList, "internalNote", "Catatan Internal"),
            Field(PermissionResources.PurchasePriceList, "version.validFrom", "Version Valid From", "Date", required: true),
            Field(PermissionResources.PurchasePriceList, "version.validTo", "Version Valid To", "Date", required: true),
            Field(PermissionResources.PurchasePriceList, "item.minimumQuantity", "Item Minimum Quantity", "Number", required: true),
            Field(PermissionResources.PurchasePriceList, "item.unitPrice", "Item Unit Price", "Number", required: true),
            Field(PermissionResources.PurchasePriceList, "item.internalNote", "Item Catatan Internal"),

            Field(PermissionResources.Bank, "code", "Kode", required: true),
            Field(PermissionResources.Bank, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.Bank, "bankCode", "Kode Bank", required: true),
            Field(PermissionResources.Bank, "name", "Nama", required: true),
            Field(PermissionResources.Bank, "shortName", "Nama Singkat"),
            Field(PermissionResources.Bank, "bankType", "Tipe", required: true),
            Field(PermissionResources.Bank, "countryCode", "Country", required: true),
            Field(PermissionResources.Bank, "swiftBic", "SWIFT/BIC"),
            Field(PermissionResources.Bank, "website", "Website"),
            Field(PermissionResources.Bank, "logoAttachmentId", "Logo", "Reference"),
            Field(PermissionResources.Bank, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.Bank, "internalNote", "Catatan Internal"),

            Field(PermissionResources.PartnerBankAccount, "code", "Kode", required: true),
            Field(PermissionResources.PartnerBankAccount, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.PartnerBankAccount, "businessPartnerId", "Business Partner", "Reference", required: true),
            Field(PermissionResources.PartnerBankAccount, "bankId", "Bank", "Reference", required: true),
            Field(PermissionResources.PartnerBankAccount, "bankBranchName", "Cabang Bank"),
            Field(PermissionResources.PartnerBankAccount, "accountNumber", "Nomor Rekening", sensitive: true, required: true),
            Field(PermissionResources.PartnerBankAccount, "accountHolderName", "Nama Pemilik", required: true),
            Field(PermissionResources.PartnerBankAccount, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.PartnerBankAccount, "swiftBic", "SWIFT/BIC"),
            Field(PermissionResources.PartnerBankAccount, "purpose", "Purpose", required: true),
            Field(PermissionResources.PartnerBankAccount, "verificationStatus", "Status Verifikasi"),
            Field(PermissionResources.PartnerBankAccount, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.PartnerBankAccount, "internalNote", "Catatan Internal"),

            Field(PermissionResources.PaymentTerm, "code", "Kode", required: true),
            Field(PermissionResources.PaymentTerm, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.PaymentTerm, "name", "Nama", required: true),
            Field(PermissionResources.PaymentTerm, "appliesTo", "Berlaku Untuk", required: true),
            Field(PermissionResources.PaymentTerm, "businessDayAdjustment", "Penyesuaian Hari Kerja", required: true),
            Field(PermissionResources.PaymentTerm, "description", "Deskripsi"),
            Field(PermissionResources.PaymentTerm, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.PaymentTerm, "internalNote", "Catatan Internal"),
            Field(PermissionResources.PaymentTerm, "line.sequenceNo", "Installment Sequence", "Number", required: true),
            Field(PermissionResources.PaymentTerm, "line.percentage", "Installment Percentage", "Number", required: true),
            Field(PermissionResources.PaymentTerm, "line.dueBasis", "Installment Due Basis", required: true),
            Field(PermissionResources.PaymentTerm, "line.dueDays", "Installment Due Days", "Number", required: true),
            Field(PermissionResources.PaymentTerm, "line.dayOfMonth", "Installment Day of Month", "Number"),
            Field(PermissionResources.PaymentTerm, "line.description", "Installment Description"),

            Field(PermissionResources.PaymentMethod, "code", "Kode", required: true),
            Field(PermissionResources.PaymentMethod, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.PaymentMethod, "name", "Nama", required: true),
            Field(PermissionResources.PaymentMethod, "methodType", "Tipe Method", required: true),
            Field(PermissionResources.PaymentMethod, "supportsInbound", "Dukung Inbound", "Boolean"),
            Field(PermissionResources.PaymentMethod, "supportsOutbound", "Dukung Outbound", "Boolean"),
            Field(PermissionResources.PaymentMethod, "requiresBankAccount", "Wajib Cash/Bank Account", "Boolean"),
            Field(PermissionResources.PaymentMethod, "requiresInstrument", "Wajib Instrument", "Boolean"),
            Field(PermissionResources.PaymentMethod, "supportsGateway", "Payment Gateway", "Boolean"),
            Field(PermissionResources.PaymentMethod, "clearingDays", "Clearing Days", "Number"),
            Field(PermissionResources.PaymentMethod, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.PaymentMethod, "internalNote", "Catatan Internal"),

            Field(PermissionResources.Payment, "number", "Nomor", required: true),
            Field(PermissionResources.Payment, "direction", "Direction", required: true),
            Field(PermissionResources.Payment, "branchId", "Branch", "Reference", required: true),
            Field(PermissionResources.Payment, "businessPartnerId", "Business Partner", "Reference"),
            Field(PermissionResources.Payment, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.Payment, "paymentMethodId", "Payment Method", "Reference", required: true),
            Field(PermissionResources.Payment, "cashBankAccountId", "Cash/Bank Account", "Reference"),
            Field(PermissionResources.Payment, "partnerBankAccountId", "Partner Bank Account", "Reference"),
            Field(PermissionResources.Payment, "transactionDate", "Transaction Date", "Date", required: true),
            Field(PermissionResources.Payment, "valueDate", "Value Date", "Date", required: true),
            Field(PermissionResources.Payment, "amount", "Amount", "Number", required: true),
            Field(PermissionResources.Payment, "appliedAmount", "Applied Amount", "Number"),
            Field(PermissionResources.Payment, "exchangeRateSnapshot", "Exchange Rate Snapshot", "Number"),
            Field(PermissionResources.Payment, "referenceNumber", "Reference Number"),
            Field(PermissionResources.Payment, "note", "Catatan"),
            Field(PermissionResources.Payment, "status", "Status", required: true),
            Field(PermissionResources.Payment, "reversalDate", "Reversal Date", "Date"),
            Field(PermissionResources.Payment, "reversalReason", "Reversal Reason"),
            Field(PermissionResources.Payment, "reversalJournalEntryId", "Reversal Journal", "Reference"),
            Field(PermissionResources.Payment, "withholding.taxCodeId", "Withholding Tax Code", "Reference"),
            Field(PermissionResources.Payment, "withholding.taxDate", "Withholding Recognition Date", "Date"),
            Field(PermissionResources.Payment, "withholding.consideration", "Withholding Consideration", "Number"),
            Field(PermissionResources.Payment, "withholding.amount", "Withholding Amount", "Number"),
            Field(PermissionResources.Payment, "withholding.certificateReference", "Withholding Certificate Reference"),
            Field(PermissionResources.Payment, "withholding.taxId", "Withholding Taxpayer Identity", sensitive: true),
            Field(PermissionResources.Payment, "allocation.openItemId", "Open Item", "Reference", required: true),
            Field(PermissionResources.Payment, "allocation.amount", "Allocation Amount", "Number", required: true),
            Field(PermissionResources.Payment, "allocation.discountAmount", "Discount Amount", "Number"),
            Field(PermissionResources.Payment, "allocation.writeOffAmount", "Write-off Amount", "Number"),
            Field(PermissionResources.Payment, "allocation.realizedFxGainLoss", "Realized FX", "Number"),
            Field(PermissionResources.Payment, "instrument.instrumentNumber", "Instrument Number"),
            Field(PermissionResources.Payment, "instrument.status", "Instrument Status"),

            Field(PermissionResources.Purchasing, "number", "Nomor", required: true),
            Field(PermissionResources.Purchasing, "documentKind", "Jenis Dokumen", required: true),
            Field(PermissionResources.Purchasing, "status", "Status", required: true),
            Field(PermissionResources.Purchasing, "revisionNo", "Revision", "Number"),
            Field(PermissionResources.Purchasing, "branchId", "Branch", "Reference", required: true),
            Field(PermissionResources.Purchasing, "departmentId", "Department", "Reference"),
            Field(PermissionResources.Purchasing, "warehouseId", "Warehouse", "Reference"),
            Field(PermissionResources.Purchasing, "requesterUserId", "Requester", "Reference"),
            Field(PermissionResources.Purchasing, "supplierId", "Supplier", "Reference"),
            Field(PermissionResources.Purchasing, "currencyId", "Currency", "Reference", required: true),
            Field(PermissionResources.Purchasing, "paymentTermId", "Payment Term", "Reference"),
            Field(PermissionResources.Purchasing, "requestDate", "Request Date", "Date"),
            Field(PermissionResources.Purchasing, "requiredDate", "Required Date", "Date"),
            Field(PermissionResources.Purchasing, "orderDate", "Order Date", "Date"),
            Field(PermissionResources.Purchasing, "receiptDate", "Receipt Date", "Date"),
            Field(PermissionResources.Purchasing, "invoiceDate", "Invoice Date", "Date"),
            Field(PermissionResources.Purchasing, "dueDate", "Due Date", "Date"),
            Field(PermissionResources.Purchasing, "supplierInvoiceNumber", "Nomor Invoice Supplier"),
            Field(PermissionResources.Purchasing, "productId", "Product", "Reference", required: true),
            Field(PermissionResources.Purchasing, "needType", "Need Type", required: true),
            Field(PermissionResources.Purchasing, "uom", "UOM", required: true),
            Field(PermissionResources.Purchasing, "requestedQuantity", "Requested Quantity", "Number"),
            Field(PermissionResources.Purchasing, "sourcedQuantity", "Sourced Quantity", "Number"),
            Field(PermissionResources.Purchasing, "orderedQuantity", "Ordered Quantity", "Number"),
            Field(PermissionResources.Purchasing, "receivedQuantity", "Received Quantity", "Number"),
            Field(PermissionResources.Purchasing, "acceptedQuantity", "Accepted Quantity", "Number"),
            Field(PermissionResources.Purchasing, "rejectedQuantity", "Rejected Quantity", "Number"),
            Field(PermissionResources.Purchasing, "invoicedQuantity", "Invoiced Quantity", "Number"),
            Field(PermissionResources.Purchasing, "estimatedUnitPrice", "Estimated Unit Price", "Number"),
            Field(PermissionResources.Purchasing, "unitPrice", "Unit Price", "Number"),
            Field(PermissionResources.Purchasing, "discountAmount", "Discount Amount", "Number"),
            Field(PermissionResources.Purchasing, "taxAmount", "Tax Amount", "Number"),
            Field(PermissionResources.Purchasing, "freightAmount", "Freight Amount", "Number"),
            Field(PermissionResources.Purchasing, "subtotalAmount", "Subtotal Amount", "Number"),
            Field(PermissionResources.Purchasing, "totalAmount", "Total Amount", "Number"),
            Field(PermissionResources.Purchasing, "openItemId", "Open Item AP", "Reference"),
            Field(PermissionResources.Purchasing, "threeWayMatchStatus", "Three-way Match Status"),
            Field(PermissionResources.Purchasing, "quantityVariance", "Quantity Variance", "Number"),
            Field(PermissionResources.Purchasing, "amountVariance", "Amount Variance", "Number"),
            Field(PermissionResources.Purchasing, "note", "Catatan Internal"),

            Field(PermissionResources.Reporting, "code", "Kode", required: true),
            Field(PermissionResources.Reporting, "name", "Nama", required: true),
            Field(PermissionResources.Reporting, "datasetCode", "Dataset", required: true),
            Field(PermissionResources.Reporting, "reportType", "Report Type", required: true),
            Field(PermissionResources.Reporting, "status", "Status", required: true),
            Field(PermissionResources.Reporting, "requiredResource", "Required Resource", required: true),
            Field(PermissionResources.Reporting, "columnJson", "Column Builder", "Json", required: true),
            Field(PermissionResources.Reporting, "filterJson", "Filter Builder", "Json"),
            Field(PermissionResources.Reporting, "sortJson", "Sort Builder", "Json"),
            Field(PermissionResources.Reporting, "groupJson", "Grouping Builder", "Json"),
            Field(PermissionResources.Reporting, "aggregateJson", "Aggregate Builder", "Json"),
            Field(PermissionResources.Reporting, "calculatedFieldJson", "Calculated Field", "Json"),
            Field(PermissionResources.Reporting, "visualizationJson", "Visualization", "Json"),
            Field(PermissionResources.Reporting, "previewRowLimit", "Preview Row Limit", "Number"),
            Field(PermissionResources.Reporting, "isSystem", "System Report", "Boolean"),
            Field(PermissionResources.Reporting, "savedView.scope", "Saved View Scope", required: true),
            Field(PermissionResources.Reporting, "savedView.filterJson", "Saved Filter", "Json"),
            Field(PermissionResources.Reporting, "savedView.sortJson", "Saved Sort", "Json"),
            Field(PermissionResources.Reporting, "savedView.columnJson", "Saved Column", "Json"),
            Field(PermissionResources.Reporting, "dashboard.ownerType", "Dashboard Owner Type", required: true),
            Field(PermissionResources.Reporting, "dashboard.layoutJson", "Dashboard Layout", "Json"),
            Field(PermissionResources.Reporting, "widget.widgetType", "Widget Type", required: true),
            Field(PermissionResources.Reporting, "widget.configurationJson", "Widget Configuration", "Json"),
            Field(PermissionResources.Reporting, "schedule.frequency", "Schedule Frequency", required: true),
            Field(PermissionResources.Reporting, "schedule.timezone", "Schedule Timezone", required: true),
            Field(PermissionResources.Reporting, "schedule.outputFormatsJson", "Schedule Output Formats", "Json"),
            Field(PermissionResources.Reporting, "schedule.recipientUserIdsJson", "Schedule Recipients", "Json", sensitive: true),
            Field(PermissionResources.Reporting, "schedule.emailAttachmentEnabled", "Email Attachment", "Boolean"),
            Field(PermissionResources.Reporting, "execution.number", "Execution Number"),
            Field(PermissionResources.Reporting, "execution.asOfDate", "As-of Date", "Date"),
            Field(PermissionResources.Reporting, "execution.outputFormat", "Output Format"),
            Field(PermissionResources.Reporting, "execution.rowCount", "Row Count", "Number"),
            Field(PermissionResources.Reporting, "execution.snapshotKey", "Snapshot Key", sensitive: true),
            Field(PermissionResources.Reporting, "export.fileName", "Export File Name"),
            Field(PermissionResources.Reporting, "export.maskingApplied", "Masking Applied", "Boolean"),
            Field(PermissionResources.Reporting, "export.expiresAt", "Secure Link Expires At", "DateTime"),

            Field(PermissionResources.FinanceAccount, "code", "Kode Internal", required: true),
            Field(PermissionResources.FinanceAccount, "referenceCode", "Kode Referensi"),
            Field(PermissionResources.FinanceAccount, "accountNumber", "Account Number", required: true),
            Field(PermissionResources.FinanceAccount, "name", "Nama Account", required: true),
            Field(PermissionResources.FinanceAccount, "parentAccountId", "Parent Account", "Reference"),
            Field(PermissionResources.FinanceAccount, "accountTypeId", "Account Type", "Reference", required: true),
            Field(PermissionResources.FinanceAccount, "accountSubtypeId", "Account Subtype", "Reference", required: true),
            Field(PermissionResources.FinanceAccount, "normalBalance", "Normal Balance", required: true),
            Field(PermissionResources.FinanceAccount, "isPostable", "Postable", "Boolean"),
            Field(PermissionResources.FinanceAccount, "isControlAccount", "Control Account", "Boolean"),
            Field(PermissionResources.FinanceAccount, "allowManualJournal", "Allow Manual Journal", "Boolean"),
            Field(PermissionResources.FinanceAccount, "requiresReconciliation", "Requires Reconciliation", "Boolean"),
            Field(PermissionResources.FinanceAccount, "currencyId", "Fixed Currency", "Reference"),
            Field(PermissionResources.FinanceAccount, "systemAccountKey", "System Account Key"),
            Field(PermissionResources.FinanceAccount, "status", "Status", required: true),
            Field(PermissionResources.FinanceAccount, "internalNote", "Catatan Internal"),
            Field(PermissionResources.FinanceAccount, "subtype.name", "Subtype Name", required: true),
            Field(PermissionResources.FinanceAccount, "subtype.accountTypeId", "Subtype Account Type", "Reference", required: true),
            Field(PermissionResources.FinanceAccount, "subtype.systemBehaviorKey", "Subtype System Behavior", required: true),
            Field(PermissionResources.FinanceAccount, "subtype.isActive", "Subtype Active", "Boolean"),

            Field(PermissionResources.GeneralJournal, "number", "Nomor", required: true),
            Field(PermissionResources.GeneralJournal, "schedule.definition", "Journal schedule definition"),
            Field(PermissionResources.GeneralJournal, "budget.definition", "Budget definition and commitments"),
            Field(PermissionResources.GeneralJournal, "fx.definition", "Foreign monetary source and FX valuation definition"),
            Field(PermissionResources.GeneralJournal, "branchId", "Branch", "Reference", required: true),
            Field(PermissionResources.GeneralJournal, "fiscalPeriodId", "Fiscal Period", "Reference", required: true),
            Field(PermissionResources.GeneralJournal, "currencyId", "Currency", "Reference"),
            Field(PermissionResources.GeneralJournal, "documentDate", "Document Date", "Date", required: true),
            Field(PermissionResources.GeneralJournal, "postingDate", "Posting Date", "Date", required: true),
            Field(PermissionResources.GeneralJournal, "sourceType", "Source Type", required: true),
            Field(PermissionResources.GeneralJournal, "sourceNumber", "Source Number"),
            Field(PermissionResources.GeneralJournal, "referenceNumber", "Reference Number"),
            Field(PermissionResources.GeneralJournal, "description", "Description", required: true),
            Field(PermissionResources.GeneralJournal, "status", "Status", required: true),
            Field(PermissionResources.GeneralJournal, "totalDebit", "Total Debit", "Number"),
            Field(PermissionResources.GeneralJournal, "totalCredit", "Total Credit", "Number"),
            Field(PermissionResources.GeneralJournal, "reversalOfJournalEntryId", "Reversal Of", "Reference"),
            Field(PermissionResources.GeneralJournal, "reversalJournalEntryId", "Reversal Journal", "Reference"),
            Field(PermissionResources.GeneralJournal, "submittedAt", "Submitted At", "DateTime"),
            Field(PermissionResources.GeneralJournal, "approvedAt", "Approved At", "DateTime"),
            Field(PermissionResources.GeneralJournal, "postedAt", "Posted At", "DateTime"),
            Field(PermissionResources.GeneralJournal, "cancelledAt", "Cancelled At", "DateTime"),
            Field(PermissionResources.GeneralJournal, "reversedAt", "Reversed At", "DateTime"),
            Field(PermissionResources.GeneralJournal, "line.lineNumber", "Line Number", "Number", required: true),
            Field(PermissionResources.GeneralJournal, "line.financeAccountId", "Line Finance Account", "Reference", required: true),
            Field(PermissionResources.GeneralJournal, "line.departmentId", "Line Department", "Reference"),
            Field(PermissionResources.GeneralJournal, "line.businessPartnerId", "Line Business Partner", "Reference"),
            Field(PermissionResources.GeneralJournal, "line.productId", "Line Product", "Reference"),
            Field(PermissionResources.GeneralJournal, "line.currencyId", "Line Currency", "Reference"),
            Field(PermissionResources.GeneralJournal, "line.debitAmount", "Line Debit", "Number"),
            Field(PermissionResources.GeneralJournal, "line.creditAmount", "Line Credit", "Number"),
            Field(PermissionResources.GeneralJournal, "line.exchangeRateSnapshot", "Line Exchange Rate", "Number"),
            Field(PermissionResources.GeneralJournal, "line.description", "Line Description"),

            Field(PermissionResources.TaxCode, "code", "Kode Internal", required: true),
            Field(PermissionResources.TaxCode, "referenceCode", "Reference Code"),
            Field(PermissionResources.TaxCode, "governmentCode", "Government Code"),
            Field(PermissionResources.TaxCode, "name", "Nama", required: true),
            Field(PermissionResources.TaxCode, "taxType", "Tax Type", required: true),
            Field(PermissionResources.TaxCode, "appliesTo", "Applies To", required: true),
            Field(PermissionResources.TaxCode, "calculationMethod", "Calculation Method", required: true),
            Field(PermissionResources.TaxCode, "roundingLevel", "Rounding Level", required: true),
            Field(PermissionResources.TaxCode, "calculationSequence", "Calculation Sequence", "Number", required: true),
            Field(PermissionResources.TaxCode, "isWithholding", "Withholding", "Boolean"),
            Field(PermissionResources.TaxCode, "isRecoverable", "Recoverable", "Boolean"),
            Field(PermissionResources.TaxCode, "inputTaxAccountId", "Input Tax Account", "Reference"),
            Field(PermissionResources.TaxCode, "outputTaxAccountId", "Output Tax Account", "Reference"),
            Field(PermissionResources.TaxCode, "payableAccountId", "Payable Account", "Reference"),
            Field(PermissionResources.TaxCode, "receivableAccountId", "Receivable Account", "Reference"),
            Field(PermissionResources.TaxCode, "isActive", "Aktif", "Boolean"),
            Field(PermissionResources.TaxCode, "internalNote", "Catatan Internal"),
            Field(PermissionResources.TaxCode, "ratePercentage", "Rate Percentage", "Number"),
            Field(PermissionResources.TaxCode, "fixedAmount", "Fixed Amount", "Number"),
            Field(PermissionResources.TaxCode, "taxableBaseNumerator", "DPP Numerator", "Number"),
            Field(PermissionResources.TaxCode, "taxableBaseDenominator", "DPP Denominator", "Number"),
            Field(PermissionResources.TaxCode, "compoundOnPrevious", "Compound On Previous", "Boolean"),
            Field(PermissionResources.TaxCode, "validFrom", "Valid From", "Date", required: true),
            Field(PermissionResources.TaxCode, "validTo", "Valid To", "Date", required: true),

            Field(PermissionResources.FiscalPeriod, "code", "Fiscal Year Code", required: true),
            Field(PermissionResources.FiscalPeriod, "referenceCode", "Reference Code"),
            Field(PermissionResources.FiscalPeriod, "name", "Nama Fiscal Year", required: true),
            Field(PermissionResources.FiscalPeriod, "calendarType", "Calendar Type", required: true),
            Field(PermissionResources.FiscalPeriod, "startDate", "Start Date", "Date", required: true),
            Field(PermissionResources.FiscalPeriod, "endDate", "End Date", "Date", required: true),
            Field(PermissionResources.FiscalPeriod, "status", "Status", required: true),
            Field(PermissionResources.FiscalPeriod, "period.periodNo", "Period Number", "Number", required: true),
            Field(PermissionResources.FiscalPeriod, "period.name", "Nama Fiscal Period", required: true),
            Field(PermissionResources.FiscalPeriod, "period.startDate", "Period Start Date", "Date", required: true),
            Field(PermissionResources.FiscalPeriod, "period.endDate", "Period End Date", "Date", required: true),
            Field(PermissionResources.FiscalPeriod, "period.status", "Period Status", required: true),
            Field(PermissionResources.FiscalPeriod, "lock.module", "Module Lock"),
            Field(PermissionResources.FiscalPeriod, "lock.status", "Module Lock Status"),
            Field(PermissionResources.FiscalPeriod, "lock.reason", "Module Lock Reason"),
            Field(PermissionResources.FiscalPeriod, "reopen.reason", "Reopen Reason"),
            Field(PermissionResources.FiscalPeriod, "postingException.reason", "Posting Exception Reason", sensitive: true)
        };

                definitions = definitions.Concat(SOPAPPLICATION.MasterData.DistributionFields.Partner.Select(x => Field(PermissionResources.BusinessPartner, x.Key, x.Label, x.Type == "checkbox" ? "Boolean" : x.Type == "number" ? "Number" : x.Type == "reference" ? "Reference" : x.Type == "date" ? "Date" : "Text", sensitive: x.Sensitive)))
            .Concat(SOPAPPLICATION.MasterData.DistributionFields.Product.Select(x => Field(PermissionResources.Product, x.Key, x.Label, x.Type == "reference" ? "Reference" : x.Type == "number" ? "Number" : "Text"))).ToArray();
        definitions = definitions.Concat(new[]
        {
            Field("INVENTORY", "stockValue", "Stock Value", "Number", sensitive: true), Field("INVENTORY", "postingDate", "Posting Date", "Date"),
            Field("INVENTORY", "sourceNumber", "Source Number"), Field("INVENTORY", "condition", "Item Condition"), Field("INVENTORY", "ageDays", "Age Days", "Number"), Field("INVENTORY", "note", "Note"), Field("INVENTORY", "createdBy", "User", "Reference"),
            Field("PAYMENT", "balanceSide", "Advance / Refund Party"), Field("PAYMENT", "feeAmount", "Fee", "Number"), Field("PAYMENT", "allocation.feeAmount", "Allocation Fee", "Number"),
            Field("PAYMENT", "openItem.number", "Invoice"), Field("PAYMENT", "openItem.type", "Open Item Type"), Field("PAYMENT", "openItem.date", "Invoice Date", "Date"), Field("PAYMENT", "openItem.dueDate", "Due Date", "Date"),
            Field("PAYMENT", "openItem.currency", "Currency"), Field("PAYMENT", "openItem.amount", "Original Amount", "Number"), Field("PAYMENT", "openItem.settled", "Settled Amount", "Number"), Field("PAYMENT", "openItem.outstanding", "Outstanding Amount", "Number"), Field("PAYMENT", "openItem.ageDays", "Age Days", "Number"), Field("PAYMENT", "openItem.ageBucket", "Age Bucket"),
            Field("SALES_INVOICE", "salespersonId", "Salesperson", "Reference"), Field("SALES_INVOICE", "referenceNumber", "Reference Number"), Field("SALES_INVOICE", "referenceDate", "Reference Date", "Date"), Field("SALES_INVOICE", "deliveryNoteNumber", "Delivery Note Number"), Field("SALES_INVOICE", "taxInvoiceNumber", "Tax Invoice Number"),
            Field("SALES_INVOICE", "createdBy", "User", "Reference"), Field("SALES_INVOICE", "createdAt", "Input Date", "DateTime"), Field("PURCHASING", "createdBy", "User", "Reference"), Field("PURCHASING", "createdAt", "Input Date", "DateTime"), Field("PURCHASING", "referenceNumber", "Reference Number")
        }).DistinctBy(x => (x.Resource, x.FieldKey)).ToArray();
        var legacyMinorDigits = await db.FieldDefinitions.SingleOrDefaultAsync(
            x => x.Resource == PermissionResources.Currency &&
                 x.FieldKey == "minorDigits");
        if (legacyMinorDigits is not null)
        {
            legacyMinorDigits.IsActive = false;
            legacyMinorDigits.UpdatedAt = DateTime.UtcNow;
        }
        var legacyBaseCurrency = await db.FieldDefinitions.SingleOrDefaultAsync(
            x => x.Resource == PermissionResources.Company &&
                 x.FieldKey == "baseCurrency");
        if (legacyBaseCurrency is not null)
        {
            legacyBaseCurrency.IsActive = false;
            legacyBaseCurrency.UpdatedAt = DateTime.UtcNow;
        }

        var orderByResource = await db.FieldDefinitions
            .GroupBy(x => x.Resource)
            .Select(x => new
            {
                Resource = x.Key,
                MaximumOrder = x.Max(y => y.DefaultFormOrder)
            })
            .ToDictionaryAsync(x => x.Resource, x => x.MaximumOrder);
        var existingFields = (await db.FieldDefinitions.Select(x => new { x.Resource, x.FieldKey }).ToListAsync())
            .Select(x => (x.Resource, x.FieldKey)).ToHashSet();
        foreach (var definition in definitions)
        {
            if (!existingFields.Add((definition.Resource, definition.FieldKey)))
            {
                continue;
            }

            var order = orderByResource.GetValueOrDefault(definition.Resource) + 1;
            orderByResource[definition.Resource] = order;
            db.FieldDefinitions.Add(new FieldDefinition
            {
                Resource = definition.Resource,
                FieldKey = definition.FieldKey,
                Name = definition.Name,
                DataType = definition.DataType,
                IsRequiredSystem = definition.Required,
                IsSensitive = definition.Sensitive,
                DefaultTableOrder = order,
                DefaultFormOrder = order
            });
        }

        await db.SaveChangesAsync();
    }

    private static async Task EnsureRoleFieldAccessAsync(
        ApplicationDbContext db,
        Guid administratorRoleId)
    {
        var roles = await db.Roles.Where(x => !x.IsDeleted).ToListAsync();
        var fields = await db.FieldDefinitions.Where(x => x.IsActive).ToListAsync();
        var viewAccess = await db.RolePermissions
            .Where(x => x.Action == PermissionActions.View && x.IsAllowed)
            .Select(x => new { x.RoleId, x.Resource })
            .ToListAsync();
        var existingAccess = (await db.RoleFieldAccesses.Select(x => new { x.RoleId, x.FieldDefinitionId }).ToListAsync())
            .Select(x => (x.RoleId, x.FieldDefinitionId)).ToHashSet();

        foreach (var role in roles)
        {
            var resources = role.Id == administratorRoleId
                ? fields.Select(x => x.Resource).Distinct().ToHashSet()
                : viewAccess.Where(x => x.RoleId == role.Id)
                    .Select(x => x.Resource).ToHashSet();
            foreach (var field in fields.Where(x =>
                         resources.Contains(x.Resource) &&
                         (x.IsSystem || role.Id == administratorRoleId)))
            {
                if (!existingAccess.Add((role.Id, field.Id)))
                {
                    continue;
                }

                db.RoleFieldAccesses.Add(new RoleFieldAccess
                {
                    RoleId = role.Id,
                    FieldDefinitionId = field.Id,
                    TableVisible = field.SupportsTable,
                    TableOrder = field.SupportsTable ? field.DefaultTableOrder : 0,
                    FormVisible = field.SupportsForm,
                    FormOrder = field.SupportsForm ? field.DefaultFormOrder : 0,
                    IsReadOnly = false,
                    CanViewUnmasked = role.Id == administratorRoleId
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task EnsureScopePoliciesAsync(
        ApplicationDbContext db,
        Guid administratorRoleId)
    {
        var assignments = await db.UserRoles.ToListAsync();
        var existingScopes = (await db.UserRoleScopePolicies.Select(x => new { x.UserId, x.RoleId, x.DimensionType }).ToListAsync())
            .Select(x => (x.UserId, x.RoleId, x.DimensionType)).ToHashSet();
        foreach (var assignment in assignments)
        {
            foreach (var dimension in ScopeDimensions.All)
            {
                if (!existingScopes.Add((assignment.UserId, assignment.RoleId, dimension)))
                {
                    continue;
                }

                db.UserRoleScopePolicies.Add(new UserRoleScopePolicy
                {
                    UserId = assignment.UserId,
                    RoleId = assignment.RoleId,
                    DimensionType = dimension,
                    ScopeMode = assignment.RoleId == administratorRoleId
                        ? ScopeModes.All
                        : ScopeModes.None
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task<long> NextNumberAsync(
        IQueryable<string> query,
        string prefix)
    {
        var codes = await query.ToListAsync();
        return codes.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => long.TryParse(x[prefix.Length..], out var value) ? value : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;
    }

    private static FieldSeed Field(
        string resource,
        string key,
        string name,
        string dataType = "Text",
        bool required = false,
        bool sensitive = false)
        => new(resource, key, name, dataType, required, sensitive);

    private sealed record SequenceSeed(
        string Type,
        string Prefix,
        int NumericLength,
        long NextNumber);

    private sealed record FieldSeed(
        string Resource,
        string FieldKey,
        string Name,
        string DataType,
        bool Required,
        bool Sensitive);
}
