using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Service;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private static readonly IReadOnlyDictionary<Type, string> PartnerKeys = new Dictionary<Type, string>
    {
        [typeof(BusinessPartner)] = "Id",
        [typeof(Lead)] = "ConvertedBusinessPartnerId",
        [typeof(Opportunity)] = "BusinessPartnerId",
        [typeof(Quotation)] = "CustomerId",
        [typeof(SalesOrder)] = "CustomerId",
        [typeof(SalesGoodsIssue)] = "CustomerId",
        [typeof(OrderDelivery)] = "CustomerId",
        [typeof(SalesInvoice)] = "CustomerId",
        [typeof(PurchaseRequestLine)] = "SuggestedSupplierId",
        [typeof(PurchaseOrder)] = "SupplierId",
        [typeof(PurchaseReceipt)] = "SupplierId",
        [typeof(SupplierInvoice)] = "SupplierId",
        [typeof(SupplierRefund)] = "SupplierId",
        [typeof(SupplierQualification)] = "SupplierId",
        [typeof(SupplierQualificationReview)] = "SupplierId",
        [typeof(SupplierQualificationDecision)] = "SupplierId",
        [typeof(RfqSupplierInvitation)] = "SupplierId",
        [typeof(SupplierBid)] = "SupplierId",
        [typeof(ProductSupplier)] = "BusinessPartnerId",
        [typeof(PartnerBankAccount)] = "BusinessPartnerId",
        [typeof(Payment)] = "BusinessPartnerId",
        [typeof(OpenItem)] = "BusinessPartnerId",
        [typeof(TradeReturn)] = "BusinessPartnerId",
        [typeof(ServiceCase)] = "BusinessPartnerId",
        [typeof(StockUnitEvent)] = "BusinessPartnerId"
    };

    private void ConfigureBusinessPartnerAccessFilters(ModelBuilder builder)
    {
        foreach (var (type, property) in PartnerKeys)
        {
            var record = Expression.Parameter(type, "record");
            Expression<Func<Guid?, bool>> allowed = partner =>
                !HasBusinessPartnerAccessLimits || !partner.HasValue || AllowedBusinessPartnerIds.Contains(partner ?? Guid.Empty);
            var body = new ReplaceParameters(new Dictionary<Expression, Expression>
                { [allowed.Parameters[0]] = IdExpression(record, property) }).Visit(allowed.Body)!;
            AppendRecordFilter(builder, Expression.Lambda(body, record));
        }

        // Linked details use their source's scope. RFQs stay visible as shared
        // documents, with the invitations, bids and decisions filtered individually.
        Append((OpportunityActivity x) => !HasBusinessPartnerAccessLimits || Opportunities.Any(y => y.Id == x.OpportunityId));
        Append((Quotation x) => !HasBusinessPartnerAccessLimits || !x.OpportunityId.HasValue ||
            Opportunities.Any(y => y.Id == x.OpportunityId));
        Append((SalesOrder x) => !HasBusinessPartnerAccessLimits || !x.QuotationId.HasValue ||
            Quotations.Any(y => y.Id == x.QuotationId));
        Append((SalesInvoiceLine x) => !HasBusinessPartnerAccessLimits || !x.SalesOrderId.HasValue ||
            SalesOrders.Any(y => y.Id == x.SalesOrderId));
        Append((PurchaseReceipt x) => !HasBusinessPartnerAccessLimits || !x.PurchaseOrderId.HasValue ||
            PurchaseOrders.Any(y => y.Id == x.PurchaseOrderId));
        Append((SupplierInvoice x) => !HasBusinessPartnerAccessLimits || !x.PurchaseOrderId.HasValue ||
            PurchaseOrders.Any(y => y.Id == x.PurchaseOrderId));
        Append((WorkOrder x) => !HasBusinessPartnerAccessLimits || ServiceCases.Any(y => y.Id == x.ServiceCaseId));
        Append((WorkOrderLineItem x) => !HasBusinessPartnerAccessLimits || WorkOrders.Any(y => y.Id == x.WorkOrderId));
        Append((ServiceAssignment x) => !HasBusinessPartnerAccessLimits || WorkOrders.Any(y => y.Id == x.WorkOrderId));
        Append((PurchaseRfqDecision x) => !HasBusinessPartnerAccessLimits || !x.SupplierBidId.HasValue ||
            SupplierBids.Any(y => y.Id == x.SupplierBidId));
        Append((RfqPurchaseOrderLink x) => !HasBusinessPartnerAccessLimits ||
            SupplierBids.Any(y => y.Id == x.SupplierBidId) && PurchaseOrders.Any(y => y.Id == x.PurchaseOrderId));
        Append((PaymentAllocation x) => !HasBusinessPartnerAccessLimits || OpenItems.Any(y => y.Id == x.OpenItemId));
        Append((PaymentWithholding x) => !HasBusinessPartnerAccessLimits || Payments.Any(y => y.Id == x.PaymentId));
        Append((OpenItemSettlementEvent x) => !HasBusinessPartnerAccessLimits || OpenItems.Any(y => y.Id == x.OpenItemId));
        Append((AdvanceApplication x) => !HasBusinessPartnerAccessLimits || OpenItems.Any(y => y.Id == x.TargetOpenItemId));
        Append((ReturnOffset x) => !HasBusinessPartnerAccessLimits || OpenItems.Any(y => y.Id == x.TargetOpenItemId));
        Append((SupplierRefund x) => !HasBusinessPartnerAccessLimits || x.SupplierId.HasValue || PurchaseReceiptLines.Any(y => y.Id == x.PurchaseReceiptLineId));
        Append((SupplierRefundOffset x) => !HasBusinessPartnerAccessLimits || OpenItems.Any(y => y.Id == x.TargetOpenItemId));
        Append((StockUnitSale x) => !HasBusinessPartnerAccessLimits ||
            (!x.SalesInvoiceLineId.HasValue || SalesInvoiceLines.Any(y => y.Id == x.SalesInvoiceLineId)) &&
            (!x.SalesGoodsIssueLineId.HasValue || SalesGoodsIssueLines.Any(y => y.Id == x.SalesGoodsIssueLineId)) &&
            (!x.SalesOrderLineId.HasValue || SalesOrderLines.Any(y => y.Id == x.SalesOrderLineId)));
        Append((WorkflowInstance x) => !HasBusinessPartnerAccessLimits || !x.StartIdempotencyKey.StartsWith("document:") ||
            (x.Resource != PermissionResources.Quotation || Quotations.Any(y => y.Id == x.EntityId)) &&
            (x.Resource != PermissionResources.SalesOrder || SalesOrders.Any(y => y.Id == x.EntityId)) &&
            (x.Resource != PermissionResources.Payment || Payments.Any(y => y.Id == x.EntityId)) &&
            (x.Resource != PermissionResources.SupplierQualification || SupplierQualificationReviews.Any(y => y.Id == x.EntityId)) &&
            (x.Resource != PermissionResources.PurchaseRfq || PurchaseRfqs.Any(y => y.Id == x.EntityId &&
                (!y.SelectedBidId.HasValue || SupplierBids.Any(b => b.Id == y.SelectedBidId)))));

        void Append<T>(Expression<Func<T, bool>> filter) where T : class => AppendRecordFilter(builder, filter);
    }

    private static void AppendRecordFilter(ModelBuilder builder, LambdaExpression filter)
    {
        var type = filter.Parameters[0].Type;
        var entity = builder.Entity(type);
        var existing = entity.Metadata.GetQueryFilter();
        if (existing is not null)
        {
            var body = new ReplaceParameters(new Dictionary<Expression, Expression>
                { [existing.Parameters[0]] = filter.Parameters[0] }).Visit(existing.Body)!;
            filter = Expression.Lambda(Expression.AndAlso(body, filter.Body), filter.Parameters);
        }
        entity.HasQueryFilter(filter);
    }

    private void ValidateBusinessPartnerAccess()
    {
        if (!HasBusinessPartnerAccessLimits) return;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted) ||
                !PartnerKeys.TryGetValue(entry.Metadata.ClrType, out var property) ||
                entry.Entity is BusinessPartner && entry.State == EntityState.Added)
                continue;
            var partner = entry.Property(property);
            if (entry.State != EntityState.Added && partner.OriginalValue is Guid originalId &&
                !AllowedBusinessPartnerIds.Contains(originalId) ||
                partner.CurrentValue is Guid partnerId && !AllowedBusinessPartnerIds.Contains(partnerId))
                throw new OperationalPostingException("Business Partner is outside your permitted access.");
        }
    }
}
