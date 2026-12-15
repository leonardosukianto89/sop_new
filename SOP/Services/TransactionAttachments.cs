using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Attachments;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Services;

public sealed class TransactionAttachments(
    ApplicationDbContext db, IPermissionChecker permissions, AttachmentService storage)
{
    public sealed record Target(string Resource, string Page, Func<ApplicationDbContext, IQueryable<Guid>> Records,
        string RouteKey = "id", string? Type = null)
    {
        public Dictionary<string, string> Route(Guid id)
        {
            var route = new Dictionary<string, string> { [RouteKey] = id.ToString() };
            if (Type is not null) route["type"] = Type;
            return route;
        }
    }

    public sealed record Item(Guid Id, string Name, long Bytes, string ScanStatus, DateTime UploadedAt, long Version);
    public sealed record Panel(string Kind, Guid RecordId, int MaximumMb, bool CanUpload, bool CanDelete,
        IReadOnlyList<Item> Files);

    private static readonly Dictionary<string, Target> Targets = new(StringComparer.Ordinal)
    {
        ["lead"] = new(PermissionResources.Lead, "/Leads/Overview", db => Ids(db.Leads.Where(x => !x.IsDeleted))),
        ["opportunity"] = new(PermissionResources.Opportunity, "/Opportunities/Overview", db => Ids(db.Opportunities.Where(x => !x.IsDeleted))),
        ["quotation"] = new(PermissionResources.Quotation, "/Quotations/Overview", db => Ids(db.Quotations.Where(x => !x.IsDeleted))),
        ["sales-order"] = new(PermissionResources.SalesOrder, "/SalesOrders/Overview", db => Ids(db.SalesOrders.Where(x => !x.IsDeleted))),
        ["sales-invoice"] = new(PermissionResources.SalesInvoice, "/SalesInvoices/Overview", db => Ids(db.SalesInvoices)),
        ["delivery"] = new(PermissionResources.SalesOrder, "/SalesLogistics/Delivery", db => Ids(db.OrderDeliveries)),
        ["goods-issue"] = new(PermissionResources.SalesOrder, "/Standalone/Overview", db => Ids(db.SalesGoodsIssues)),
        ["case"] = new(PermissionResources.Case, "/Cases/Overview", db => Ids(db.ServiceCases.Where(x => !x.IsDeleted))),
        ["work-order"] = new(PermissionResources.WorkOrder, "/WorkOrders/Overview", db => Ids(db.WorkOrders.Where(x => !x.IsDeleted &&
            db.ServiceCases.Any(parent => parent.Id == x.ServiceCaseId && !parent.IsDeleted)))),
        ["work-order-line"] = new(PermissionResources.WorkOrderLineItem, "/WorkOrderLineItems/Overview", db => Ids(db.WorkOrderLineItems.Where(x => !x.IsDeleted &&
            db.WorkOrders.Any(order => order.Id == x.WorkOrderId && !order.IsDeleted &&
                db.ServiceCases.Any(parent => parent.Id == order.ServiceCaseId && !parent.IsDeleted))))),
        ["service-assignment"] = new(PermissionResources.ServiceAssignment, "/ServiceAssignments/Overview", db => Ids(db.ServiceAssignments.Where(x => !x.IsDeleted &&
            db.WorkOrders.Any(order => order.Id == x.WorkOrderId && !order.IsDeleted &&
                db.ServiceCases.Any(parent => parent.Id == order.ServiceCaseId && !parent.IsDeleted))))),
        ["purchase-request"] = new(PermissionResources.Purchasing, "/Purchasing/Overview", db => Ids(db.PurchaseRequests), Type: "request"),
        ["purchase-order"] = new(PermissionResources.Purchasing, "/Purchasing/Overview", db => Ids(db.PurchaseOrders), Type: "order"),
        ["purchase-receipt"] = new(PermissionResources.Purchasing, "/Purchasing/Overview", db => Ids(db.PurchaseReceipts), Type: "receipt"),
        ["purchase-invoice"] = new(PermissionResources.Purchasing, "/Purchasing/Overview", db => Ids(db.SupplierInvoices), Type: "invoice"),
        ["purchase-rfq"] = new(PermissionResources.PurchaseRfq, "/Purchasing/Rfqs/Overview", db => Ids(db.PurchaseRfqs)),
        ["supplier-refund"] = new(PermissionResources.Purchasing, "/SupplierRefunds/Overview", db => Ids(db.SupplierRefunds)),
        ["sales-return"] = new(PermissionResources.SalesInvoice, "/Returns/Overview", db => Ids(db.TradeReturns.Where(x => x.Direction == "Sales"))),
        ["purchase-return"] = new(PermissionResources.Purchasing, "/Returns/Overview", db => Ids(db.TradeReturns.Where(x => x.Direction == "Purchase"))),
        ["payment"] = new(PermissionResources.Payment, "/Payments/Overview", db => Ids(db.Payments.Where(x =>
            db.Branches.Any(branch => branch.Id == x.BranchId) &&
            db.Currencies.Any(currency => currency.Id == x.CurrencyId) &&
            db.PaymentMethods.Any(method => method.Id == x.PaymentMethodId)))),
        ["journal"] = new(PermissionResources.GeneralJournal, "/GeneralJournals/Overview", db => Ids(db.JournalEntries)),
        ["inventory-reservation"] = new(PermissionResources.Inventory, "/Inventory/Overview", db => Ids(db.InventoryReservations), Type: "reservation"),
        ["inventory-transfer"] = new(PermissionResources.Inventory, "/Inventory/Overview", db => Ids(db.InventoryTransfers), Type: "transfer"),
        ["inventory-adjustment"] = new(PermissionResources.Inventory, "/Inventory/Overview", db => Ids(db.InventoryAdjustments), Type: "adjustment"),
        ["inventory-stock-count"] = new(PermissionResources.Inventory, "/Inventory/Overview", db => Ids(db.InventoryStockCounts), Type: "stock-count")
    };

    private static IQueryable<Guid> Ids<TEntity>(IQueryable<TEntity> records) where TEntity : class =>
        records.AsNoTracking().Select(x => EF.Property<Guid>(x, "Id"));

    public async Task<Target?> FindVisibleAsync(ClaimsPrincipal user, string? kind, Guid id, CancellationToken token)
    {
        if (id == Guid.Empty || kind is null || !Targets.TryGetValue(kind, out var target) ||
            !await permissions.HasPermissionAsync(user, target.Resource, PermissionActions.View))
            return null;
        if (kind == "purchase-rfq" && !await PurchaseRfqAccess.CanAsync(db, permissions, user, PermissionActions.View, token: token))
            return null;
        return await target.Records(db).ContainsAsync(id, token) ? target : null;
    }

    public async Task<bool> CanChangeAsync(ClaimsPrincipal user, Target target, Guid id, string action, CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(user, target.Resource, action)) return false;
        using var scope = new RecordCommandScope(db, target.Resource, action);
        return await target.Records(db).ContainsAsync(id, token);
    }

    public Task<bool> HasLinkAsync(Target target, Guid id, Guid attachmentId, CancellationToken token) =>
        db.AttachmentLinks.AnyAsync(x => x.Resource == target.Resource && x.EntityId == id && x.AttachmentId == attachmentId, token);

    public async Task<Panel?> ReadAsync(ClaimsPrincipal user, string kind, Guid id, CancellationToken token)
    {
        var target = await FindVisibleAsync(user, kind, id, token);
        if (target is null) return null;
        var canUpload = await CanChangeAsync(user, target, id, PermissionActions.Edit, token);
        var canDelete = await CanChangeAsync(user, target, id, PermissionActions.Delete, token);
        var files = await (from link in db.AttachmentLinks.AsNoTracking()
                           join file in db.Attachments.AsNoTracking() on link.AttachmentId equals file.Id
                           join blob in db.AttachmentObjects.AsNoTracking() on file.AttachmentObjectId equals blob.Id
                           where link.Resource == target.Resource && link.EntityId == id && !file.IsDeleted && blob.PurgedAt == null
                           orderby file.UploadedAt descending, file.Id
                           select new Item(file.Id, file.OriginalFileName, blob.SizeBytes, blob.MalwareScanStatus,
                               file.UploadedAt, file.Version)).ToListAsync(token);
        return new(kind, id, await storage.MaximumFileMbAsync(token), canUpload, canDelete, files);
    }
}
