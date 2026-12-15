using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Workflow;

public sealed class TaskReferenceResolver(ApplicationDbContext db)
    : ITaskReferenceResolver
{
    public async Task<TaskRecordReference?> ResolveAsync(
        string? resource,
        Guid? entityId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(resource) || !entityId.HasValue)
            return null;

        var id = entityId.Value;
        return resource.Trim().ToUpperInvariant() switch
        {
            PermissionResources.FiscalPeriod =>
                await FiscalPeriodAsync(id, cancellationToken),
            PermissionResources.Opportunity =>
                await OpportunityAsync(id, cancellationToken),
            PermissionResources.Quotation =>
                await QuotationAsync(id, cancellationToken),
            PermissionResources.SalesOrder =>
                await SalesOrderAsync(id, cancellationToken),
            PermissionResources.SalesInvoice =>
                await SalesInvoiceAsync(id, cancellationToken),
            PermissionResources.Purchasing =>
                await PurchasingAsync(id, cancellationToken),
            PermissionResources.SupplierQualification => await SupplierQualificationAsync(id, cancellationToken),
            PermissionResources.PurchaseRfq => await PurchaseRfqAsync(id, cancellationToken),
            PermissionResources.Payment =>
                await PaymentAsync(id, cancellationToken),
            PermissionResources.GeneralJournal =>
                await GeneralJournalAsync(id, cancellationToken),
            PermissionResources.Inventory =>
                await InventoryAsync(id, cancellationToken),
            PermissionResources.Workflow =>
                await WorkflowAsync(id, cancellationToken),
            PermissionResources.Task =>
                await TaskAsync(id, cancellationToken),
            PermissionResources.Position =>
                await PositionAsync(id, cancellationToken),
            PermissionResources.Setting =>
                await SettingAsync(id, cancellationToken),
            PermissionResources.CustomField =>
                await CustomFieldAsync(id, cancellationToken),
            PermissionResources.FormConfiguration =>
                await FormAsync(id, cancellationToken),
            PermissionResources.Reporting =>
                await ReportAsync(id, cancellationToken),
            PermissionResources.Company =>
                await CompanyAsync(id, cancellationToken),
            PermissionResources.BusinessPartner =>
                await BusinessPartnerAsync(id, cancellationToken),
            PermissionResources.Product =>
                await ProductAsync(id, cancellationToken),
            PermissionResources.Branch =>
                await BranchAsync(id, cancellationToken),
            PermissionResources.Warehouse =>
                await WarehouseAsync(id, cancellationToken),
            PermissionResources.Department =>
                await DepartmentAsync(id, cancellationToken),
            PermissionResources.Currency =>
                await CurrencyAsync(id, cancellationToken),
            _ => null
        };
    }

    private async Task<TaskRecordReference?> FiscalPeriodAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await (
            from period in db.FiscalPeriods.AsNoTracking()
            join year in db.FiscalYears.AsNoTracking()
                on period.FiscalYearId equals year.Id
            where period.Id == id
            select new { year.Code, period.PeriodNo, period.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null
            ? null
            : Ref($"{item.Code}-P{item.PeriodNo:00}", item.Name,
                "/FiscalCalendar/Period");
    }

    private async Task<TaskRecordReference?> OpportunityAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Opportunities.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.Title })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number, item.Title,
            "/Opportunities/Overview");
    }

    private async Task<TaskRecordReference?> QuotationAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await (
            from quotation in db.Quotations.AsNoTracking()
            join opportunity in db.Opportunities.AsNoTracking()
                on quotation.OpportunityId equals opportunity.Id
            where quotation.Id == id
            select new { quotation.Number, opportunity.Title })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number, item.Title,
            "/Quotations/Overview");
    }

    private async Task<TaskRecordReference?> SalesOrderAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await (
            from order in db.SalesOrders.AsNoTracking()
            join customer in db.BusinessPartners.AsNoTracking()
                on order.CustomerId equals customer.Id
            where order.Id == id
            select new { order.Number, customer.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number, item.Name,
            "/SalesOrders/Overview");
    }

    private async Task<TaskRecordReference?> SalesInvoiceAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await (
            from invoice in db.SalesInvoices.AsNoTracking()
            join customer in db.BusinessPartners.AsNoTracking()
                on invoice.CustomerId equals customer.Id
            where invoice.Id == id
            select new { invoice.Number, customer.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number, item.Name,
            "/SalesInvoices/Overview");
    }

    private async Task<TaskRecordReference?> PurchasingAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var request = await (
            from item in db.PurchaseRequests.AsNoTracking()
            join department in db.Departments.AsNoTracking()
                on item.DepartmentId equals department.Id
            where item.Id == id
            select new { item.Number, department.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (request is not null)
            return Ref(request.Number, request.Name, "/Purchasing/Overview", "request");

        var order = await (
            from item in db.PurchaseOrders.AsNoTracking()
            join supplier in db.BusinessPartners.AsNoTracking()
                on item.SupplierId equals supplier.Id
            where item.Id == id
            select new { item.Number, supplier.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (order is not null)
            return Ref(order.Number, order.Name, "/Purchasing/Overview", "order");

        var receipt = await (
            from item in db.PurchaseReceipts.AsNoTracking()
            join supplier in db.BusinessPartners.AsNoTracking()
                on item.SupplierId equals supplier.Id
            where item.Id == id
            select new { item.Number, supplier.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (receipt is not null)
            return Ref(receipt.Number, receipt.Name, "/Purchasing/Overview", "receipt");

        var invoice = await (
            from item in db.SupplierInvoices.AsNoTracking()
            join supplier in db.BusinessPartners.AsNoTracking()
                on item.SupplierId equals supplier.Id
            where item.Id == id
            select new { item.Number, supplier.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (invoice is not null)
            return Ref(invoice.Number, invoice.Name, "/Purchasing/Overview", "invoice");

        // Kompatibilitas untuk task backorder lama yang tersimpan sebagai PURCHASING.
        return await SalesOrderAsync(id, cancellationToken);
    }

    private async Task<TaskRecordReference?> PaymentAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await (
            from payment in db.Payments.AsNoTracking()
            join partner in db.BusinessPartners.AsNoTracking()
                on payment.BusinessPartnerId equals partner.Id into partners
            from partner in partners.DefaultIfEmpty()
            where payment.Id == id
            select new
            {
                payment.Number,
                Name = partner == null ? payment.Direction : partner.Name
            })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number, item.Name,
            "/Payments/Overview", "payment");
    }

    private async Task<TaskRecordReference?> GeneralJournalAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.JournalEntries.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.Description })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number,
            string.IsNullOrWhiteSpace(item.Description) ? "General Journal" : item.Description,
            "/GeneralJournals/Overview");
    }

    private async Task<TaskRecordReference?> InventoryAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var reservation = await db.InventoryReservations.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.SourceNumber })
            .SingleOrDefaultAsync(cancellationToken);
        if (reservation is not null)
            return Ref(reservation.Number, reservation.SourceNumber,
                "/Inventory/Overview", "reservation");

        var transfer = await db.InventoryTransfers.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.Status })
            .SingleOrDefaultAsync(cancellationToken);
        if (transfer is not null)
            return Ref(transfer.Number, transfer.Status,
                "/Inventory/Overview", "transfer");

        var adjustment = await db.InventoryAdjustments.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.AdjustmentType })
            .SingleOrDefaultAsync(cancellationToken);
        if (adjustment is not null)
            return Ref(adjustment.Number, adjustment.AdjustmentType,
                "/Inventory/Overview", "adjustment");

        var count = await db.InventoryStockCounts.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.CountType })
            .SingleOrDefaultAsync(cancellationToken);
        return count is null ? null : Ref(count.Number, count.CountType,
            "/Inventory/Overview", "stock-count");
    }

    private async Task<TaskRecordReference?> WorkflowAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.WorkflowDefinitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Code, item.Name,
            "/Workflow/Overview");
    }

    private async Task<TaskRecordReference?> TaskAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.WorkTasks.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Number, x.Title })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Number, item.Title,
            "/Tasks/Overview");
    }

    private async Task<TaskRecordReference?> PositionAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Positions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Code, item.Name,
            "/Positions/Overview");
    }

    private async Task<TaskRecordReference?> SettingAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.SystemSettings.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.SettingKey, x.Label })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.SettingKey, item.Label,
            "/Settings/Index");
    }

    private async Task<TaskRecordReference?> CustomFieldAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await (
            from definition in db.CustomFieldDefinitions.AsNoTracking()
            join version in db.CustomFieldVersions.AsNoTracking()
                on definition.Id equals version.CustomFieldDefinitionId
            where definition.Id == id
            orderby version.VersionNumber descending
            select new { definition.FieldKey, version.Label })
            .FirstOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.FieldKey, item.Label,
            "/CustomFields/Overview");
    }

    private async Task<TaskRecordReference?> FormAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.FormDefinitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Code, item.Name,
            "/FormConfigurations/Overview");
    }

    private async Task<TaskRecordReference?> ReportAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.ReportDefinitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Ref(item.Code, item.Name,
            "/Reports/Overview", "definition");
    }

    private async Task<TaskRecordReference?> CompanyAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Companies.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, Name = x.DisplayName })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "company");
    }

    private async Task<TaskRecordReference?> BusinessPartnerAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "business-partner");
    }

    private async Task<TaskRecordReference?> ProductAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Products.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "product");
    }

    private async Task<TaskRecordReference?> BranchAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Branches.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "branch");
    }

    private async Task<TaskRecordReference?> WarehouseAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Warehouses.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "warehouse");
    }

    private async Task<TaskRecordReference?> DepartmentAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Departments.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "department");
    }

    private async Task<TaskRecordReference?> CurrencyAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Currencies.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.Code, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        return item is null ? null : Master(item.Code, item.Name, "currency");
    }

    private async Task<TaskRecordReference?> SupplierQualificationAsync(Guid id, CancellationToken token)
    {
        var item = await db.SupplierQualificationReviews.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new { x.Number }).SingleOrDefaultAsync(token);
        return item is null ? null : Ref(item.Number, "Supplier qualification review", "/SupplierQualifications/Review");
    }

    private async Task<TaskRecordReference?> PurchaseRfqAsync(Guid id, CancellationToken token)
    {
        var item = await db.PurchaseRfqs.AsNoTracking().Where(x => x.Id == id).Select(x => x.Number).SingleOrDefaultAsync(token);
        return item is null ? null : Ref(item, "RFQ supplier selection", "/Purchasing/Rfqs/Overview");
    }

    private static TaskRecordReference Master(
        string number, string name, string type) =>
        Ref(number, name, "/MasterData/Overview", type);

    private static TaskRecordReference Ref(
        string number, string name, string page, string? type = null) =>
        new(number, name, page, type);
}
