using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Realtime;
using SOPAPPLICATION.Attachments;
using SOPAPPLICATION.Communication;
using SOPAPPLICATION.Security;
using SOPAPPLICATION.Settings;
using SOPDB.Attachments;
using SOPDB.Communication;
using SOPDB.Health;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Setup;
using SOPDB.Settings;
using SOPDB.Workflow;
using SOPAPPLICATION.Workflow;
using SOPAPPLICATION.Core;
using SOPAPPLICATION.Configuration;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Reporting;
using SOPAPPLICATION.Crm;
using SOPAPPLICATION.Sales;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Inventory;
using SOPAPPLICATION.Service;
using SOPDB.Configuration;
using SOPDB.Crm;
using SOPDB.Integration;
using SOPDB.MasterData;
using SOPDB.Inventory;
using SOPDB.Finance;
using SOPDB.Purchasing;
using SOPDB.Reporting;
using SOPDB.Sales;
using SOPDB.Service;
using SOPMODEL.Entities;

namespace SOPDB;

public static class DependencyInjection
{
    public static IServiceCollection AddSopDatabase(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"]?.Trim();
        if (string.IsNullOrWhiteSpace(provider))
        {
            provider = DatabaseProviders.PostgreSql;
        }

        services.AddDbContext<ApplicationDbContext>(options =>
        {
            if (provider.Equals(DatabaseProviders.PostgreSql, StringComparison.OrdinalIgnoreCase))
            {
                options.UseNpgsql(GetRequiredConnectionString(configuration, provider));
                return;
            }

            if (provider.Equals(DatabaseProviders.MySql, StringComparison.OrdinalIgnoreCase))
            {
                var mariaDbVersionText = configuration["Database:MariaDbServerVersion"];
                var versionText = mariaDbVersionText
                    ?? configuration["Database:MySqlServerVersion"]
                    ?? "8.0.36";
                if (!Version.TryParse(versionText, out var version))
                {
                    throw new InvalidOperationException(
                        $"Database server version '{versionText}' tidak valid.");
                }

                ServerVersion serverVersion = mariaDbVersionText is not null
                    ? new MariaDbServerVersion(version)
                    : new MySqlServerVersion(version);

                options.UseMySql(
                    GetRequiredConnectionString(configuration, provider),
                    serverVersion);
                return;
            }

            if (provider.Equals(DatabaseProviders.InMemory, StringComparison.OrdinalIgnoreCase))
            {
                options.UseInMemoryDatabase(
                    configuration["Database:InMemoryName"] ?? "SOP-Development");
                return;
            }

            throw new InvalidOperationException(
                $"Database provider '{provider}' tidak didukung. Gunakan PostgreSQL, MySQL, atau InMemory.");
        });

        services
            .AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddScoped<ErpCookieAuthenticationEvents>();
        services.Configure<GoogleSsoOptions>(
            configuration.GetSection(GoogleSsoOptions.SectionName));
        services.AddScoped<IPermissionChecker, PermissionChecker>();
        services.AddScoped<IFieldAccessService, FieldAccessService>();
        services.Configure<SecretSettingOptions>(
            configuration.GetSection(SecretSettingOptions.SectionName));
        services.AddScoped<ISecretSettingService, SecretSettingService>();
        services.AddScoped<IWorkTaskService, WorkTaskService>();
        services.AddScoped<ITaskReferenceResolver, TaskReferenceResolver>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IWorkflowConfigurationService, WorkflowConfigurationService>();
        services.AddAtomicDomain<IWorkflowRuntimeService, WorkflowRuntimeService>();
        services.AddScoped<DocumentWorkflowBridge>();
        services.AddAtomicDomain<IWorkflowMaintenanceService, WorkflowMaintenanceService>();
        services.AddHostedService<WorkflowMaintenanceWorker>();
        services.AddScoped<IPositionService, PositionService>();
        services.AddScoped<ICustomFieldConfigurationService, CustomFieldConfigurationService>();
        services.AddScoped<CustomFieldRuntimeService>();
        services.AddScoped<ICustomFieldRuntimeService>(
            provider => provider.GetRequiredService<CustomFieldRuntimeService>());
        services.AddScoped<ICustomFieldIndexMaintenanceService, CustomFieldIndexMaintenanceService>();
        services.AddHostedService<CustomFieldIndexWorker>();
        services.AddScoped<FormLayoutValidator>();
        services.AddScoped<IFormConfigurationService, FormConfigurationService>();
        services.AddScoped<IFormRuntimeService, FormRuntimeService>();
        services.AddScoped<RuntimeFormFields>();
        services.AddScoped<BusinessPartnerBrowseService>();
        services.AddScoped<ICurrencyService, CurrencyService>();
        services.AddScoped<IExchangeRateService, ExchangeRateService>();
        services.AddScoped<IPriceListService, PriceListService>();
        services.AddScoped<IBusinessPartnerGroupService, BusinessPartnerGroupService>();
        services.AddScoped<IHolidayCalendarService, HolidayCalendarService>();
        services.AddScoped<IPartnerBankAccountProtector, PartnerBankAccountProtector>();
        services.AddScoped<IBankingService, BankingService>();
        services.AddScoped<IPaymentTermService, PaymentTermService>();
        services.AddScoped<ITaxCodeService, TaxCodeService>();
        services.AddScoped<ITaxCalculationService, TaxCalculationService>();
        services.AddScoped<IFiscalCalendarService, FiscalCalendarService>();
        services.AddScoped<IFinanceAccountService, FinanceAccountService>();
        services.AddAtomicDomain<IGeneralJournalService, GeneralJournalService>();
        services.AddAtomicDomain<IJournalScheduleService, JournalScheduleService>();
        services.AddAtomicDomain<IBudgetService, BudgetService>();
        services.AddAtomicDomain<IFxValuationService, FxValuationService>();
        services.AddAtomicDomain<IPaymentService, PaymentService>();
        services.AddAtomicDomain<IPaymentOperationsService, PaymentService>();
        services.AddAtomicDomain<IPaymentWithholdingService, PaymentWithholdingService>();
        services.AddAtomicDomain<ITradeReturnService, TradeReturnService>();
        services.AddAtomicDomain<IPartnerAdvanceService, PartnerAdvanceService>();
        services.AddScoped<SOPDB.Reporting.OperationalReports>();
        services.AddAtomicDomain<IPurchasingService, PurchasingService>();
        services.AddAtomicDomain<ISupplierRefundService, SupplierRefundService>();
        services.AddAtomicDomain<ISupplierQualificationService, SupplierQualificationService>();
        services.AddScoped<SupplierQualificationDemoPreparation>();
        services.AddScoped<PurchaseRfqDemoPreparation>();
        services.AddAtomicDomain<IPurchaseRfqService, PurchaseRfqService>();
        services.AddScoped<SupplierEligibilityService>();
        services.AddAtomicDomain<IReportingService, ReportingService>();
        services.AddScoped<IReportDashboardService, ReportDashboardService>();
        services.AddScoped<FinancialReports>();
        services.AddScoped<FinancialReportExports>();
        services.AddScoped<SOPDB.Inventory.InventoryValuationService>();
        services.AddScoped<IInventoryReconciliationService, InventoryReconciliationService>();
        services.AddScoped<InventoryTransferDemoService>();
        services.AddScoped<InventoryCountGuidanceService>();
        services.AddScoped<StockUnitSwapGuidanceService>();
        services.AddHostedService<ReportExportWorker>();
        services.AddScoped<ReportScheduleExecutionContext>();
        services.AddScoped<ReportScheduleAdministration>();
        services.AddSingleton<ReportScheduleWorker>();
        services.AddHostedService(provider => provider.GetRequiredService<ReportScheduleWorker>());
        services.AddAtomicDomain<IServiceCaseService, ServiceCaseService>();
        services.AddAtomicDomain<IWorkOrderService, WorkOrderService>();
        services.AddAtomicDomain<IServiceAssignmentService, ServiceAssignmentService>();
        services.AddAtomicDomain<IWorkOrderLineItemService, WorkOrderLineItemService>();
        services.AddAtomicDomain<ILeadService, LeadService>();
        services.AddAtomicDomain<IOpportunityService, OpportunityService>();
        services.AddAtomicDomain<IQuotationService, QuotationService>();
        services.AddAtomicDomain<ISalesOrderService, SalesOrderService>();
        services.AddAtomicDomain<ISalesInvoiceService, SalesInvoiceService>();
        services.AddAtomicDomain<IDocumentFlowService, DocumentFlowService>();
        services.AddAtomicDomain<SOPAPPLICATION.Core.IStandaloneTransactionService, StandaloneTransactionService>();
        services.AddScoped<SOPAPPLICATION.Printing.IDocumentPrintService, SOPDB.Printing.DocumentPrintService>();
        services.AddAtomicDomain<IInventoryPostingService, InventoryPostingService>();
        services.AddAtomicDomain<IInventoryReservationService, InventoryReservationService>();
        services.AddHostedService<InventoryReservationMaintenanceWorker>();
        services.AddAtomicDomain<SOPAPPLICATION.Inventory.IStockUnitOperationsService, SOPDB.Inventory.StockUnitOperationsService>();
        services.AddAtomicDomain<SOPAPPLICATION.Inventory.IStockUnitSwapService, SOPDB.Inventory.StockUnitSwapService>();
        services.AddAtomicDomain<IOperationalMasterService, OperationalMasterService>();
        services.AddAtomicDomain<IDistributionMasterService, DistributionMasterService>();
        services.Configure<WebhookDeliveryOptions>(
            configuration.GetSection(WebhookDeliveryOptions.SectionName));
        services.Configure<IntegrationRetentionOptions>(
            configuration.GetSection(IntegrationRetentionOptions.SectionName));
        services.Configure<LocalDemoWebhookOptions>(configuration.GetSection(LocalDemoWebhookOptions.SectionName));
        services.AddTransient<LocalDemoWebhookHandler>();
        services.AddHttpClient(WebhookDeliveryProcessor.HttpClientName).AddHttpMessageHandler<LocalDemoWebhookHandler>();
        services.AddScoped<IWebhookSecretProtector, WebhookSecretProtector>();
        services.AddScoped<WebhookDeliveryProcessor>();
        services.AddScoped<DemoIntegrationPreparationService>();
        services.AddHostedService<WebhookDeliveryWorker>();
        services.AddScoped<IIntegrationRetentionService, IntegrationRetentionService>();
        services.AddHostedService<IntegrationRetentionWorker>();
        services.AddScoped<IIntegrationMetricsService, IntegrationMetricsService>();
        services.AddScoped<IIntegrationTransactionReadService, IntegrationTransactionReadService>();
        services.AddScoped<IIntegrationTransactionActionService, IntegrationTransactionActionService>();
        services.AddAtomicDomain<IIntegrationTransactionCreateService, IntegrationTransactionCreateService>();
        services.AddAtomicDomain<IIntegrationTransactionUpdateService, IntegrationTransactionUpdateService>();
        services.AddScoped<IIntegrationApiService, IntegrationApiService>();
        services.AddSingleton<IntegrationApiRateLimiter>();
        services.AddScoped<AccountTokenService>();
        services.AddScoped<AuditService>();
        services.AddScoped<MasterCodeService>();
        services.AddScoped<TransactionNumberService>();
        services.AddScoped<UiPreferenceService>();
        services.AddScoped<WorkspaceSelectionService>();
        services.AddScoped<SOPDB.Presence.PresenceService>();
        services.AddScoped<SetupWizardService>();
        services.AddScoped<SOPAPPLICATION.Demo.IDemoScenarioService, SOPDB.Demo.DemoScenarioService>();
        services.AddAtomicDomain<IRealtimeExtendedMutationService, RealtimeExtendedMutationService>();
        services.AddAtomicDomain<IRealtimeMutationService, RealtimeMutationService>();
        services.Configure<AttachmentPolicyOptions>(
            configuration.GetSection(AttachmentPolicyOptions.SectionName));
        services.Configure<AttachmentStorageOptions>(
            configuration.GetSection(AttachmentStorageOptions.SectionName));
        services.Configure<MalwareScannerOptions>(
            configuration.GetSection(MalwareScannerOptions.SectionName));
        services.AddHttpClient(nameof(HttpMalwareScanner));
        services.AddSingleton<IAttachmentObjectStorage, EncryptedFileAttachmentStorage>();
        services.AddScoped<IMalwareScanner, HttpMalwareScanner>();
        services.AddScoped<AttachmentService>();
        services.AddScoped<IAttachmentService>(sp => sp.GetRequiredService<AttachmentService>());
        services.Configure<EmailDeliveryOptions>(
            configuration.GetSection(EmailDeliveryOptions.SectionName));
        services.Configure<LocalDemoEmailOptions>(configuration.GetSection(LocalDemoEmailOptions.SectionName));
        var dataProtection = services.AddDataProtection();
        var keyRingPath = configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(keyRingPath))
        {
            if (!Path.IsPathFullyQualified(keyRingPath)) throw new InvalidOperationException("Data Protection key path must be absolute.");
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath)).SetApplicationName("SOP-ERP");
        }
        services.PostConfigure<LocalDemoEmailOptions>(options =>
        {
            if (configuration["Email:Provider"]?.Equals("LocalDemo", StringComparison.OrdinalIgnoreCase) == true && string.IsNullOrWhiteSpace(keyRingPath))
                options.Enabled = false;
        });
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<LocalDemoEmailDelivery>();
        services.AddSingleton<SmtpEmailDelivery>();
        services.AddSingleton<IEmailDelivery>(provider =>
            configuration["Email:Provider"]?.Equals("LocalDemo", StringComparison.OrdinalIgnoreCase) == true
                ? provider.GetRequiredService<LocalDemoEmailDelivery>()
                : provider.GetRequiredService<SmtpEmailDelivery>());
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>(
                "database", tags: ["ready"])
            .AddCheck<AttachmentStorageHealthCheck>(
                "attachment-storage", tags: ["ready"])
            .AddCheck<MalwareScannerHealthCheck>(
                "malware-scanner", tags: ["ready"])
            .AddCheck<EmailDeliveryHealthCheck>(
                "email-delivery", tags: configuration.GetValue("Health:RequireEmailDelivery", true) ? ["ready", "integrations"] : ["integrations"])
            .AddCheck<GoogleSsoHealthCheck>(
                "google-sso", tags: configuration.GetValue("Health:RequireGoogleSso", true) ? ["ready", "integrations"] : ["integrations"])
            .AddCheck<SecretSettingHealthCheck>(
                "setting-secret-key", tags: ["ready"]);

        return services;
    }

    private static string GetRequiredConnectionString(
        IConfiguration configuration,
        string provider)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:DefaultConnection wajib diisi untuk provider {provider}.");
        }

        return connectionString;
    }
}
