using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPAPPLICATION.Integration;
using SOPMODEL.Entities.Integration;
using SOPDB.Services;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public bool EnforceRecordScope { get; private set; }
    public Guid ScopeUserId { get; private set; }
    public bool ScopeUserIsBuiltin { get; private set; }
    public Guid? ScopeApiRoleId { get; private set; }
    public Guid[] WorkspaceCompanyBranchIds { get; private set; } = [];
    public Guid[] WorkspaceWarehouseIds { get; private set; } = [];
    public bool HasWorkspaceAccessLimits { get; private set; }
    public Guid[] AllowedWorkspaceCompanyIds { get; private set; } = [];
    public Guid[] AllowedWorkspaceBranchIds { get; private set; } = [];
    public Guid[] AllowedBusinessPartnerIds { get; private set; } = [];
    public bool HasBusinessPartnerAccessLimits => AllowedBusinessPartnerIds.Length != 0;
    public string ScopeCommandResource { get; set; } = "";
    public string ScopeCommandAction { get; set; } = "VIEW";

    public async Task ConfigureRecordScopeAsync(ClaimsPrincipal principal, CancellationToken token = default)
    {
        transactionPrincipal = principal;
        EnforceRecordScope = true;
        ScopeUserIsBuiltin = false;
        ScopeApiRoleId = null;
        ScopeUserId = Guid.Empty;
        ActiveCompanyId = null;
        ActiveBranchId = null;
        WorkspaceCompanyBranchIds = [];
        WorkspaceWarehouseIds = [];
        HasWorkspaceAccessLimits = false;
        AllowedWorkspaceCompanyIds = [];
        AllowedWorkspaceBranchIds = [];
        AllowedBusinessPartnerIds = [];
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return;
        var user = await Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        if (user is null) return;
        ScopeUserId = userId;
        ScopeUserIsBuiltin = user.IsBuiltinAdmin;
        AllowedBusinessPartnerIds = await UserBusinessPartnerAccesses.Where(x => x.UserId == userId)
            .Select(x => x.BusinessPartnerId).ToArrayAsync(token);
        HasWorkspaceAccessLimits = await UserCompanyAccesses.AnyAsync(x => x.UserId == userId, token) ||
            await UserBranchAccesses.AnyAsync(x => x.UserId == userId, token);
        var workspace = await UserWorkspaceSelections.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, token);
        if (HasWorkspaceAccessLimits)
        {
            var options = await WorkspaceSelectionService.ReadOptionsAsync(this, user, token);
            AllowedWorkspaceCompanyIds = options.Companies.Select(x => x.Id).ToArray();
            AllowedWorkspaceBranchIds = options.Branches.Select(x => x.Id).ToArray();
            ActiveCompanyId = options.CompanyId;
            ActiveBranchId = options.BranchId;
        }
        else if (workspace is not null)
        {
            ActiveCompanyId = workspace.CompanyId;
            ActiveBranchId = workspace.BranchId;
            if (ActiveCompanyId.HasValue && !await Companies.IgnoreQueryFilters().AnyAsync(x => x.Id == ActiveCompanyId && x.IsActive && !x.IsDeleted, token) ||
                ActiveBranchId.HasValue && !await Branches.IgnoreQueryFilters().AnyAsync(x => x.Id == ActiveBranchId && x.CompanyId == ActiveCompanyId && x.IsActive, token))
            { ActiveCompanyId = Guid.Empty;ActiveBranchId = Guid.Empty; }
        }
        // Resolve workspace membership separately. IgnoreQueryFilters inside a
        // composed EF query filter can disable the outer query's role filters.
        if (ActiveCompanyId.HasValue)
            WorkspaceCompanyBranchIds = await Branches.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.CompanyId == ActiveCompanyId).Select(x => x.Id).ToArrayAsync(token);
        if (ActiveCompanyId.HasValue || ActiveBranchId.HasValue || HasWorkspaceAccessLimits)
            WorkspaceWarehouseIds = await Warehouses.IgnoreQueryFilters().AsNoTracking()
                .Where(x => (!ActiveBranchId.HasValue || x.BranchId == ActiveBranchId) &&
                    (!ActiveCompanyId.HasValue || WorkspaceCompanyBranchIds.Contains(x.BranchId)) &&
                    (!HasWorkspaceAccessLimits || AllowedWorkspaceBranchIds.Contains(x.BranchId)))
                .Select(x => x.Id).ToArrayAsync(token);
        if (principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId))
        {
            if (Guid.TryParse(principal.FindFirstValue(IntegrationClaimTypes.ApiClientId), out var clientId))
                ScopeApiRoleId = await ApiClients.AsNoTracking().Where(x => x.Id == clientId && x.Status == ApiClientStatuses.Active &&
                    x.ValidFrom <= DateTime.UtcNow && (x.ValidUntil == null || x.ValidUntil > DateTime.UtcNow)).Select(x => (Guid?)x.RoleId).SingleOrDefaultAsync(token);
            // A revoked or malformed client never inherits its audit actor's administrator bypass.
            if (!ScopeApiRoleId.HasValue) ScopeUserId = Guid.Empty;
        }
        else EnforceRecordScope = !ScopeUserIsBuiltin;
        if (IsTransactionEntry)
        {
            ActiveCompanyId = null;
            ActiveBranchId = null;
        }
    }

    private void ConfigureRecordFilters(ModelBuilder builder)
    {
        // Internal IDs-only lookup over the existing table. It has no public
        // service or display fields and no independent data-access permission.
        // Keeping it keyless/read-only avoids disabling the outer stock filter
        // when deriving a stock row's branch from its warehouse.
        builder.Entity<WarehouseScopeReference>().HasNoKey().ToView("Warehouses");
        if (Database.IsInMemory())
            builder.Entity<WarehouseScopeReference>().ToInMemoryQuery(() => Warehouses.Select(x => new WarehouseScopeReference { Id = x.Id, BranchId = x.BranchId }));
        var resources = new Dictionary<string, string>
        {
            ["Branch"] = "BRANCH", ["Warehouse"] = "WAREHOUSE", ["Department"] = "DEPARTMENT",
            ["BusinessPartner"] = "BUSINESS_PARTNER", ["StockUnitEvent"] = "INVENTORY",
            ["Opportunity"] = "OPPORTUNITY", ["OpportunityActivity"] = "OPPORTUNITY", ["Lead"] = "LEAD",
            ["Quotation"] = "QUOTATION", ["SalesOrder"] = "SALES_ORDER", ["SalesInvoice"] = "SALES_INVOICE",
            ["PurchaseRequest"] = "PURCHASING", ["PurchaseOrder"] = "PURCHASING", ["PurchaseReceipt"] = "PURCHASING",
            ["TradeReturn"] = "PURCHASING", ["SalesGoodsIssue"] = "SALES_ORDER", ["OrderDelivery"] = "SALES_ORDER", ["SupplierRefund"] = "PURCHASING",
            ["SupplierInvoice"] = "PURCHASING", ["Payment"] = "PAYMENT", ["OpenItem"] = "PAYMENT",
            ["SupplierQualificationReview"] = "SUPPLIER_QUALIFICATION",
            ["PurchaseRfq"] = "PURCHASE_RFQ",
            ["JournalEntry"] = "GENERAL_JOURNAL", ["JournalSchedule"] = "GENERAL_JOURNAL", ["BudgetVersion"] = "GENERAL_JOURNAL", ["FxValuationRun"] = "GENERAL_JOURNAL", ["InventoryTransfer"] = "INVENTORY", ["InventoryAdjustment"] = "INVENTORY",
            ["InventoryStockCount"] = "INVENTORY", ["StockBalance"] = "INVENTORY", ["StockLedgerEntry"] = "INVENTORY",
            ["StockLotSerial"] = "INVENTORY", ["InventoryReservation"] = "INVENTORY", ["ServiceCase"] = "CASE",
            ["WorkOrder"] = "WORK_ORDER", ["ServiceAssignment"] = "SERVICE_ASSIGNMENT", ["WorkOrderLineItem"] = "WORK_ORDER_LINE_ITEM"
        };
        foreach (var entityType in builder.Model.GetEntityTypes().ToList())
        {
            if (!resources.TryGetValue(entityType.ClrType.Name, out var resource)) continue;
            var record = Expression.Parameter(entityType.ClrType, "record");
            var branch = IdExpression(record, "BranchId");
            if (entityType.ClrType == typeof(SOPMODEL.Entities.Inventory.InventoryTransfer))
                branch = Expression.Constant(null, typeof(Guid?));
            var warehouse = IdExpression(record, "WarehouseId");
            // A master record's scope dimension uses its own identity, rather than a missing foreign key.
            if (entityType.ClrType.Name == "Branch") branch = IdExpression(record, "Id");
            if (entityType.ClrType.Name == "Warehouse") warehouse = IdExpression(record, "Id");
            if (entityType.ClrType.Name == "StockUnitEvent") warehouse = Expression.Coalesce(Expression.Property(record, "ToWarehouseId"), Expression.Property(record, "FromWarehouseId"));
            if (record.Type.GetProperty("BranchId") is null && warehouse is not ConstantExpression)
            {
                Expression<Func<Guid?, Guid?>> warehouseBranch = id => Set<WarehouseScopeReference>()
                    .Where(x => x.Id == id).Select(x => (Guid?)x.BranchId).FirstOrDefault();
                branch = new ReplaceParameters(new Dictionary<Expression, Expression> { [warehouseBranch.Parameters[0]] = warehouse }).Visit(warehouseBranch.Body)!;
            }
            var department = IdExpression(record, "DepartmentId");
            if (entityType.ClrType.Name == "Department") department = IdExpression(record, "Id");
            var owner = IdExpression(record, "TechnicianUserId", "OwnerUserId", "OwnerId", "CreatedBy");
            // Policies are joined to the very role granting the resource action; dimensions
            // from an unrelated role cannot widen another role's access.
            Expression<Func<Guid?, Guid?, Guid?, Guid?, string, bool>> allowed = (b, w, d, o, resourceName) =>
                !EnforceRecordScope ||
                (!ScopeApiRoleId.HasValue || RolePermissions.Any(p => p.RoleId == ScopeApiRoleId && p.Resource == resourceName && p.IsAllowed &&
                    p.Action == (ScopeCommandResource == resourceName ? ScopeCommandAction : "VIEW"))) &&
                ScopeUserId != Guid.Empty && (ScopeUserIsBuiltin || UserRoles.Any(ur => ur.UserId == ScopeUserId &&
                    Roles.Any(r => r.Id == ur.RoleId && !r.IsDeleted) &&
                    RolePermissions.Any(p => p.RoleId == ur.RoleId && p.Resource == resourceName && p.IsAllowed &&
                        p.Action == (ScopeCommandResource == resourceName ? ScopeCommandAction : "VIEW")) &&
                    (!b.HasValue || UserRoleScopePolicies.Any(p => p.UserId == ur.UserId && p.RoleId == ur.RoleId &&
                        p.DimensionType == "BRANCH" && (p.ScopeMode == "ALL" || p.ScopeMode == "SELECTED" &&
                            UserRoleScopeValues.Any(v => v.ScopePolicyId == p.Id && v.ScopeId == b)))) &&
                    (!w.HasValue || UserRoleScopePolicies.Any(p => p.UserId == ur.UserId && p.RoleId == ur.RoleId &&
                        p.DimensionType == "WAREHOUSE" && (p.ScopeMode == "ALL" || p.ScopeMode == "SELECTED" &&
                            UserRoleScopeValues.Any(v => v.ScopePolicyId == p.Id && v.ScopeId == w)))) &&
                    (!d.HasValue || UserRoleScopePolicies.Any(p => p.UserId == ur.UserId && p.RoleId == ur.RoleId &&
                        p.DimensionType == "DEPARTMENT" && (p.ScopeMode == "ALL" || p.ScopeMode == "SELECTED" &&
                            UserRoleScopeValues.Any(v => v.ScopePolicyId == p.Id && v.ScopeId == d)))) &&
                    (!o.HasValue || UserRoleScopePolicies.Any(p => p.UserId == ur.UserId && p.RoleId == ur.RoleId &&
                        p.DimensionType == "OWNERSHIP" && (p.ScopeMode == "ALL" || p.ScopeMode == "OWN" && o == ScopeUserId ||
                            p.ScopeMode == "TEAM" && UserRoleScopeValues.Any(v => v.ScopePolicyId == p.Id && v.ScopeId == o))))));
            var replacements = allowed.Parameters.Zip(new Expression[] { branch, warehouse, department, owner, entityType.ClrType.Name == "TradeReturn" ? Expression.Condition(Expression.Equal(Expression.Property(record, "Direction"), Expression.Constant("Sales")), Expression.Constant("SALES_INVOICE"), Expression.Constant("PURCHASING")) : Expression.Constant(resource) })
                .ToDictionary(x => (Expression)x.First, x => x.Second);
            var body = new ReplaceParameters(replacements).Visit(allowed.Body)!;
            Expression<Func<Guid?, bool>> workspaceAllowed = b => !b.HasValue ||
                ((!ActiveBranchId.HasValue || b == ActiveBranchId) && (!ActiveCompanyId.HasValue ||
                    WorkspaceCompanyBranchIds.Contains(b ?? Guid.Empty)));
            var workspaceBody = new ReplaceParameters(new Dictionary<Expression, Expression> { [workspaceAllowed.Parameters[0]] = branch }).Visit(workspaceAllowed.Body)!;
            body = Expression.AndAlso(body, workspaceBody);
            Expression<Func<Guid?, bool>> personalBranchAllowed = b => IsTransactionEntry || !HasWorkspaceAccessLimits ||
                AllowedWorkspaceCompanyIds.Length != 0 && (!b.HasValue || AllowedWorkspaceBranchIds.Contains(b ?? Guid.Empty));
            body = Expression.AndAlso(body, new ReplaceParameters(new Dictionary<Expression, Expression>
                { [personalBranchAllowed.Parameters[0]] = branch }).Visit(personalBranchAllowed.Body)!);
            if (warehouse is not ConstantExpression)
            {
                Expression<Func<Guid?, bool>> personalWarehouseAllowed = w => IsTransactionEntry || !HasWorkspaceAccessLimits ||
                    !w.HasValue || WorkspaceWarehouseIds.Contains(w ?? Guid.Empty);
                body = Expression.AndAlso(body, new ReplaceParameters(new Dictionary<Expression, Expression>
                    { [personalWarehouseAllowed.Parameters[0]] = warehouse }).Visit(personalWarehouseAllowed.Body)!);
            }
            if (record.Type.Name == "InventoryTransfer")
            {
                Expression<Func<Guid, Guid, bool>> transferAllowed = (source, destination) =>
                    IsTransactionEntry || (!HasWorkspaceAccessLimits && !ActiveCompanyId.HasValue && !ActiveBranchId.HasValue) ||
                    WorkspaceWarehouseIds.Contains(source) || WorkspaceWarehouseIds.Contains(destination);
                var transferBody = new ReplaceParameters(new Dictionary<Expression, Expression> {
                    [transferAllowed.Parameters[0]] = Expression.Property(record, "SourceWarehouseId"),
                    [transferAllowed.Parameters[1]] = Expression.Property(record, "DestinationWarehouseId") }).Visit(transferAllowed.Body)!;
                body = Expression.AndAlso(body, transferBody);
            }
            if (record.Type.GetProperty("CompanyId") is not null)
            {
                Expression<Func<Guid?, bool>> companyAllowed = companyId => !companyId.HasValue ||
                    ((!ActiveCompanyId.HasValue || companyId == ActiveCompanyId) &&
                     (IsTransactionEntry || !HasWorkspaceAccessLimits || AllowedWorkspaceCompanyIds.Contains(companyId ?? Guid.Empty)));
                var companyBody = new ReplaceParameters(new Dictionary<Expression, Expression> { [companyAllowed.Parameters[0]] = IdExpression(record, "CompanyId") }).Visit(companyAllowed.Body)!;
                body = Expression.AndAlso(body, companyBody);
            }
            if (entityType.ClrType == typeof(SOPMODEL.Entities.Sales.OrderDelivery))
            {
                Expression<Func<SOPMODEL.Entities.Sales.OrderDelivery, bool>> linked = delivery =>
                    SalesOrderDeliveries.Any(link => link.OrderDeliveryId == delivery.Id);
                Expression<Func<SOPMODEL.Entities.Sales.OrderDelivery, bool>> visibleOrders = delivery =>
                    !SalesOrderDeliveries.Any(link => link.OrderDeliveryId == delivery.Id &&
                        !SalesOrders.Any(order => order.Id == link.SalesOrderId));
                var hasLinks = new ReplaceParameters(new Dictionary<Expression, Expression> { [linked.Parameters[0]] = record }).Visit(linked.Body)!;
                var ordersVisible = new ReplaceParameters(new Dictionary<Expression, Expression> { [visibleOrders.Parameters[0]] = record }).Visit(visibleOrders.Body)!;
                body = Expression.Condition(hasLinks, ordersVisible, body);
            }
            builder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, record));
        }
        builder.Entity<SOPMODEL.Entities.Distribution.TradeReturn>().HasQueryFilter(x => CanSkipParentRecordScope ||
            x.Direction == "Sales" && SalesInvoices.Any(invoice => invoice.Id == x.SourceInvoiceId) ||
            x.Direction == "Purchase" && SupplierInvoices.Any(invoice => invoice.Id == x.SourceInvoiceId));
        ConfigureParentRecordFilters(builder);
        builder.Entity<Company>().HasQueryFilter(x => (!ActiveCompanyId.HasValue || x.Id == ActiveCompanyId) &&
            (IsTransactionEntry || !HasWorkspaceAccessLimits || AllowedWorkspaceCompanyIds.Contains(x.Id)));
    }

    private bool CanSkipParentRecordScope => !EnforceRecordScope && !ActiveCompanyId.HasValue && !ActiveBranchId.HasValue &&
        (IsTransactionEntry || !HasWorkspaceAccessLimits) && !HasBusinessPartnerAccessLimits;

    private void ConfigureParentRecordFilters(ModelBuilder builder)
    {
        var links = new (string Child, string Parent, string Key)[]
        {
            ("PurchaseRfqLine", "PurchaseRfq", "PurchaseRfqId"), ("RfqSupplierInvitation", "PurchaseRfq", "PurchaseRfqId"),
            ("SupplierBid", "PurchaseRfq", "PurchaseRfqId"), ("SupplierBidLine", "SupplierBid", "SupplierBidId"),
            ("PurchaseRfqDecision", "PurchaseRfq", "PurchaseRfqId"), ("RfqPurchaseOrderLink", "PurchaseRfq", "PurchaseRfqId"),
            ("QuotationLine", "Quotation", "QuotationId"), ("SalesOrderLine", "SalesOrder", "SalesOrderId"),
            ("SalesInvoiceLine", "SalesInvoice", "SalesInvoiceId"), ("SalesGoodsIssue", "SalesOrder", "SalesOrderId"),
            ("SalesGoodsIssueLine", "SalesGoodsIssue", "SalesGoodsIssueId"),
            ("OrderDeliveryLine", "OrderDelivery", "OrderDeliveryId"),
            ("SalesOrderQuotation", "SalesOrder", "SalesOrderId"),
            ("PurchaseRequestLine", "PurchaseRequest", "PurchaseRequestId"), ("PurchaseOrderLine", "PurchaseOrder", "PurchaseOrderId"),
            ("PurchaseReceiptLine", "PurchaseReceipt", "PurchaseReceiptId"), ("SupplierInvoiceLine", "SupplierInvoice", "SupplierInvoiceId"),
            ("SupplierRefund", "PurchaseReceiptLine", "PurchaseReceiptLineId"),
            ("SupplierRefundOffset", "SupplierRefund", "SupplierRefundId"),
            ("SupplierRefundLine", "SupplierRefund", "SupplierRefundId"),
            ("PaymentAllocation", "Payment", "PaymentId"), ("PaymentInstrument", "Payment", "PaymentId"),
            ("JournalEntryLine", "JournalEntry", "JournalEntryId"), ("TradeReturnLine", "TradeReturn", "TradeReturnId"),
            ("TradeReturnUnit", "TradeReturnLine", "TradeReturnLineId"), ("ReturnOffset", "TradeReturn", "TradeReturnId"),
            ("InventoryTransferLine", "InventoryTransfer", "InventoryTransferId"),
            ("InventoryAdjustmentLine", "InventoryAdjustment", "InventoryAdjustmentId"),
            ("InventoryStockCountLine", "InventoryStockCount", "InventoryStockCountId"),
            ("ThreeWayMatch", "SupplierInvoice", "SupplierInvoiceId"),
            ("AdvanceApplication", "OpenItem", "CreditOpenItemId")
        };
        var entities = builder.Model.GetEntityTypes().ToDictionary(x => x.ClrType.Name);
        foreach (var link in links)
        {
            if (!entities.TryGetValue(link.Child, out var child) || !entities.TryGetValue(link.Parent, out var parent) || child.ClrType.GetProperty(link.Key)?.PropertyType != typeof(Guid)) continue;
            typeof(ApplicationDbContext).GetMethod(nameof(ConfigureParentFilter), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .MakeGenericMethod(child.ClrType, parent.ClrType).Invoke(this, [builder, link.Key]);
        }
    }

    private void ConfigureParentFilter<TChild, TParent>(ModelBuilder builder, string foreignKey) where TChild : class where TParent : class
    {
        Expression<Func<TChild, bool>> filter = child => CanSkipParentRecordScope || Set<TParent>().Any(parent =>
            EF.Property<Guid>(parent, "Id") == EF.Property<Guid>(child, foreignKey));
        var existing = builder.Model.FindEntityType(typeof(TChild))!.GetQueryFilter();
        if (existing is not null)
        {
            var existingBody = new ReplaceParameters(new Dictionary<Expression, Expression> { [existing.Parameters[0]] = filter.Parameters[0] }).Visit(existing.Body)!;
            filter = Expression.Lambda<Func<TChild, bool>>(Expression.AndAlso(existingBody, filter.Body), filter.Parameters);
        }
        builder.Entity<TChild>().HasQueryFilter(filter);
    }

    private static Expression IdExpression(ParameterExpression record, params string[] names)
    {
        foreach (var name in names)
        {
            var property = record.Type.GetProperty(name);
            if (property?.PropertyType == typeof(Guid)) return Expression.Convert(Expression.Property(record, property), typeof(Guid?));
            if (property?.PropertyType == typeof(Guid?)) return Expression.Property(record, property);
        }
        return Expression.Constant(null, typeof(Guid?));
    }
    private sealed class ReplaceParameters(IReadOnlyDictionary<Expression, Expression> replacements) : ExpressionVisitor
    {
        public override Expression? Visit(Expression? node) => node is not null && replacements.TryGetValue(node, out var replacement)
            ? replacement : base.Visit(node);
    }
    private sealed class WarehouseScopeReference
    {
        public Guid Id { get; set; }
        public Guid BranchId { get; set; }
    }
}
