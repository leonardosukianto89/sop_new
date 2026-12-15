using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Attachments;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Reporting;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Settings;
using SOPMODEL.Entities.Service;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext(DbContextOptions options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options)
{
    private static readonly SemaphoreSlim AuditHashLock = new(1, 1);
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<AttachmentObject> AttachmentObjects => Set<AttachmentObject>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<AttachmentLink> AttachmentLinks => Set<AttachmentLink>();
    public DbSet<UserIdentity> UserIdentities => Set<UserIdentity>();
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();
    public DbSet<SettingSecret> SettingSecrets => Set<SettingSecret>();
    public DbSet<WorkTask> WorkTasks => Set<WorkTask>();
    public DbSet<TaskAssignee> TaskAssignees => Set<TaskAssignee>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();
    public DbSet<TaskChecklist> TaskChecklists => Set<TaskChecklist>();
    public DbSet<AssignmentGroup> AssignmentGroups => Set<AssignmentGroup>();
    public DbSet<AssignmentGroupMember> AssignmentGroupMembers => Set<AssignmentGroupMember>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<ReminderRule> ReminderRules => Set<ReminderRule>();
    public DbSet<Position> Positions => Set<Position>();
    public DbSet<UserPosition> UserPositions => Set<UserPosition>();
    public DbSet<PositionParent> PositionParents => Set<PositionParent>();
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowVersion> WorkflowVersions => Set<WorkflowVersion>();
    public DbSet<WorkflowStep> WorkflowSteps => Set<WorkflowStep>();
    public DbSet<WorkflowInstance> WorkflowInstances => Set<WorkflowInstance>();
    public DbSet<ApprovalAction> ApprovalActions => Set<ApprovalAction>();
    public DbSet<CustomFieldDefinition> CustomFieldDefinitions => Set<CustomFieldDefinition>();
    public DbSet<CustomFieldVersion> CustomFieldVersions => Set<CustomFieldVersion>();
    public DbSet<CustomFieldIndex> CustomFieldIndexes => Set<CustomFieldIndex>();
    public DbSet<FormDefinition> FormDefinitions => Set<FormDefinition>();
    public DbSet<FormVersion> FormVersions => Set<FormVersion>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AuditChainHead> AuditChainHeads => Set<AuditChainHead>();
    public DbSet<FieldDefinition> FieldDefinitions => Set<FieldDefinition>();
    public DbSet<RoleFieldAccess> RoleFieldAccesses => Set<RoleFieldAccess>();
    public DbSet<UserRoleScopePolicy> UserRoleScopePolicies => Set<UserRoleScopePolicy>();
    public DbSet<UserRoleScopeValue> UserRoleScopeValues => Set<UserRoleScopeValue>();
    public DbSet<CodeSequence> CodeSequences => Set<CodeSequence>();
    public DbSet<TransactionSequence> TransactionSequences => Set<TransactionSequence>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();
    public DbSet<SalesPriceList> SalesPriceLists => Set<SalesPriceList>();
    public DbSet<SalesPriceListVersion> SalesPriceListVersions =>
        Set<SalesPriceListVersion>();
    public DbSet<SalesPriceListItem> SalesPriceListItems =>
        Set<SalesPriceListItem>();
    public DbSet<PurchasePriceList> PurchasePriceLists =>
        Set<PurchasePriceList>();
    public DbSet<PurchasePriceListVersion> PurchasePriceListVersions =>
        Set<PurchasePriceListVersion>();
    public DbSet<PurchasePriceListItem> PurchasePriceListItems =>
        Set<PurchasePriceListItem>();
    public DbSet<PriceListImportBatch> PriceListImportBatches =>
        Set<PriceListImportBatch>();
    public DbSet<BusinessPartner> BusinessPartners => Set<BusinessPartner>();
    public DbSet<BusinessPartnerGroup> BusinessPartnerGroups =>
        Set<BusinessPartnerGroup>();
    public DbSet<HolidayCalendarEvent> HolidayCalendarEvents =>
        Set<HolidayCalendarEvent>();
    public DbSet<Bank> Banks => Set<Bank>();
    public DbSet<PartnerBankAccount> PartnerBankAccounts =>
        Set<PartnerBankAccount>();
    public DbSet<PartnerBankAccountPrimary> PartnerBankAccountPrimaries =>
        Set<PartnerBankAccountPrimary>();
    public DbSet<PaymentTerm> PaymentTerms => Set<PaymentTerm>();
    public DbSet<PaymentTermLine> PaymentTermLines =>
        Set<PaymentTermLine>();
    public DbSet<FinanceAccountType> FinanceAccountTypes =>
        Set<FinanceAccountType>();
    public DbSet<FinanceAccountSubtype> FinanceAccountSubtypes =>
        Set<FinanceAccountSubtype>();
    public DbSet<FinanceAccount> FinanceAccounts =>
        Set<FinanceAccount>();
    public DbSet<FinanceAccountChangeRequest> FinanceAccountChangeRequests =>
        Set<FinanceAccountChangeRequest>();
    public DbSet<TaxCode> TaxCodes => Set<TaxCode>();
    public DbSet<TaxRateVersion> TaxRateVersions => Set<TaxRateVersion>();
    public DbSet<FiscalYear> FiscalYears => Set<FiscalYear>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<FiscalPeriodModuleLock> FiscalPeriodModuleLocks =>
        Set<FiscalPeriodModuleLock>();
    public DbSet<FiscalPeriodReopenRequest> FiscalPeriodReopenRequests =>
        Set<FiscalPeriodReopenRequest>();
    public DbSet<FiscalClosingChecklistItem> FiscalClosingChecklistItems =>
        Set<FiscalClosingChecklistItem>();
    public DbSet<FiscalPostingException> FiscalPostingExceptions =>
        Set<FiscalPostingException>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalEntryLine> JournalEntryLines =>
        Set<JournalEntryLine>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<OpenItem> OpenItems => Set<OpenItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations =>
        Set<PaymentAllocation>();
    public DbSet<PaymentInstrument> PaymentInstruments =>
        Set<PaymentInstrument>();
    public DbSet<PurchaseRequest> PurchaseRequests =>
        Set<PurchaseRequest>();
    public DbSet<PurchaseRequestLine> PurchaseRequestLines =>
        Set<PurchaseRequestLine>();
    public DbSet<PurchaseOrder> PurchaseOrders =>
        Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines =>
        Set<PurchaseOrderLine>();
    public DbSet<PurchaseReceipt> PurchaseReceipts =>
        Set<PurchaseReceipt>();
    public DbSet<PurchaseReceiptLine> PurchaseReceiptLines =>
        Set<PurchaseReceiptLine>();
    public DbSet<SupplierInvoice> SupplierInvoices =>
        Set<SupplierInvoice>();
    public DbSet<SupplierInvoiceLine> SupplierInvoiceLines =>
        Set<SupplierInvoiceLine>();
    public DbSet<ThreeWayMatch> ThreeWayMatches =>
        Set<ThreeWayMatch>();
    public DbSet<ReportDefinition> ReportDefinitions =>
        Set<ReportDefinition>();
    public DbSet<ReportSavedView> ReportSavedViews =>
        Set<ReportSavedView>();
    public DbSet<Dashboard> Dashboards => Set<Dashboard>();
    public DbSet<DashboardWidget> DashboardWidgets =>
        Set<DashboardWidget>();
    public DbSet<ReportSchedule> ReportSchedules =>
        Set<ReportSchedule>();
    public DbSet<ReportExecution> ReportExecutions =>
        Set<ReportExecution>();
    public DbSet<ReportExport> ReportExports =>
        Set<ReportExport>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<ProductBrand> ProductBrands => Set<ProductBrand>();
    public DbSet<ProductTypeMaster> ProductTypes => Set<ProductTypeMaster>();
    public DbSet<UomCategory> UomCategories => Set<UomCategory>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<ProductUom> ProductUoms => Set<ProductUom>();
    public DbSet<ProductIdentifier> ProductIdentifiers => Set<ProductIdentifier>();
    public DbSet<ProductSupplier> ProductSuppliers => Set<ProductSupplier>();
    public DbSet<WarehouseProductLocation> WarehouseProductLocations =>
        Set<WarehouseProductLocation>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockLotSerial> StockLotSerials => Set<StockLotSerial>();
    public DbSet<StockSerialIdentifier> StockSerialIdentifiers => Set<StockSerialIdentifier>();
    public DbSet<StockLedgerEntry> StockLedgerEntries => Set<StockLedgerEntry>();
    public DbSet<InventoryReservation> InventoryReservations => Set<InventoryReservation>();
    public DbSet<InventoryTransfer> InventoryTransfers => Set<InventoryTransfer>();
    public DbSet<InventoryTransferLine> InventoryTransferLines => Set<InventoryTransferLine>();
    public DbSet<InventoryAdjustmentReason> InventoryAdjustmentReasons => Set<InventoryAdjustmentReason>();
    public DbSet<InventoryAdjustment> InventoryAdjustments => Set<InventoryAdjustment>();
    public DbSet<InventoryAdjustmentLine> InventoryAdjustmentLines => Set<InventoryAdjustmentLine>();
    public DbSet<InventoryStockCount> InventoryStockCounts => Set<InventoryStockCount>();
    public DbSet<InventoryStockCountLine> InventoryStockCountLines => Set<InventoryStockCountLine>();
    public DbSet<ReorderPolicy> ReorderPolicies => Set<ReorderPolicy>();
    public DbSet<ServiceCase> ServiceCases => Set<ServiceCase>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<ServiceAssignment> ServiceAssignments => Set<ServiceAssignment>();
    public DbSet<WorkOrderLineItem> WorkOrderLineItems => Set<WorkOrderLineItem>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<OpportunityActivity> OpportunityActivities => Set<OpportunityActivity>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationLine> QuotationLines => Set<QuotationLine>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderLine> SalesOrderLines => Set<SalesOrderLine>();
    public DbSet<SalesGoodsIssue> SalesGoodsIssues => Set<SalesGoodsIssue>();
    public DbSet<SalesGoodsIssueLine> SalesGoodsIssueLines =>
        Set<SalesGoodsIssueLine>();
    public DbSet<OrderDelivery> OrderDeliveries => Set<OrderDelivery>();
    public DbSet<OrderDeliveryLine> OrderDeliveryLines =>
        Set<OrderDeliveryLine>();
    public DbSet<SalesOrderQuotation> SalesOrderQuotations =>
        Set<SalesOrderQuotation>();
    public DbSet<SalesOrderPurchaseRequest> SalesOrderPurchaseRequests =>
        Set<SalesOrderPurchaseRequest>();
    public DbSet<PurchaseRequestPurchaseOrder> PurchaseRequestPurchaseOrders =>
        Set<PurchaseRequestPurchaseOrder>();
    public DbSet<PurchaseOrderReceipt> PurchaseOrderReceipts =>
        Set<PurchaseOrderReceipt>();
    public DbSet<PurchaseOrderPayment> PurchaseOrderPayments =>
        Set<PurchaseOrderPayment>();
    public DbSet<SalesOrderDelivery> SalesOrderDeliveries =>
        Set<SalesOrderDelivery>();
    public DbSet<OrderDeliveryGoodsIssue> OrderDeliveryGoodsIssues =>
        Set<OrderDeliveryGoodsIssue>();
    public DbSet<SalesOrderPayment> SalesOrderPayments =>
        Set<SalesOrderPayment>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceLine> SalesInvoiceLines => Set<SalesInvoiceLine>();
    public DbSet<ApiClient> ApiClients => Set<ApiClient>();
    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();
    public DbSet<WebhookSubscription> WebhookSubscriptions =>
        Set<WebhookSubscription>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<DemoWebhookReceipt> DemoWebhookReceipts => Set<DemoWebhookReceipt>();
    public DbSet<WebhookDelivery> WebhookDeliveries =>
        Set<WebhookDelivery>();
    public DbSet<IntegrationLog> IntegrationLogs => Set<IntegrationLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        ConfigurePresence(builder);
        ConfigureOperationalAccounting(builder);
        ConfigureDistribution(builder);
        ConfigureSupplierRefunds(builder);
        ConfigurePaymentWithholdings(builder);
        ConfigureJournalSchedules(builder);
        ConfigureBudgets(builder);
        ConfigureFxValuations(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("Users");
            entity.HasIndex(x => x.EmailCanonical).IsUnique();
            entity.HasIndex(x => x.IsDeleted);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.DefaultCompanyId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Branch>().WithMany().HasForeignKey(x => x.DefaultBranchId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.DefaultWarehouseId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Position>().WithMany()
                .HasForeignKey(x => x.LastActingPositionId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<ApplicationRole>(entity =>
        {
            entity.ToTable("Roles");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("UserLogins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("RoleClaims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("UserTokens");

        builder.Entity<Company>(entity =>
        {
            entity.ToTable("Companies");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.TaxId).IsUnique();
            entity.HasIndex(x => new { x.IsActive, x.IsDeleted });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.BaseCurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AttachmentObject>(entity =>
        {
            entity.ToTable("AttachmentObjects");
            entity.HasIndex(x => new { x.Sha256Hash, x.SizeBytes }).IsUnique();
            entity.HasIndex(x => x.StorageKey).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<Attachment>(entity =>
        {
            entity.ToTable("Attachments");
            entity.HasIndex(x => x.AttachmentObjectId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<AttachmentObject>().WithMany()
                .HasForeignKey(x => x.AttachmentObjectId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UploadedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AttachmentLink>(entity =>
        {
            entity.ToTable("AttachmentLinks");
            entity.HasIndex(x => new { x.Resource, x.EntityId });
            entity.HasIndex(x => new { x.AttachmentId, x.Resource, x.EntityId })
                .IsUnique();
            entity.HasOne<Attachment>().WithMany()
                .HasForeignKey(x => x.AttachmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FieldDefinition>().WithMany()
                .HasForeignKey(x => x.FieldDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserIdentity>(entity =>
        {
            entity.ToTable("UserIdentities");
            entity.HasIndex(x => new { x.Provider, x.ProviderSubject }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.Provider });
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AuthSession>(entity =>
        {
            entity.ToTable("AuthSessions");
            entity.HasIndex(x => new { x.UserId, x.RevokedAt, x.ExpiresAt });
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SettingSecret>(entity =>
        {
            entity.ToTable("SettingSecrets");
            entity.HasIndex(x => new { x.SettingKey, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RevokedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkTask>(entity =>
        {
            entity.ToTable("WorkTasks");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.Status, x.DueAt });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CompletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaskAssignee>(entity =>
        {
            entity.ToTable("TaskAssignees");
            entity.HasIndex(x => new { x.TaskId, x.UserId, x.DeactivatedAt });
            entity.HasOne<WorkTask>().WithMany()
                .HasForeignKey(x => x.TaskId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.AssignedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AssignmentGroup>().WithMany()
                .HasForeignKey(x => x.AssignmentGroupId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaskComment>(entity =>
        {
            entity.ToTable("TaskComments");
            entity.HasIndex(x => new { x.TaskId, x.CreatedAt });
            entity.HasOne<WorkTask>().WithMany()
                .HasForeignKey(x => x.TaskId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaskChecklist>(entity =>
        {
            entity.ToTable("TaskChecklists");
            entity.HasIndex(x => new { x.TaskId, x.SortOrder }).IsUnique();
            entity.HasOne<WorkTask>().WithMany()
                .HasForeignKey(x => x.TaskId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CompletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AssignmentGroup>(entity =>
        {
            entity.ToTable("AssignmentGroups");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AssignmentGroupMember>(entity =>
        {
            entity.ToTable("AssignmentGroupMembers");
            entity.HasIndex(x => new
            {
                x.AssignmentGroupId,
                x.UserId,
                x.RemovedAt
            });
            entity.HasOne<AssignmentGroup>().WithMany()
                .HasForeignKey(x => x.AssignmentGroupId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.AddedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasIndex(x => new
            {
                x.RecipientUserId,
                x.DeduplicationKey
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.RecipientUserId,
                x.ReadAt,
                x.DismissedAt,
                x.CreatedAt
            });
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RecipientUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkTask>().WithMany()
                .HasForeignKey(x => x.TaskId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NotificationPreference>(entity =>
        {
            entity.ToTable("NotificationPreferences");
            entity.HasIndex(x => new { x.UserId, x.EventCode }).IsUnique();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReminderRule>(entity =>
        {
            entity.ToTable("ReminderRules");
            entity.HasIndex(x => new { x.EventCode, x.OffsetMinutes });
        });
        builder.Entity<Position>(entity =>
        {
            entity.ToTable("Positions");
            entity.HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
            entity.HasIndex(x => x.DepartmentId);
            entity.HasIndex(x => new { x.IsActive, x.IsDeleted });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Company>().WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserPosition>(entity =>
        {
            entity.ToTable("UserPositions");
            entity.HasIndex(x => new
            {
                x.UserId,
                x.PositionId,
                x.ValidFrom,
                x.ValidTo
            }).IsUnique();
            entity.HasIndex(x => new { x.PositionId, x.ValidFrom, x.ValidTo });
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Position>().WithMany()
                .HasForeignKey(x => x.PositionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PositionParent>(entity =>
        {
            entity.ToTable("PositionParents");
            entity.HasIndex(x => new
            {
                x.ChildPositionId,
                x.ParentPositionId,
                x.ValidFrom,
                x.ValidTo
            }).IsUnique();
            entity.HasOne<Position>().WithMany()
                .HasForeignKey(x => x.ChildPositionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Position>().WithMany()
                .HasForeignKey(x => x.ParentPositionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkflowDefinition>(entity =>
        {
            entity.ToTable("WorkflowDefinitions");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.Resource, x.EventCode, x.IsActive });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkflowVersion>(entity =>
        {
            entity.ToTable("WorkflowVersions");
            entity.HasIndex(x => new
            {
                x.WorkflowDefinitionId,
                x.VersionNumber
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.WorkflowDefinitionId,
                x.Status,
                x.EffectiveFrom,
                x.EffectiveTo
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<WorkflowDefinition>().WithMany()
                .HasForeignKey(x => x.WorkflowDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkflowVersion>().WithMany()
                .HasForeignKey(x => x.RollbackSourceVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.TestedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RetiredBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkflowStep>(entity =>
        {
            entity.ToTable("WorkflowSteps");
            entity.HasIndex(x => new
            {
                x.WorkflowVersionId,
                x.Sequence
            }).IsUnique();
            entity.Property(x => x.MinimumPercentage).HasPrecision(5, 2);
            entity.HasOne<WorkflowVersion>().WithMany()
                .HasForeignKey(x => x.WorkflowVersionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkflowInstance>(entity =>
        {
            entity.ToTable("WorkflowInstances");
            entity.HasIndex(x => new
            {
                x.Resource,
                x.EntityId,
                x.EventCode,
                x.DocumentRevisionNo
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.Resource,
                x.Status,
                x.StartedAt
            });
            entity.HasIndex(x => new
            {
                x.Resource,
                x.StartIdempotencyKey
            }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<WorkflowVersion>().WithMany()
                .HasForeignKey(x => x.WorkflowVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkflowStep>().WithMany()
                .HasForeignKey(x => x.CurrentStepId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.StartedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ApprovalAction>(entity =>
        {
            entity.ToTable("ApprovalActions");
            entity.HasIndex(x => new
            {
                x.WorkflowInstanceId,
                x.IdempotencyKey
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.WorkflowInstanceId,
                x.WorkflowStepId,
                x.CycleNumber,
                x.AssignedUserId,
                x.Action
            });
            entity.HasOne<WorkflowInstance>().WithMany()
                .HasForeignKey(x => x.WorkflowInstanceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkflowStep>().WithMany()
                .HasForeignKey(x => x.WorkflowStepId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Position>().WithMany()
                .HasForeignKey(x => x.AssignedPositionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ActedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Position>().WithMany()
                .HasForeignKey(x => x.ActingPositionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DelegatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CustomFieldDefinition>(entity =>
        {
            entity.ToTable("CustomFieldDefinitions");
            entity.HasIndex(x => new
            {
                x.Resource,
                x.NormalizedFieldKey
            }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CustomFieldVersion>(entity =>
        {
            entity.ToTable("CustomFieldVersions");
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.VersionNumber
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.Status
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<CustomFieldDefinition>().WithMany()
                .HasForeignKey(x => x.CustomFieldDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.TestedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.InactivatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CustomFieldIndex>(entity =>
        {
            entity.ToTable("CustomFieldIndexes");
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.EntityId
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.UniqueValueHash
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.TextValueNormalized
            });
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.NumberValue
            });
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.DateValue
            });
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.DateTimeValue
            });
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.BooleanValue
            });
            entity.HasIndex(x => new
            {
                x.CustomFieldDefinitionId,
                x.ReferenceValueId
            });
            entity.Property(x => x.NumberValue).HasPrecision(28, 10);
            entity.HasOne<CustomFieldDefinition>().WithMany()
                .HasForeignKey(x => x.CustomFieldDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CustomFieldVersion>().WithMany()
                .HasForeignKey(x => x.CustomFieldVersionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FormDefinition>(entity =>
        {
            entity.ToTable("FormDefinitions");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new
            {
                x.Resource,
                x.Context
            }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FormVersion>(entity =>
        {
            entity.ToTable("FormVersions");
            entity.HasIndex(x => new
            {
                x.FormDefinitionId,
                x.VersionNumber
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.FormDefinitionId,
                x.Status
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FormDefinition>().WithMany()
                .HasForeignKey(x => x.FormDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.TestedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RetiredBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("RolePermissions");
            entity.HasIndex(x => new { x.RoleId, x.Resource, x.Action }).IsUnique();
        });
        builder.Entity<PasswordResetToken>(entity =>
        {
            entity.ToTable("PasswordResetTokens");
            entity.HasIndex(x => x.TokenHash).IsUnique();
        });
        builder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("SystemSettings");
            entity.HasIndex(x => x.SettingKey).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("AuditLogs");
            entity.HasIndex(x => x.CorrelationId);
            entity.HasIndex(x => x.EventHash).IsUnique();
        });
        builder.Entity<AuditChainHead>(entity =>
        {
            entity.ToTable("AuditChainHeads");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<FieldDefinition>(entity =>
        {
            entity.ToTable("FieldDefinitions");
            entity.HasIndex(x => new { x.Resource, x.FieldKey }).IsUnique();
            entity.HasIndex(x => x.CustomFieldDefinitionId).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<CustomFieldDefinition>().WithMany()
                .HasForeignKey(x => x.CustomFieldDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<RoleFieldAccess>(entity =>
        {
            entity.ToTable("RoleFieldAccesses");
            entity.HasIndex(x => new { x.RoleId, x.FieldDefinitionId }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FieldDefinition>().WithMany().HasForeignKey(x => x.FieldDefinitionId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserRoleScopePolicy>(entity =>
        {
            entity.ToTable("UserRoleScopePolicies");
            entity.HasIndex(x => new { x.UserId, x.RoleId, x.DimensionType }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationRole>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<UserRoleScopeValue>(entity =>
        {
            entity.ToTable("UserRoleScopeValues");
            entity.HasIndex(x => new { x.ScopePolicyId, x.ScopeId }).IsUnique();
            entity.HasOne<UserRoleScopePolicy>().WithMany().HasForeignKey(x => x.ScopePolicyId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<CodeSequence>(entity =>
        {
            entity.ToTable("CodeSequences");
            entity.HasIndex(x => x.EntityType).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<TransactionSequence>(entity =>
        {
            entity.ToTable("TransactionSequences");
            entity.HasIndex(x => x.DocumentType).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });

        builder.Entity<Branch>(entity =>
        {
            entity.ToTable("Branches");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<HolidayCalendarEvent>(entity =>
        {
            entity.ToTable("HolidayCalendarEvents");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => new { x.CompanyId, x.BranchId, x.HolidayDate });
            entity.HasIndex(x => new { x.HolidayDate, x.IsActive, x.IsDeleted });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Company>().WithMany()
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Warehouse>(entity =>
        {
            entity.ToTable("Warehouses");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Department>(entity =>
        {
            entity.ToTable("Departments");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ManagerUserId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<Currency>(entity =>
        {
            entity.ToTable("Currencies");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.CurrencyCode).IsUnique();
            entity.HasIndex(x => x.IsoCode).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => x.IsDeleted);
            entity.Property(x => x.RoundingIncrement)
                .HasPrecision(19, 9);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ExchangeRate>(entity =>
        {
            entity.ToTable("ExchangeRates");
            entity.HasIndex(x => new
            {
                x.CurrencyId,
                x.BaseCurrencyId,
                x.RateDate,
                x.VersionNo
            }).IsUnique();
            entity.HasIndex(x => x.CurrentKey).IsUnique();
            entity.HasIndex(x => new
            {
                x.CurrencyId,
                x.BaseCurrencyId,
                x.IsCurrent,
                x.RateDate
            });
            entity.Property(x => x.Rate).HasPrecision(28, 12);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.BaseCurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ExchangeRate>().WithMany()
                .HasForeignKey(x => x.SupersedesRateId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesPriceList>(entity =>
        {
            entity.ToTable("SalesPriceLists");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => x.IsDeleted);
            entity.HasIndex(x => new { x.CurrencyId, x.BranchId, x.IsActive });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesPriceListVersion>(entity =>
        {
            entity.ToTable("SalesPriceListVersions");
            entity.HasIndex(x => new
            {
                x.SalesPriceListId,
                x.VersionNo
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.SalesPriceListId,
                x.Status,
                x.ValidFrom,
                x.ValidTo
            });
            entity.HasIndex(x => x.SupersedesVersionId).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<SalesPriceList>().WithMany()
                .HasForeignKey(x => x.SalesPriceListId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesPriceListVersion>().WithMany()
                .HasForeignKey(x => x.SupersedesVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesPriceListItem>(entity =>
        {
            entity.ToTable("SalesPriceListItems");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new
            {
                x.SalesPriceListVersionId,
                x.ProductId,
                x.UnitOfMeasureId,
                x.MinimumQuantity,
                x.ArchiveKey
            }).IsUnique().HasDatabaseName("UX_SalesPriceListItems_TierArchive");
            entity.Property(x => x.MinimumQuantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitPrice).HasPrecision(19, 6);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<SalesPriceListVersion>().WithMany()
                .HasForeignKey(x => x.SalesPriceListVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UnitOfMeasure>().WithMany()
                .HasForeignKey(x => x.UnitOfMeasureId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchasePriceList>(entity =>
        {
            entity.ToTable("PurchasePriceLists");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => x.IsDeleted);
            entity.HasIndex(x => new { x.CurrencyId, x.BranchId, x.IsActive });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchasePriceListVersion>(entity =>
        {
            entity.ToTable("PurchasePriceListVersions");
            entity.HasIndex(x => new
            {
                x.PurchasePriceListId,
                x.VersionNo
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.PurchasePriceListId,
                x.Status,
                x.ValidFrom,
                x.ValidTo
            });
            entity.HasIndex(x => x.SupersedesVersionId).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PurchasePriceList>().WithMany()
                .HasForeignKey(x => x.PurchasePriceListId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchasePriceListVersion>().WithMany()
                .HasForeignKey(x => x.SupersedesVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchasePriceListItem>(entity =>
        {
            entity.ToTable("PurchasePriceListItems");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new
            {
                x.PurchasePriceListVersionId,
                x.ProductSupplierId,
                x.UnitOfMeasureId,
                x.MinimumQuantity,
                x.ArchiveKey
            }).IsUnique().HasDatabaseName("UX_PurchasePriceListItems_TierArchive");
            entity.Property(x => x.MinimumQuantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitPrice).HasPrecision(19, 6);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PurchasePriceListVersion>().WithMany()
                .HasForeignKey(x => x.PurchasePriceListVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductSupplier>().WithMany()
                .HasForeignKey(x => x.ProductSupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UnitOfMeasure>().WithMany()
                .HasForeignKey(x => x.UnitOfMeasureId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PriceListImportBatch>(entity =>
        {
            entity.ToTable("PriceListImportBatches");
            entity.HasIndex(x => new
            {
                x.Kind,
                x.PriceListVersionId,
                x.CreatedAt
            });
            entity.HasIndex(x => new
            {
                x.Status,
                x.ExpiresAt
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CommittedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BusinessPartner>(entity =>
        {
            entity.ToTable("BusinessPartners");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.CustomerGroupId);
            entity.HasIndex(x => x.SupplierGroupId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartnerGroup>().WithMany()
                .HasForeignKey(x => x.CustomerGroupId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartnerGroup>().WithMany()
                .HasForeignKey(x => x.SupplierGroupId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<BusinessPartnerGroup>(entity =>
        {
            entity.ToTable("BusinessPartnerGroups");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => new
            {
                x.GroupKind,
                x.IsActive,
                x.IsDeleted
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<SalesPriceList>().WithMany()
                .HasForeignKey(x => x.SalesPriceListId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchasePriceList>().WithMany()
                .HasForeignKey(x => x.PurchasePriceListId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentTerm>().WithMany()
                .HasForeignKey(x => x.PaymentTermId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Bank>(entity =>
        {
            entity.ToTable("Banks");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => new
            {
                x.CountryCode,
                x.BankCode
            }).IsUnique();
            entity.HasIndex(x => x.IsDeleted);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Attachment>().WithMany()
                .HasForeignKey(x => x.LogoAttachmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Bank>().WithMany()
                .HasForeignKey(x => x.MergedIntoBankId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PartnerBankAccount>(entity =>
        {
            entity.ToTable("PartnerBankAccounts");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => x.AccountNumberHash);
            entity.HasIndex(x => new
            {
                x.BusinessPartnerId,
                x.IsActive,
                x.IsDeleted
            });
            entity.Property(x => x.AccountNumberEncrypted)
                .HasMaxLength(256);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Bank>().WithMany()
                .HasForeignKey(x => x.BankId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.VerifiedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PartnerBankAccountPrimary>(entity =>
        {
            entity.ToTable("PartnerBankAccountPrimaries");
            entity.HasIndex(x => new
            {
                x.BusinessPartnerId,
                x.CurrencyId,
                x.Direction
            }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PartnerBankAccount>().WithMany()
                .HasForeignKey(x => x.PartnerBankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaymentTerm>(entity =>
        {
            entity.ToTable("PaymentTerms");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaymentTermLine>(entity =>
        {
            entity.ToTable("PaymentTermLines");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new
            {
                x.PaymentTermId,
                x.SequenceNo
            }).IsUnique();
            entity.Property(x => x.Percentage).HasPrecision(7, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PaymentTerm>().WithMany()
                .HasForeignKey(x => x.PaymentTermId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaxCode>(entity =>
        {
            entity.ToTable("TaxCodes");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => x.GovernmentCode);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.InputTaxAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.OutputTaxAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.PayableAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.ReceivableAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaxRateVersion>(entity =>
        {
            entity.ToTable("TaxRateVersions");
            entity.HasIndex(x => new { x.TaxCodeId, x.VersionNo }).IsUnique();
            entity.HasIndex(x => new
            {
                x.TaxCodeId,
                x.Status,
                x.ValidFrom,
                x.ValidTo
            });
            entity.Property(x => x.RatePercentage).HasPrecision(9, 6);
            entity.Property(x => x.FixedAmount).HasPrecision(19, 6);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<TaxCode>().WithMany()
                .HasForeignKey(x => x.TaxCodeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.SubmittedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RejectedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FiscalYear>(entity =>
        {
            entity.ToTable("FiscalYears");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => new { x.StartDate, x.EndDate });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FiscalPeriod>(entity =>
        {
            entity.ToTable("FiscalPeriods");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.FiscalYearId, x.PeriodNo, x.ArchiveKey }).IsUnique();
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.StartDate, x.EndDate });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FiscalYear>().WithMany().HasForeignKey(x => x.FiscalYearId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SoftClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.HardClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FiscalPeriodModuleLock>(entity =>
        {
            entity.ToTable("FiscalPeriodModuleLocks");
            entity.HasQueryFilter(x => !x.IsDeleted && FiscalPeriods.Any(p => p.Id == x.FiscalPeriodId));
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.FiscalPeriodId, x.Module }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FiscalPeriod>().WithMany().HasForeignKey(x => x.FiscalPeriodId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FiscalPeriodReopenRequest>(entity =>
        {
            entity.ToTable("FiscalPeriodReopenRequests");
            entity.HasIndex(x => new { x.FiscalPeriodModuleLockId, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FiscalPeriodModuleLock>().WithMany()
                .HasForeignKey(x => x.FiscalPeriodModuleLockId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DecidedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FiscalClosingChecklistItem>(entity =>
        {
            entity.ToTable("FiscalClosingChecklistItems");
            entity.HasIndex(x => new
            {
                x.FiscalPeriodId,
                x.Module,
                x.ChecklistKey,
                x.Status
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FiscalPeriod>().WithMany()
                .HasForeignKey(x => x.FiscalPeriodId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkTask>().WithMany()
                .HasForeignKey(x => x.TaskId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ResolvedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FiscalPostingException>(entity =>
        {
            entity.ToTable("FiscalPostingExceptions");
            entity.HasIndex(x => new
            {
                x.FiscalPeriodId,
                x.Module,
                x.PostingDate
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FiscalPeriod>().WithMany()
                .HasForeignKey(x => x.FiscalPeriodId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<JournalEntry>(entity =>
        {
            entity.ToTable("JournalEntries");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.Status, x.PostingDate });
            entity.HasIndex(x => new { x.BranchId, x.FiscalPeriodId });
            entity.HasIndex(x => new { x.SourceType, x.SourceNumber });
            entity.Property(x => x.TotalDebit).HasPrecision(19, 4);
            entity.Property(x => x.TotalCredit).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FiscalPeriod>().WithMany()
                .HasForeignKey(x => x.FiscalPeriodId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<JournalEntry>().WithMany()
                .HasForeignKey(x => x.ReversalOfJournalEntryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<JournalEntry>().WithMany()
                .HasForeignKey(x => x.ReversalJournalEntryId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.SubmittedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PostedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ReversedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<JournalEntryLine>(entity =>
        {
            entity.ToTable("JournalEntryLines");
            entity.HasIndex(x => new { x.JournalEntryId, x.LineNumber })
                .IsUnique();
            entity.HasIndex(x => x.FinanceAccountId);
            entity.HasIndex(x => x.BusinessPartnerId);
            entity.Property(x => x.DebitAmount).HasPrecision(19, 4);
            entity.Property(x => x.CreditAmount).HasPrecision(19, 4);
            entity.Property(x => x.ExchangeRateSnapshot)
                .HasPrecision(28, 12);
            entity.Property(x => x.BaseDebitAmount).HasPrecision(19, 4);
            entity.Property(x => x.BaseCreditAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<JournalEntry>().WithMany()
                .HasForeignKey(x => x.JournalEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.FinanceAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaymentMethod>(entity =>
        {
            entity.ToTable("PaymentMethods");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => new { x.MethodType, x.IsActive, x.IsDeleted });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OpenItem>(entity =>
        {
            entity.ToTable("OpenItems");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.BusinessPartnerId, x.Status, x.DueDate });
            entity.HasIndex(x => new { x.BranchId, x.CurrencyId, x.Status });
            entity.HasIndex(x => new { x.SourceType, x.SourceNumber });
            entity.Property(x => x.OriginalAmount).HasPrecision(19, 4);
            entity.Property(x => x.SettledAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Payment>(entity =>
        {
            entity.ToTable("Payments");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.Status, x.TransactionDate });
            entity.HasIndex(x => new { x.BusinessPartnerId, x.Status });
            entity.Property(x => x.Amount).HasPrecision(19, 4);
            entity.Property(x => x.AppliedAmount).HasPrecision(19, 4);
            entity.Property(x => x.ExchangeRateSnapshot).HasPrecision(28, 12);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentMethod>().WithMany()
                .HasForeignKey(x => x.PaymentMethodId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.CashBankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PartnerBankAccount>().WithMany()
                .HasForeignKey(x => x.PartnerBankAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(x => x.ReversalOfPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(x => x.ReversalPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.SubmittedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PostedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaymentAllocation>(entity =>
        {
            entity.ToTable("PaymentAllocations");
            entity.HasQueryFilter(x => !x.IsDeleted);
            entity.HasIndex(x => new { x.PaymentId, x.LineNumber }).IsUnique();
            entity.HasIndex(x => new { x.PaymentId, x.OpenItemId, x.ArchiveKey }).IsUnique();
            entity.HasIndex(x => x.OpenItemId);
            entity.Property(x => x.Amount).HasPrecision(19, 4);
            entity.Property(x => x.DiscountAmount).HasPrecision(19, 4);
            entity.Property(x => x.WriteOffAmount).HasPrecision(19, 4);
            entity.Property(x => x.RealizedFxGainLoss).HasPrecision(19, 4);
            entity.Property(x => x.ExchangeRateSnapshot).HasPrecision(28, 12);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OpenItem>().WithMany()
                .HasForeignKey(x => x.OpenItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PaymentInstrument>(entity =>
        {
            entity.ToTable("PaymentInstruments");
            entity.HasIndex(x => new
            {
                x.PaymentId,
                x.InstrumentNumber
            }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.DueDate });
            entity.Property(x => x.Amount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Bank>().WithMany()
                .HasForeignKey(x => x.BankId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseRequest>(entity =>
        {
            entity.ToTable("PurchaseRequests");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.Status, x.RequestDate });
            entity.HasIndex(x => new { x.BranchId, x.DepartmentId, x.Status });
            entity.Property(x => x.EstimatedTotal).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RequesterUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany()
                .HasForeignKey(x => x.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.SubmittedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseRequestLine>(entity =>
        {
            entity.ToTable("PurchaseRequestLines");
            entity.HasIndex(x => new { x.PurchaseRequestId, x.LineNumber })
                .IsUnique();
            entity.HasIndex(x => new { x.ProductId, x.SuggestedSupplierId });
            entity.Property(x => x.RequestedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.SourcedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.EstimatedUnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PurchaseRequest>().WithMany()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.SuggestedSupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseOrder>(entity =>
        {
            entity.ToTable("PurchaseOrders");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.SupplierId, x.Status, x.OrderDate });
            entity.HasIndex(x => new { x.BranchId, x.Status });
            entity.Property(x => x.ExchangeRateSnapshot).HasPrecision(28, 12);
            entity.Property(x => x.SubtotalAmount).HasPrecision(19, 4);
            entity.Property(x => x.DiscountAmount).HasPrecision(19, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(19, 4);
            entity.Property(x => x.FreightAmount).HasPrecision(19, 4);
            entity.Property(x => x.TotalAmount).HasPrecision(19, 4);
            entity.Property(x => x.ReceivedAmount).HasPrecision(19, 4);
            entity.Property(x => x.InvoicedAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Department>().WithMany()
                .HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany()
                .HasForeignKey(x => x.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentTerm>().WithMany()
                .HasForeignKey(x => x.PaymentTermId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.SubmittedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseOrderLine>(entity =>
        {
            entity.ToTable("PurchaseOrderLines");
            entity.HasIndex(x => new { x.PurchaseOrderId, x.LineNumber })
                .IsUnique();
            entity.HasIndex(x => x.PurchaseRequestLineId);
            entity.HasIndex(x => x.ProductId);
            entity.Property(x => x.OrderedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReceivedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.InvoicedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.CancelledQuantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.DiscountAmount).HasPrecision(19, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(19, 4);
            entity.Property(x => x.LineTotal).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseRequestLine>().WithMany()
                .HasForeignKey(x => x.PurchaseRequestLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseReceipt>(entity =>
        {
            entity.ToTable("PurchaseReceipts");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.PurchaseOrderId, x.Status });
            entity.HasIndex(x => new { x.SupplierId, x.ReceiptDate });
            entity.Property(x => x.AcceptedAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany()
                .HasForeignKey(x => x.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PostedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseReceiptLine>(entity =>
        {
            entity.ToTable("PurchaseReceiptLines");
            entity.HasIndex(x => new { x.PurchaseReceiptId, x.LineNumber })
                .IsUnique();
            entity.HasIndex(x => x.PurchaseOrderLineId);
            entity.Property(x => x.ReceivedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.AcceptedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.RejectedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitCost).HasPrecision(19, 4);
            entity.Property(x => x.LineAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<PurchaseReceipt>().WithMany()
                .HasForeignKey(x => x.PurchaseReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseOrderLine>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierInvoice>(entity =>
        {
            entity.ToTable("SupplierInvoices");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new
            {
                x.SupplierId,
                x.SupplierInvoiceNumber
            }).IsUnique();
            entity.HasIndex(x => new { x.PurchaseOrderId, x.Status });
            entity.HasIndex(x => x.OpenItemId).IsUnique();
            entity.Property(x => x.SubtotalAmount).HasPrecision(19, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(19, 4);
            entity.Property(x => x.FreightAmount).HasPrecision(19, 4);
            entity.Property(x => x.TotalAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OpenItem>().WithMany()
                .HasForeignKey(x => x.OpenItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PostedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierInvoiceLine>(entity =>
        {
            entity.ToTable("SupplierInvoiceLines");
            entity.HasIndex(x => new { x.SupplierInvoiceId, x.LineNumber })
                .IsUnique();
            entity.HasIndex(x => x.PurchaseOrderLineId);
            entity.HasIndex(x => x.PurchaseReceiptLineId);
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.TaxAmount).HasPrecision(19, 4);
            entity.Property(x => x.LineTotal).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<SupplierInvoice>().WithMany()
                .HasForeignKey(x => x.SupplierInvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseOrderLine>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseReceiptLine>().WithMany()
                .HasForeignKey(x => x.PurchaseReceiptLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ThreeWayMatch>(entity =>
        {
            entity.ToTable("ThreeWayMatches");
            entity.HasIndex(x => x.SupplierInvoiceLineId).IsUnique();
            entity.HasIndex(x => new { x.PurchaseOrderId, x.Status });
            entity.HasIndex(x => new { x.SupplierInvoiceId, x.Status });
            entity.Property(x => x.OrderedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReceivedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.InvoicedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.QuantityVariance).HasPrecision(19, 6);
            entity.Property(x => x.UnitPriceVariance).HasPrecision(19, 4);
            entity.Property(x => x.AmountVariance).HasPrecision(19, 4);
            entity.Property(x => x.ToleranceQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ToleranceAmount).HasPrecision(19, 4);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<SupplierInvoice>().WithMany()
                .HasForeignKey(x => x.SupplierInvoiceId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<SupplierInvoiceLine>().WithMany()
                .HasForeignKey(x => x.SupplierInvoiceLineId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseOrderLine>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseReceipt>().WithMany()
                .HasForeignKey(x => x.PurchaseReceiptId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PurchaseReceiptLine>().WithMany()
                .HasForeignKey(x => x.PurchaseReceiptLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportDefinition>(entity =>
        {
            entity.ToTable("ReportDefinitions");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.DatasetCode, x.Status, x.IsDeleted });
            entity.HasIndex(x => new { x.RequiredResource, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ReportDefinition>().WithMany()
                .HasForeignKey(x => x.SourceReportDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.TestedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PublishedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RetiredBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportSavedView>(entity =>
        {
            entity.ToTable("ReportSavedViews");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.ReportDefinitionId, x.OwnerUserId, x.Name })
                .IsUnique();
            entity.HasIndex(x => new { x.Scope, x.RoleId, x.AssignmentGroupId });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ReportDefinition>().WithMany()
                .HasForeignKey(x => x.ReportDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationRole>().WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AssignmentGroup>().WithMany()
                .HasForeignKey(x => x.AssignmentGroupId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Dashboard>(entity =>
        {
            entity.ToTable("Dashboards");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.OwnerType, x.OwnerUserId, x.RoleId, x.IsDefault });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationRole>().WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<DashboardWidget>(entity =>
        {
            entity.ToTable("DashboardWidgets");
            entity.HasIndex(x => new { x.DashboardId, x.WidgetKey }).IsUnique();
            entity.HasIndex(x => x.ReportDefinitionId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Dashboard>().WithMany()
                .HasForeignKey(x => x.DashboardId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ReportDefinition>().WithMany()
                .HasForeignKey(x => x.ReportDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ReportSavedView>().WithMany()
                .HasForeignKey(x => x.SavedViewId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportSchedule>(entity =>
        {
            entity.ToTable("ReportSchedules");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.ReportDefinitionId, x.Status, x.NextRunAt });
            entity.HasIndex(x => new { x.Status, x.NextRunAt });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ReportDefinition>().WithMany()
                .HasForeignKey(x => x.ReportDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ReportSavedView>().WithMany()
                .HasForeignKey(x => x.SavedViewId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        ConfigureReportScheduler(builder);
        ConfigureSupplierQualifications(builder);
        ConfigurePurchaseRfqs(builder);
        ConfigureWorkspaceSelection(builder);
        builder.Entity<ReportExecution>(entity =>
        {
            entity.ToTable("ReportExecutions");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.ReportDefinitionId, x.RequestedAt });
            entity.HasIndex(x => new { x.RequestedBy, x.RequestedAt });
            entity.HasIndex(x => x.SnapshotKey);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ReportDefinition>().WithMany()
                .HasForeignKey(x => x.ReportDefinitionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ReportSavedView>().WithMany()
                .HasForeignKey(x => x.SavedViewId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ReportSchedule>().WithMany()
                .HasForeignKey(x => x.ScheduleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RequestedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportExport>(entity =>
        {
            entity.ToTable("ReportExports");
            entity.HasIndex(x => new { x.ReportExecutionId, x.ExportFormat }).IsUnique();
            entity.HasIndex(x => new { x.RequestedBy, x.CreatedAt });
            entity.HasIndex(x => x.DownloadTokenHash).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ReportExecution>().WithMany()
                .HasForeignKey(x => x.ReportExecutionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RequestedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinanceAccountType>(entity =>
        {
            entity.ToTable("FinanceAccountTypes");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.SystemType).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinanceAccountSubtype>(entity =>
        {
            entity.ToTable("FinanceAccountSubtypes");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.SystemBehaviorKey).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FinanceAccountType>().WithMany()
                .HasForeignKey(x => x.AccountTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinanceAccount>(entity =>
        {
            entity.ToTable("FinanceAccounts");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.ReferenceCode).IsUnique();
            entity.HasIndex(x => x.AccountNumber).IsUnique();
            entity.HasIndex(x => x.SystemAccountKey).IsUnique();
            entity.HasIndex(x => new { x.ParentAccountId, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.ParentAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FinanceAccountType>().WithMany()
                .HasForeignKey(x => x.AccountTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<FinanceAccountSubtype>().WithMany()
                .HasForeignKey(x => x.AccountSubtypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DeletedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<FinanceAccountChangeRequest>(entity =>
        {
            entity.ToTable("FinanceAccountChangeRequests");
            entity.HasIndex(x => new
            {
                x.FinanceAccountId,
                x.RevisionNo
            }).IsUnique();
            entity.HasIndex(x => new
            {
                x.FinanceAccountId,
                x.Status
            });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<FinanceAccount>().WithMany()
                .HasForeignKey(x => x.FinanceAccountId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.SubmittedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.DecidedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ProductCategory>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<ProductBrand>().WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<ProductTypeMaster>().WithMany().HasForeignKey(x => x.ProductTypeMasterId).OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<ProductCategory>(entity =>
        {
            entity.ToTable("ProductCategories");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ProductCategory>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProductBrand>(entity =>
        {
            entity.ToTable("ProductBrands");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<ProductTypeMaster>(entity =>
        {
            entity.ToTable("ProductTypes");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<UomCategory>(entity =>
        {
            entity.ToTable("UomCategories");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<UnitOfMeasure>(entity =>
        {
            entity.ToTable("UnitsOfMeasure");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.FactorToReference).HasPrecision(28, 12);
            entity.HasOne<UomCategory>().WithMany().HasForeignKey(x => x.UomCategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProductUom>(entity =>
        {
            entity.ToTable("ProductUoms");
            entity.HasIndex(x => new { x.ProductId, x.UnitOfMeasureId, x.VersionNo }).IsUnique();
            entity.Property(x => x.ConversionFactorToBase).HasPrecision(28, 12);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProductIdentifier>(entity =>
        {
            entity.ToTable("ProductIdentifiers");
            entity.HasIndex(x => x.Value).IsUnique();
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ProductUom>().WithMany().HasForeignKey(x => x.ProductUomId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProductSupplier>(entity =>
        {
            entity.ToTable("ProductSuppliers");
            entity.HasIndex(x => new { x.ProductId, x.BusinessPartnerId }).IsUnique();
            entity.Property(x => x.MinimumOrderQuantity).HasPrecision(19, 6);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.BusinessPartnerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductUom>().WithMany().HasForeignKey(x => x.ProductUomId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WarehouseProductLocation>(entity =>
        {
            entity.ToTable("WarehouseProductLocations");
            entity.HasIndex(x => new { x.WarehouseId, x.ProductId }).IsUnique();
            entity.HasIndex(x => new { x.WarehouseId, x.Shelf });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Warehouse>().WithMany()
                .HasForeignKey(x => x.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StockBalance>(entity =>
        {
            entity.ToTable("StockBalances");
            entity.HasIndex(x => new { x.ProductId, x.WarehouseId }).IsUnique();
            entity.Property(x => x.OnHandQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReservedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.InTransitQuantity).HasPrecision(19, 6);
            entity.Property(x => x.QuarantineQuantity).HasPrecision(19, 6);
            entity.Property(x => x.BlockedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StockLotSerial>(entity =>
        {
            entity.ToTable("StockLotSerials");
            entity.HasIndex(x => new { x.ProductId, x.Number }).IsUnique();
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StockSerialIdentifier>(entity =>
        {
            entity.ToTable("StockSerialIdentifiers");
            entity.HasIndex(x => x.Value).IsUnique();
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<StockLedgerEntry>(entity =>
        {
            entity.ToTable("StockLedgerEntries");
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.Status, x.PostedAt });
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitCost).HasPrecision(19, 6);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryReservation>(entity =>
        {
            entity.ToTable("InventoryReservations");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.RequestedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReservedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ConsumedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReleasedQuantity).HasPrecision(19, 6);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryTransfer>(entity =>
        {
            entity.ToTable("InventoryTransfers");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.SourceWarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.DestinationWarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryTransferLine>(entity =>
        {
            entity.ToTable("InventoryTransferLines");
            entity.HasIndex(x => new { x.InventoryTransferId, x.LineNumber }).IsUnique();
            entity.Property(x => x.RequestedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ShippedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReceivedQuantity).HasPrecision(19, 6);
            entity.HasOne<InventoryTransfer>().WithMany().HasForeignKey(x => x.InventoryTransferId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryAdjustmentReason>(entity =>
        {
            entity.ToTable("InventoryAdjustmentReasons");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<InventoryAdjustment>(entity =>
        {
            entity.ToTable("InventoryAdjustments");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<InventoryAdjustmentReason>().WithMany().HasForeignKey(x => x.ReasonId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryAdjustmentLine>(entity =>
        {
            entity.ToTable("InventoryAdjustmentLines");
            entity.HasIndex(x => new { x.InventoryAdjustmentId, x.LineNumber }).IsUnique();
            entity.Property(x => x.SystemQuantity).HasPrecision(19, 6);
            entity.Property(x => x.AdjustedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitCost).HasPrecision(19, 6);
            entity.HasOne<InventoryAdjustment>().WithMany().HasForeignKey(x => x.InventoryAdjustmentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryStockCount>(entity =>
        {
            entity.ToTable("InventoryStockCounts");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InventoryStockCountLine>(entity =>
        {
            entity.ToTable("InventoryStockCountLines");
            entity.HasIndex(x => new { x.InventoryStockCountId, x.LineNumber }).IsUnique();
            entity.Property(x => x.SystemQuantity).HasPrecision(19, 6);
            entity.Property(x => x.CountedQuantity).HasPrecision(19, 6);
            entity.HasOne<InventoryStockCount>().WithMany().HasForeignKey(x => x.InventoryStockCountId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReorderPolicy>(entity =>
        {
            entity.ToTable("ReorderPolicies");
            entity.HasIndex(x => new { x.ProductId, x.WarehouseId }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.MinimumQuantity).HasPrecision(19, 6);
            entity.Property(x => x.MaximumQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ReorderPoint).HasPrecision(19, 6);
            entity.Property(x => x.SafetyStock).HasPrecision(19, 6);
            entity.Property(x => x.OrderMultiple).HasPrecision(19, 6);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.SourceWarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ServiceCase>(entity =>
        {
            entity.ToTable("ServiceCases");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.OwnerUserId, x.Status, x.TargetResolutionAt });
            entity.HasIndex(x => new { x.BusinessPartnerId, x.Status, x.ReportedAt });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.BusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ResolvedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ClosedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkOrder>(entity =>
        {
            entity.ToTable("WorkOrders");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.ServiceCaseId, x.Status });
            entity.HasIndex(x => new { x.OwnerUserId, x.Status, x.ScheduledStart });
            entity.HasIndex(x => new { x.BranchId, x.Status, x.ScheduledStart });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ServiceCase>().WithMany()
                .HasForeignKey(x => x.ServiceCaseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Branch>().WithMany()
                .HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CompletedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CancelledBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ServiceAssignment>(entity =>
        {
            entity.ToTable("ServiceAssignments");
            entity.HasIndex(x => new { x.WorkOrderId, x.SequenceNumber }).IsUnique();
            entity.HasIndex(x => new { x.WorkOrderId, x.Status });
            entity.HasIndex(x => new { x.TechnicianUserId, x.Status, x.ScheduledStart });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<WorkOrder>().WithMany()
                .HasForeignKey(x => x.WorkOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.TechnicianUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WorkOrderLineItem>(entity =>
        {
            entity.ToTable("WorkOrderLineItems");
            entity.HasIndex(x => new { x.WorkOrderId, x.LineNumber }).IsUnique();
            entity.HasIndex(x => new { x.WorkOrderId, x.Status });
            entity.HasIndex(x => x.ProductId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.PlannedQuantity).HasPrecision(19, 6);
            entity.Property(x => x.ActualQuantity).HasPrecision(19, 6);
            entity.Property(x => x.UnitCost).HasPrecision(18, 2);
            entity.Property(x => x.PlannedCost).HasPrecision(18, 2);
            entity.Property(x => x.ActualCost).HasPrecision(18, 2);
            entity.Property(x => x.MaterialActualUnitCost).HasPrecision(19, 6);
            entity.HasIndex(x => x.MaterialLedgerId).IsUnique();
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.MaterialWarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.MaterialStockLotSerialId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StockLedgerEntry>().WithMany().HasForeignKey(x => x.MaterialLedgerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<WorkOrder>().WithMany()
                .HasForeignKey(x => x.WorkOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Lead>(entity =>
        {
            entity.ToTable("Leads");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.OwnerUserId, x.Status });
            entity.HasIndex(x => x.Email);
            entity.HasIndex(x => x.Phone);
            entity.Property(x => x.EstimatedValue).HasPrecision(18, 2);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany()
                .HasForeignKey(x => x.CurrencyId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.ConvertedBusinessPartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Opportunity>().WithMany()
                .HasForeignKey(x => x.ConvertedOpportunityId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.ConvertedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Opportunity>(entity =>
        {
            entity.ToTable("Opportunities");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.LeadId).IsUnique();
            entity.HasIndex(x => new { x.OwnerUserId, x.Status, x.ExpectedCloseDate });
            entity.HasIndex(x => new { x.BusinessPartnerId, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.EstimatedValue).HasPrecision(18, 2);
            entity.HasOne<Lead>().WithMany().HasForeignKey(x => x.LeadId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.BusinessPartnerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ClosedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OpportunityActivity>(entity =>
        {
            entity.ToTable("OpportunityActivities");
            entity.HasIndex(x => new { x.OpportunityId, x.SequenceNumber }).IsUnique();
            entity.HasIndex(x => new { x.OpportunityId, x.Status, x.DueAt });
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Quotation>(entity =>
        {
            entity.ToTable("Quotations");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.CreatedBy, x.IdempotencyKey });
            entity.HasIndex(x => new { x.OpportunityId, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            ConfigureMoney(entity);
            entity.Property(x => x.ExchangeRate).HasPrecision(18, 6);
            entity.Property(x => x.HeaderDiscountAmount).HasPrecision(18, 2);
            entity.HasOne<Opportunity>().WithMany().HasForeignKey(x => x.OpportunityId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesPriceList>().WithMany().HasForeignKey(x => x.SalesPriceListId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentTerm>().WithMany().HasForeignKey(x => x.PaymentTermId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RejectedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CancelledBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.AcceptedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<QuotationLine>(entity =>
        {
            entity.ToTable("QuotationLines");
            entity.HasIndex(x => new { x.QuotationId, x.LineNumber }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            ConfigureLineMoney(entity);
            entity.Property(x => x.BaseUnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.DiscountPercent).HasPrecision(9, 4);
            entity.Property(x => x.TaxPercent).HasPrecision(9, 4);
            entity.Property(x => x.AcceptedQuantity).HasPrecision(18, 4);
            entity.HasOne<Quotation>().WithMany().HasForeignKey(x => x.QuotationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesOrder>(entity =>
        {
            entity.ToTable("SalesOrders");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => new { x.QuotationId, x.Status });
            entity.HasIndex(x => new { x.CreatedBy, x.IdempotencyKey }).IsUnique();
            entity.Property(x => x.Version).IsConcurrencyToken();
            ConfigureMoney(entity);
            entity.Property(x => x.ExchangeRate).HasPrecision(18, 6);
            entity.Property(x => x.HeaderDiscountAmount).HasPrecision(18, 2);
            entity.HasOne<Quotation>().WithMany().HasForeignKey(x => x.QuotationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesPriceList>().WithMany().HasForeignKey(x => x.SalesPriceListId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentTerm>().WithMany().HasForeignKey(x => x.PaymentTermId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ConfirmedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CancelledBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ClosedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesOrderLine>(entity =>
        {
            entity.ToTable("SalesOrderLines");
            entity.HasIndex(x => new { x.SalesOrderId, x.LineNumber }).IsUnique();
            entity.HasIndex(x => x.QuotationLineId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            ConfigureLineMoney(entity);
            entity.Property(x => x.BaseUnitPrice).HasPrecision(18, 2);
            entity.Property(x => x.DiscountPercent).HasPrecision(9, 4);
            entity.Property(x => x.TaxPercent).HasPrecision(9, 4);
            entity.Property(x => x.ReservedQuantity).HasPrecision(18, 4);
            entity.Property(x => x.DeliveredQuantity).HasPrecision(18, 4);
            entity.Property(x => x.InvoicedQuantity).HasPrecision(18, 4);
            entity.Property(x => x.CancelledQuantity).HasPrecision(18, 4);
            entity.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<QuotationLine>().WithMany().HasForeignKey(x => x.QuotationLineId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesGoodsIssue>(entity =>
        {
            entity.ToTable("SalesGoodsIssues");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.SalesOrderId, x.IssueDate });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<SalesOrder>().WithMany()
                .HasForeignKey(x => x.SalesOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.PostedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesGoodsIssueLine>(entity =>
        {
            entity.ToTable("SalesGoodsIssueLines");
            entity.HasIndex(x => new { x.SalesGoodsIssueId, x.LineNumber })
                .IsUnique();
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.HasOne<SalesGoodsIssue>().WithMany()
                .HasForeignKey(x => x.SalesGoodsIssueId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<SalesOrderLine>().WithMany()
                .HasForeignKey(x => x.SalesOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany()
                .HasForeignKey(x => x.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OrderDelivery>(entity =>
        {
            entity.ToTable("OrderDeliveries");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.CustomerId, x.Status, x.DeliveryDate });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<BusinessPartner>().WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OrderDeliveryLine>(entity =>
        {
            entity.ToTable("OrderDeliveryLines");
            entity.HasIndex(x => new { x.OrderDeliveryId, x.LineNumber })
                .IsUnique();
            entity.HasIndex(x => x.SalesOrderLineId);
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.Property(x => x.IssuedQuantity).HasPrecision(19, 6);
            entity.HasOne<OrderDelivery>().WithMany()
                .HasForeignKey(x => x.OrderDeliveryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<SalesOrderLine>().WithMany()
                .HasForeignKey(x => x.SalesOrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesOrderQuotation>(entity =>
        {
            entity.ToTable("SalesOrderQuotations");
            entity.HasIndex(x => new { x.SalesOrderId, x.QuotationId })
                .IsUnique();
            entity.HasIndex(x => x.QuotationId);
            entity.HasOne<SalesOrder>().WithMany()
                .HasForeignKey(x => x.SalesOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Quotation>().WithMany()
                .HasForeignKey(x => x.QuotationId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesOrderPurchaseRequest>(entity =>
        {
            entity.ToTable("SalesOrderPurchaseRequests");
            entity.HasIndex(x => new { x.SalesOrderId, x.PurchaseRequestId })
                .IsUnique();
            entity.HasIndex(x => x.PurchaseRequestId);
            entity.HasOne<SalesOrder>().WithMany()
                .HasForeignKey(x => x.SalesOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseRequest>().WithMany()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseRequestPurchaseOrder>(entity =>
        {
            entity.ToTable("PurchaseRequestPurchaseOrders");
            entity.HasIndex(x => new { x.PurchaseRequestId, x.PurchaseOrderId })
                .IsUnique();
            entity.HasIndex(x => x.PurchaseOrderId);
            entity.HasOne<PurchaseRequest>().WithMany()
                .HasForeignKey(x => x.PurchaseRequestId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseOrderReceipt>(entity =>
        {
            entity.ToTable("PurchaseOrderReceipts");
            entity.HasIndex(x => new { x.PurchaseOrderId, x.PurchaseReceiptId })
                .IsUnique();
            entity.HasIndex(x => x.PurchaseReceiptId);
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PurchaseReceipt>().WithMany()
                .HasForeignKey(x => x.PurchaseReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseOrderPayment>(entity =>
        {
            entity.ToTable("PurchaseOrderPayments");
            entity.HasIndex(x => new { x.PurchaseOrderId, x.PaymentId })
                .IsUnique();
            entity.HasIndex(x => x.PaymentId);
            entity.Property(x => x.AllocatedAmount).HasPrecision(19, 4);
            entity.HasOne<PurchaseOrder>().WithMany()
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesOrderDelivery>(entity =>
        {
            entity.ToTable("SalesOrderDeliveries");
            entity.HasIndex(x => new { x.SalesOrderId, x.OrderDeliveryId })
                .IsUnique();
            entity.HasIndex(x => x.OrderDeliveryId);
            entity.HasOne<SalesOrder>().WithMany()
                .HasForeignKey(x => x.SalesOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<OrderDelivery>().WithMany()
                .HasForeignKey(x => x.OrderDeliveryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OrderDeliveryGoodsIssue>(entity =>
        {
            entity.ToTable("OrderDeliveryGoodsIssues");
            entity.HasIndex(x => new { x.OrderDeliveryId, x.SalesGoodsIssueId })
                .IsUnique();
            entity.HasIndex(x => x.SalesGoodsIssueId);
            entity.HasOne<OrderDelivery>().WithMany()
                .HasForeignKey(x => x.OrderDeliveryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<SalesGoodsIssue>().WithMany()
                .HasForeignKey(x => x.SalesGoodsIssueId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesOrderPayment>(entity =>
        {
            entity.ToTable("SalesOrderPayments");
            entity.HasIndex(x => new { x.SalesOrderId, x.PaymentId })
                .IsUnique();
            entity.HasIndex(x => x.PaymentId);
            entity.Property(x => x.AllocatedAmount).HasPrecision(19, 4);
            entity.HasOne<SalesOrder>().WithMany()
                .HasForeignKey(x => x.SalesOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Payment>().WithMany()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.LinkedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesInvoice>(entity =>
        {
            entity.ToTable("SalesInvoices");
            entity.HasIndex(x => x.Number).IsUnique();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => new { x.CustomerId, x.Status, x.InvoiceDate });
            entity.HasIndex(x => new { x.BranchId, x.Status });
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.Property(x => x.ExchangeRateSnapshot).HasPrecision(28, 12);
            entity.Property(x => x.SubtotalAmount).HasPrecision(18, 2);
            entity.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            entity.Property(x => x.TaxAmount).HasPrecision(18, 2);
            entity.Property(x => x.FreightAmount).HasPrecision(18, 2);
            entity.Property(x => x.TotalAmount).HasPrecision(18, 2);
            entity.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PaymentTerm>().WithMany().HasForeignKey(x => x.PaymentTermId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OpenItem>().WithMany().HasForeignKey(x => x.OpenItemId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PostedBy).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CancelledBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SalesInvoiceLine>(entity =>
        {
            entity.HasOne<StockLotSerial>().WithMany().HasForeignKey(x => x.StockLotSerialId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable("SalesInvoiceLines");
            entity.HasIndex(x => new { x.SalesInvoiceId, x.LineNumber }).IsUnique();
            entity.HasIndex(x => x.SalesOrderId);
            entity.HasIndex(x => x.SalesOrderLineId);
            entity.HasIndex(x => x.ProductId);
            entity.HasIndex(x => x.WarehouseId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            ConfigureLineMoney(entity);
            entity.Property(x => x.DiscountPercent).HasPrecision(9, 4);
            entity.Property(x => x.TaxPercent).HasPrecision(9, 4);
            entity.HasOne<SalesInvoice>().WithMany().HasForeignKey(x => x.SalesInvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesOrder>().WithMany().HasForeignKey(x => x.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SalesOrderLine>().WithMany().HasForeignKey(x => x.SalesOrderLineId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ApiClient>(entity =>
        {
            entity.ToTable("ApiClients");
            entity.HasIndex(x => x.ClientId).IsUnique();
            entity.HasIndex(x => new { x.Status, x.ValidUntil });
            entity.HasIndex(x => x.RoleId);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationRole>().WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.RevokedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<IdempotencyKey>(entity =>
        {
            entity.ToTable("IdempotencyKeys");
            entity.HasIndex(x => new { x.OwnerType, x.OwnerId, x.Key })
                .IsUnique();
            entity.HasIndex(x => new { x.Status, x.ExpiresAt });
            entity.HasIndex(x => new { x.Resource, x.EntityId });
            entity.Property(x => x.Version).IsConcurrencyToken();
        });
        builder.Entity<WebhookSubscription>(entity =>
        {
            entity.ToTable("WebhookSubscriptions");
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => new { x.ApiClientId, x.Status });
            entity.Property(x => x.SigningSecretEncrypted)
                .HasMaxLength(512);
            entity.Property(x => x.Version).IsConcurrencyToken();
            entity.HasOne<ApiClient>().WithMany()
                .HasForeignKey(x => x.ApiClientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages");
            entity.HasOne<OutboxMessage>().WithMany().HasForeignKey(x => x.SupersededById).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SupersededByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.EventId).IsUnique();
            entity.HasIndex(x => new { x.Status, x.AvailableAt });
            entity.HasIndex(x => new
            {
                x.AggregateResource,
                x.AggregateId,
                x.OccurredAt
            });
        });
        builder.Entity<DemoWebhookReceipt>(entity =>
        {
            entity.ToTable("DemoWebhookReceipts");
            entity.HasIndex(x => new { x.WebhookSubscriptionId, x.OutboxMessageId }).IsUnique();
            entity.HasOne<WebhookSubscription>().WithMany().HasForeignKey(x => x.WebhookSubscriptionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OutboxMessage>().WithMany().HasForeignKey(x => x.OutboxMessageId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<WebhookDelivery>(entity =>
        {
            entity.ToTable("WebhookDeliveries");
            entity.HasIndex(x => new
            {
                x.WebhookSubscriptionId,
                x.OutboxMessageId,
                x.AttemptNumber
            }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.NextRetryAt });
            entity.HasOne<WebhookSubscription>().WithMany()
                .HasForeignKey(x => x.WebhookSubscriptionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OutboxMessage>().WithMany()
                .HasForeignKey(x => x.OutboxMessageId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<IntegrationLog>(entity =>
        {
            entity.ToTable("IntegrationLogs");
            entity.HasIndex(x => new { x.ApiClientId, x.CreatedAt });
            entity.HasIndex(x => x.CorrelationId);
            entity.HasIndex(x => new { x.Resource, x.Action, x.CreatedAt });
            entity.HasIndex(x => new { x.ResponseStatusCode, x.CreatedAt });
            entity.HasOne<ApiClient>().WithMany()
                .HasForeignKey(x => x.ApiClientId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        ConfigureCustomData<ApplicationRole>(builder);
        ConfigureCustomData<ApplicationUser>(builder);
        ConfigureCustomData<Company>(builder);
        ConfigureCustomData<SystemSetting>(builder);
        ConfigureCustomData<Branch>(builder);
        ConfigureCustomData<Warehouse>(builder);
        ConfigureCustomData<Department>(builder);
        ConfigureCustomData<Position>(builder);
        ConfigureCustomData<BusinessPartner>(builder);
        ConfigureCustomData<BusinessPartnerGroup>(builder);
        ConfigureCustomData<HolidayCalendarEvent>(builder);
        ConfigureCustomData<Bank>(builder);
        ConfigureCustomData<PartnerBankAccount>(builder);
        ConfigureCustomData<PaymentTerm>(builder);
        ConfigureCustomData<TaxCode>(builder);
        ConfigureCustomData<PaymentMethod>(builder);
        ConfigureCustomData<OpenItem>(builder);
        ConfigureCustomData<Payment>(builder);
        ConfigureCustomData<PurchaseRequest>(builder);
        ConfigureCustomData<PurchaseOrder>(builder);
        ConfigureCustomData<PurchaseReceipt>(builder);
        ConfigureCustomData<SupplierInvoice>(builder);
        ConfigureCustomData<ReportDefinition>(builder);
        ConfigureCustomData<Dashboard>(builder);
        ConfigureCustomData<Product>(builder);
        ConfigureCustomData<Currency>(builder);
        ConfigureCustomData<SalesPriceList>(builder);
        ConfigureCustomData<PurchasePriceList>(builder);
        ConfigureCustomData<StockBalance>(builder);
        ConfigureCustomData<Opportunity>(builder);
        ConfigureCustomData<Quotation>(builder);
        ConfigureCustomData<SalesOrder>(builder);
        ConfigureCustomData<SalesInvoice>(builder);
        ConfigureCustomData<WorkTask>(builder);
        ConfigureCustomData<WorkflowDefinition>(builder);
        ConfigureTransactionOwnership(builder);
        // Compose scope with finalized entity filters, including retained allocation history.
        ConfigureUserAccessLists(builder);
        ConfigureRecordFilters(builder);
        ConfigureBusinessPartnerAccessFilters(builder);
        ConfigureTransactionWorkspaceFilters(builder);
    }

    private static void ConfigureCustomData<T>(ModelBuilder builder)
        where T : class =>
        builder.Entity<T>()
            .Property<string>("CustomData")
            .HasDefaultValue("{}");

    private static void ConfigureMoney<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> entity)
        where T : class
    {
        entity.Property<decimal>("Subtotal").HasPrecision(18, 2);
        entity.Property<decimal>("TaxAmount").HasPrecision(18, 2);
        entity.Property<decimal>("GrandTotal").HasPrecision(18, 2);
    }

    private static void ConfigureLineMoney<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> entity)
        where T : class
    {
        entity.Property<decimal>("Quantity").HasPrecision(18, 4);
        entity.Property<decimal>("UnitPrice").HasPrecision(18, 2);
        entity.Property<decimal>("DiscountAmount").HasPrecision(18, 2);
        entity.Property<decimal>("TaxAmount").HasPrecision(18, 2);
        entity.Property<decimal>("LineTotal").HasPrecision(18, 2);
    }

    private static bool IsJsonObject(string? json) =>
        IsJsonKind(json, JsonValueKind.Object);

    private static bool IsJsonArray(string? json) =>
        IsJsonKind(json, JsonValueKind.Array);

    private static bool IsJsonKind(string? json, JsonValueKind expectedKind)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == expectedKind;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        var autoDetect = ChangeTracker.AutoDetectChangesEnabled;
        try
        {
            ChangeTracker.DetectChanges();
            // Entries<T>() otherwise scans every tracked entity again at each domain
            // validation below. Detect explicitly at the unit-of-work boundaries.
            ChangeTracker.AutoDetectChangesEnabled = false;
            return await SaveValidatedChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        finally { ChangeTracker.AutoDetectChangesEnabled = autoDetect; }
    }

    private async Task<int> SaveValidatedChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        ValidateBusinessPartnerAccess();

        await ValidateDistributionMutationsAsync(cancellationToken);

        await new SOPDB.Finance.OperationalPostingProcessor(this).ApplyAsync(cancellationToken);
        ChangeTracker.DetectChanges();
        await new SOPDB.Finance.FxValuationPostingProcessor(this).ApplyAsync(cancellationToken);
        ChangeTracker.DetectChanges();
        await new SOPDB.Finance.BudgetPostingProcessor(this).ApplyAsync(cancellationToken);
        ChangeTracker.DetectChanges();
        await AssignTransactionOwnershipAsync(cancellationToken);
        ChangeTracker.DetectChanges();

        await ValidateSaveAppendOnlyAsync(cancellationToken);
        ValidateInventoryReservationMutations();
        await ValidateSaveTaxesAsync(cancellationToken);
        await ValidateSaveFiscalAsync(cancellationToken);
        await ValidateSavePaymentsAsync(cancellationToken);
        await ValidatePaymentWithholdingsAsync(cancellationToken);
        await ValidateJournalSchedulesAsync(cancellationToken);
        await ValidateBudgetsAsync(cancellationToken);
        await ValidateFxValuationsAsync(cancellationToken);
        await ValidateSavePurchasingAsync(cancellationToken);
        await ValidateSupplierQualificationsAsync(cancellationToken);
        ValidatePurchaseRfqs();
        await ValidateSaveServiceAsync(cancellationToken);
        await ValidateSaveCrmAsync(cancellationToken);
        await ValidateSaveSalesAsync(cancellationToken);
        await ValidateSaveReportingAsync(cancellationToken);
        await ValidateSaveReferencesAsync(cancellationToken);
        await ValidateSaveAccountsAsync(cancellationToken);
        await ValidateSaveJournalsAsync(cancellationToken);
        await ValidateSavePartnerReferencesAsync(cancellationToken);
        await ValidateSavePublishedConfigurationAsync(cancellationToken);

        await CaptureDomainIntegrationEventsAsync(cancellationToken);

        ChangeTracker.DetectChanges();
        var pendingAudit = ChangeTracker.Entries<AuditLog>()
            .Where(x => x.State == EntityState.Added)
            .Select(x => x.Entity)
            .ToList();
        if (pendingAudit.Count == 0)
        {
            return await base.SaveChangesAsync(
                acceptAllChangesOnSuccess, cancellationToken);
        }

        if (Database.IsRelational())
            return await SaveAuditedRelationalAsync(pendingAudit, acceptAllChangesOnSuccess, cancellationToken);

        await AuditHashLock.WaitAsync(cancellationToken);
        try
        {
            var previousHash = await AuditLogs.AsNoTracking()
                .OrderByDescending(x => x.Id)
                .Select(x => x.EventHash)
                .FirstOrDefaultAsync(cancellationToken);
            foreach (var audit in pendingAudit)
            {
                audit.PreviousHash = string.IsNullOrWhiteSpace(previousHash)
                    ? null
                    : previousHash;
                audit.EventHash = CalculateAuditHash(audit);
                previousHash = audit.EventHash;
            }

            return await base.SaveChangesAsync(
                acceptAllChangesOnSuccess, cancellationToken);
        }
        finally
        {
            AuditHashLock.Release();
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        SaveChangesAsync(acceptAllChangesOnSuccess)
            .GetAwaiter()
            .GetResult();

    private static string CalculateAuditHash(AuditLog audit)
    {
        var canonical = string.Join(
            '\u001f',
            audit.PreviousHash ?? string.Empty,
            audit.ActorUserId?.ToString() ?? string.Empty,
            audit.ActorName,
            audit.Action,
            audit.Resource,
            audit.EntityId ?? string.Empty,
            audit.Summary,
            audit.BeforeJson ?? string.Empty,
            audit.AfterJson ?? string.Empty,
            audit.CorrelationId,
            audit.CreatedAt.ToUniversalTime().ToString("O"));
        return Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private async Task ValidateSalesPriceListVersionMutationAsync(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<
            SalesPriceListVersion> entry,
        CancellationToken cancellationToken)
    {
        var originalStatus = entry.OriginalValues.GetValue<string>(
            nameof(SalesPriceListVersion.Status));
        if (originalStatus == PriceListVersionStatuses.Draft)
        {
            if (entry.State == EntityState.Deleted)
            {
                return;
            }
            if (entry.Entity.Status == PriceListVersionStatuses.Draft)
            {
                return;
            }
            var allowedPublish =
                entry.Entity.Status == PriceListVersionStatuses.Published &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .All(x => x.Metadata.Name is
                        nameof(SalesPriceListVersion.Status) or
                        nameof(SalesPriceListVersion.PublishedAt) or
                        nameof(SalesPriceListVersion.PublishedBy) or
                        nameof(SalesPriceListVersion.Version));
            if (allowedPublish)
            {
                return;
            }
        }
        else if (originalStatus == PriceListVersionStatuses.Published)
        {
            var replacementExists = ChangeTracker
                .Entries<SalesPriceListVersion>()
                .Any(candidate =>
                    candidate.Entity.Id != entry.Entity.Id &&
                    candidate.Entity.SupersedesVersionId == entry.Entity.Id &&
                    candidate.Entity.SalesPriceListId ==
                        entry.Entity.SalesPriceListId &&
                    candidate.Entity.Status ==
                        PriceListVersionStatuses.Published &&
                    candidate.State is
                        EntityState.Added or EntityState.Modified);
            var allowedSupersession =
                entry.State == EntityState.Modified &&
                entry.Entity.Status ==
                    PriceListVersionStatuses.Superseded &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .All(x => x.Metadata.Name is
                        nameof(SalesPriceListVersion.Status) or
                        nameof(SalesPriceListVersion.Version)) &&
                replacementExists;
            if (allowedSupersession)
            {
                return;
            }
        }

        await Task.CompletedTask;
        throw new InvalidOperationException(
            "Sales Price List Published/Superseded immutable; " +
            "koreksi harus memakai Draft version baru.");
    }

    private async Task ValidateBusinessPartnerGroupAsync(
        BusinessPartnerGroup group,
        CancellationToken cancellationToken)
    {
        if (!BusinessPartnerGroupKinds.IsValid(group.GroupKind))
        {
            throw new InvalidOperationException(
                "Jenis Business Partner Group tidak valid.");
        }

        if (group.GroupKind == BusinessPartnerGroupKinds.Customer)
        {
            if (!group.SalesPriceListId.HasValue ||
                group.PurchasePriceListId.HasValue)
            {
                throw new InvalidOperationException(
                    "Customer Group wajib memiliki Sales Price List dan tidak boleh memiliki Purchase Price List.");
            }
            if (!await IsActiveSalesPriceListAsync(
                    group.SalesPriceListId.Value,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "Sales Price List Customer Group harus aktif.");
            }
            await EnsurePaymentTermSupportsAsync(
                group.PaymentTermId,
                PriceListKinds.Sales,
                cancellationToken);
        }
        else
        {
            if (!group.PurchasePriceListId.HasValue ||
                group.SalesPriceListId.HasValue)
            {
                throw new InvalidOperationException(
                    "Supplier Group wajib memiliki Purchase Price List dan tidak boleh memiliki Sales Price List.");
            }
            if (!await IsActivePurchasePriceListAsync(
                    group.PurchasePriceListId.Value,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "Purchase Price List Supplier Group harus aktif.");
            }
            await EnsurePaymentTermSupportsAsync(
                group.PaymentTermId,
                PriceListKinds.Purchase,
                cancellationToken);
        }
    }

    private async Task ValidateBusinessPartnerGroupAssignmentAsync(
        BusinessPartner partner,
        CancellationToken cancellationToken)
    {
        if (partner.PartnerType is not ("Customer" or "Both") &&
            partner.CustomerGroupId.HasValue)
        {
            throw new InvalidOperationException(
                "Partner bukan customer sehingga Customer Group harus kosong.");
        }
        if (partner.PartnerType is not ("Supplier" or "Both") &&
            partner.SupplierGroupId.HasValue)
        {
            throw new InvalidOperationException(
                "Partner bukan supplier sehingga Supplier Group harus kosong.");
        }
        if (partner.CustomerGroupId.HasValue &&
            await BusinessPartnerGroupKindAsync(
                partner.CustomerGroupId.Value,
                cancellationToken) != BusinessPartnerGroupKinds.Customer)
        {
            throw new InvalidOperationException(
                "Customer Group assignment harus memakai group customer aktif.");
        }
        if (partner.SupplierGroupId.HasValue &&
            await BusinessPartnerGroupKindAsync(
                partner.SupplierGroupId.Value,
                cancellationToken) != BusinessPartnerGroupKinds.Supplier)
        {
            throw new InvalidOperationException(
                "Supplier Group assignment harus memakai group supplier aktif.");
        }
    }

    private async Task<string?> BusinessPartnerGroupKindAsync(
        Guid groupId,
        CancellationToken cancellationToken)
    {
        var tracked = ChangeTracker.Entries<BusinessPartnerGroup>()
            .Where(x => x.State != EntityState.Deleted &&
                        x.Entity.Id == groupId &&
                        x.Entity.IsActive &&
                        !x.Entity.IsDeleted)
            .Select(x => x.Entity.GroupKind)
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(tracked))
        {
            return tracked;
        }

        return await BusinessPartnerGroups.AsNoTracking()
            .Where(x =>
                x.Id == groupId &&
                x.IsActive &&
                !x.IsDeleted)
            .Select(x => x.GroupKind)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<bool> IsActiveSalesPriceListAsync(
        Guid priceListId,
        CancellationToken cancellationToken)
    {
        if (ChangeTracker.Entries<SalesPriceList>().Any(x =>
                x.State != EntityState.Deleted &&
                x.Entity.Id == priceListId &&
                x.Entity.IsActive &&
                !x.Entity.IsDeleted))
        {
            return true;
        }
        return await SalesPriceLists.AsNoTracking().AnyAsync(
            x => x.Id == priceListId &&
                 x.IsActive &&
                 !x.IsDeleted,
            cancellationToken);
    }

    private async Task<bool> IsActivePurchasePriceListAsync(
        Guid priceListId,
        CancellationToken cancellationToken)
    {
        if (ChangeTracker.Entries<PurchasePriceList>().Any(x =>
                x.State != EntityState.Deleted &&
                x.Entity.Id == priceListId &&
                x.Entity.IsActive &&
                !x.Entity.IsDeleted))
        {
            return true;
        }
        return await PurchasePriceLists.AsNoTracking().AnyAsync(
            x => x.Id == priceListId &&
                 x.IsActive &&
                 !x.IsDeleted,
            cancellationToken);
    }

    private async Task EnsurePaymentTermSupportsAsync(
        Guid? paymentTermId,
        string documentKind,
        CancellationToken cancellationToken)
    {
        if (!paymentTermId.HasValue)
        {
            return;
        }
        var tracked = ChangeTracker.Entries<PaymentTerm>()
            .Where(x => x.State != EntityState.Deleted &&
                        x.Entity.Id == paymentTermId.Value &&
                        x.Entity.IsActive &&
                        !x.Entity.IsDeleted)
            .Select(x => x.Entity.AppliesTo)
            .FirstOrDefault();
        var appliesTo = tracked ?? await PaymentTerms.AsNoTracking()
            .Where(x =>
                x.Id == paymentTermId.Value &&
                x.IsActive &&
                !x.IsDeleted)
            .Select(x => x.AppliesTo)
            .FirstOrDefaultAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(appliesTo) ||
            !PaymentTermAppliesTo.Supports(appliesTo, documentKind))
        {
            throw new InvalidOperationException(
                "Payment Term Business Partner Group harus aktif dan cocok dengan jenis group.");
        }
    }

    private async Task ValidateHolidayCalendarEventAsync(
        HolidayCalendarEvent item,
        CancellationToken cancellationToken)
    {
        if (!HolidayCalendarEventTypes.All.Contains(item.HolidayType))
        {
            throw new InvalidOperationException(
                "Tipe Holiday Calendar tidak valid.");
        }
        if (string.IsNullOrWhiteSpace(item.Code) ||
            string.IsNullOrWhiteSpace(item.Name))
        {
            throw new InvalidOperationException(
                "Kode dan nama Holiday Calendar wajib diisi.");
        }
        var company = ChangeTracker.Entries<Company>()
            .Where(x => x.State != EntityState.Deleted)
            .Select(x => x.Entity)
            .SingleOrDefault(x => x.Id == item.CompanyId) ??
            await Companies.AsNoTracking().SingleOrDefaultAsync(
                x => x.Id == item.CompanyId,
                cancellationToken);
        if (company is null || company.IsDeleted)
        {
            throw new InvalidOperationException(
                "Holiday Calendar wajib menunjuk Company aktif.");
        }
        if (item.BranchId.HasValue)
        {
            var branch = ChangeTracker.Entries<Branch>()
                .Where(x => x.State != EntityState.Deleted)
                .Select(x => x.Entity)
                .SingleOrDefault(x => x.Id == item.BranchId.Value) ??
                await Branches.AsNoTracking().SingleOrDefaultAsync(
                    x => x.Id == item.BranchId.Value,
                    cancellationToken);
            if (branch is null ||
                !branch.IsActive ||
                branch.CompanyId != item.CompanyId)
            {
                throw new InvalidOperationException(
                    "Branch Holiday Calendar wajib aktif dan berada di Company yang sama.");
            }
        }
        if (item.BranchId.HasValue &&
            item.HolidayType == HolidayCalendarEventTypes.CompanyHoliday)
        {
            throw new InvalidOperationException(
                "Company Holiday tidak boleh memakai Branch.");
        }
        if (!item.BranchId.HasValue &&
            item.HolidayType == HolidayCalendarEventTypes.BranchHoliday)
        {
            throw new InvalidOperationException(
                "Branch Holiday wajib memilih Branch.");
        }

        var trackedDuplicate = ChangeTracker
            .Entries<HolidayCalendarEvent>()
            .Where(x => x.State != EntityState.Deleted &&
                        x.Entity.Id != item.Id &&
                        !x.Entity.IsDeleted)
            .Select(x => x.Entity)
            .Any(x =>
                x.CompanyId == item.CompanyId &&
                x.BranchId == item.BranchId &&
                x.HolidayDate == item.HolidayDate);
        if (trackedDuplicate ||
            await HolidayCalendarEvents.AsNoTracking().AnyAsync(
                x => x.Id != item.Id &&
                     !x.IsDeleted &&
                     x.CompanyId == item.CompanyId &&
                     x.BranchId == item.BranchId &&
                     x.HolidayDate == item.HolidayDate,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Tanggal Holiday Calendar pada scope Company/Branch sudah ada.");
        }
    }

    private async Task ValidatePurchasePriceListVersionMutationAsync(
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<
            PurchasePriceListVersion> entry,
        CancellationToken cancellationToken)
    {
        var originalStatus = entry.OriginalValues.GetValue<string>(
            nameof(PurchasePriceListVersion.Status));
        if (originalStatus == PriceListVersionStatuses.Draft)
        {
            if (entry.State == EntityState.Deleted)
            {
                return;
            }
            if (entry.Entity.Status == PriceListVersionStatuses.Draft)
            {
                return;
            }
            var allowedPublish =
                entry.Entity.Status == PriceListVersionStatuses.Published &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .All(x => x.Metadata.Name is
                        nameof(PurchasePriceListVersion.Status) or
                        nameof(PurchasePriceListVersion.PublishedAt) or
                        nameof(PurchasePriceListVersion.PublishedBy) or
                        nameof(PurchasePriceListVersion.Version));
            if (allowedPublish)
            {
                return;
            }
        }
        else if (originalStatus == PriceListVersionStatuses.Published)
        {
            var replacementExists = ChangeTracker
                .Entries<PurchasePriceListVersion>()
                .Any(candidate =>
                    candidate.Entity.Id != entry.Entity.Id &&
                    candidate.Entity.SupersedesVersionId == entry.Entity.Id &&
                    candidate.Entity.PurchasePriceListId ==
                        entry.Entity.PurchasePriceListId &&
                    candidate.Entity.Status ==
                        PriceListVersionStatuses.Published &&
                    candidate.State is
                        EntityState.Added or EntityState.Modified);
            var allowedSupersession =
                entry.State == EntityState.Modified &&
                entry.Entity.Status ==
                    PriceListVersionStatuses.Superseded &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .All(x => x.Metadata.Name is
                        nameof(PurchasePriceListVersion.Status) or
                        nameof(PurchasePriceListVersion.Version)) &&
                replacementExists;
            if (allowedSupersession)
            {
                return;
            }
        }

        await Task.CompletedTask;
        throw new InvalidOperationException(
            "Purchase Price List Published/Superseded immutable; " +
            "koreksi harus memakai Draft version baru.");
    }

    private async Task<string?> SalesPriceListVersionStatusAsync(
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var tracked = ChangeTracker.Entries<SalesPriceListVersion>()
            .FirstOrDefault(x => x.Entity.Id == versionId);
        return tracked?.Entity.Status ??
            await SalesPriceListVersions.AsNoTracking()
                .Where(x => x.Id == versionId)
                .Select(x => x.Status)
                .SingleOrDefaultAsync(cancellationToken);
    }

    private async Task<string?> PurchasePriceListVersionStatusAsync(
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var tracked = ChangeTracker.Entries<PurchasePriceListVersion>()
            .FirstOrDefault(x => x.Entity.Id == versionId);
        return tracked?.Entity.Status ??
            await PurchasePriceListVersions.AsNoTracking()
                .Where(x => x.Id == versionId)
                .Select(x => x.Status)
                .SingleOrDefaultAsync(cancellationToken);
    }
}
