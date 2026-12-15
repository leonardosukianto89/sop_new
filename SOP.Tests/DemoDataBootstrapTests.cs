using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SOPDB;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Seeding;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Reporting;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Service;

namespace SOP.Tests;

public sealed partial class DemoDataBootstrapTests
{
    [Fact]
    public async Task InMemory_bootstrap_seeds_complete_erp_demo()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = DatabaseProviders.InMemory,
                ["Database:InMemoryName"] =
                    "demo-bootstrap-" + Guid.NewGuid().ToString("N"),
                ["DemoData:Enabled"] = "true",
                ["BootstrapAdmin:Password"] = "Admin1234!",
                ["SettingSecrets:MasterKeyBase64"] =
                    Convert.ToBase64String(
                        Enumerable.Range(1, 32)
                            .Select(x => (byte)x)
                            .ToArray()),
                ["SettingSecrets:KeyReference"] = "tests:v1"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSopDatabase(configuration);
        await using var provider = services.BuildServiceProvider();

        await SeedData.InitializeAsync(
            provider,
            configuration,
            new TestEnvironment());

        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider
            .GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<SOPMODEL.Entities.ApplicationUser>>();
        for (var sequence = 1; sequence <= 9; sequence++)
        {
            var demoUser = await userManager.FindByEmailAsync(
                $"demo.user{sequence:00}@example.co.id");
            Assert.NotNull(demoUser);
            Assert.NotNull(demoUser.DefaultCompanyId);
            Assert.NotNull(demoUser.DefaultBranchId);
            Assert.NotNull(demoUser.DefaultWarehouseId);
            Assert.True(await userManager.CheckPasswordAsync(
                demoUser,
                DemoDataSeeder.DemoUserPassword));
        }
        Assert.Equal(
            5,
            await db.FinanceAccountTypes.CountAsync());
        Assert.Equal(
            10,
            await db.FinanceAccountSubtypes.CountAsync());
        Assert.Equal(
            10,
            await db.FinanceAccounts.CountAsync(x => !x.IsDeleted && !x.Code.StartsWith("DEMO-")));
        Assert.Equal(
            30,
            await db.FinanceAccountChangeRequests.CountAsync(x =>
                x.Status == FinanceAccountApprovalStatuses.Approved && db.FinanceAccounts.Any(a => a.Id == x.FinanceAccountId && !a.Code.StartsWith("DEMO-"))));
        Assert.Equal(14, await db.OperationalAccountMappings.CountAsync());
        Assert.Equal(
            20,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.FinanceAccount));
        Assert.All(
            await db.FinanceAccounts.ToListAsync(),
            account => Assert.Equal(
                FinanceAccountStatuses.Active,
                account.Status));
        Assert.Equal(
            10,
            await db.TaxCodes.CountAsync(x => !x.IsDeleted && x.Code != "DEMO-PPN-NL"));
        Assert.Equal(
            30,
            await db.TaxRateVersions.CountAsync(x => db.TaxCodes.Any(code => code.Id == x.TaxCodeId && code.Code != "DEMO-PPN-NL")));
        Assert.Equal(
            10,
            await db.TaxRateVersions.CountAsync(x =>
                x.Status == TaxRateStatuses.Published && db.TaxCodes.Any(code => code.Id == x.TaxCodeId && code.Code != "DEMO-PPN-NL")));
        var taxFieldKeys = await db.FieldDefinitions.Where(x => x.Resource == PermissionResources.TaxCode).Select(x => x.FieldKey).ToListAsync();
        Assert.True(new[] { "code", "taxType", "ratePercentage", "fixedAmount", "validFrom", "validTo", "taxableBaseNumerator", "taxableBaseDenominator", "compoundOnPrevious" }
            .All(taxFieldKeys.Contains));
        Assert.Equal(
            10,
            await db.FiscalYears.CountAsync(x => !x.IsDeleted));
        Assert.Equal(
            120,
            await db.FiscalPeriods.CountAsync());
        Assert.Equal(
            480,
            await db.FiscalPeriodModuleLocks.CountAsync());
        Assert.Equal(
            30,
            await db.FiscalPeriodReopenRequests.CountAsync());
        Assert.Equal(
            30,
            await db.FiscalClosingChecklistItems.CountAsync());
        Assert.Equal(
            30,
            await db.FiscalPostingExceptions.CountAsync());
        Assert.Equal(
            17,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.FiscalPeriod));
        var demoJournalIds = await db.JournalEntries
            .Where(x =>
                x.Number.StartsWith("GL-2026-") &&
                x.TotalDebit == x.TotalCredit &&
                x.TotalDebit > 0)
            .Select(x => x.Id)
            .ToListAsync();
        Assert.Equal(5, demoJournalIds.Count);
        Assert.Equal(
            2,
            await db.JournalEntries.CountAsync(x =>
                x.Number.StartsWith("GL-2026-") &&
                x.Status == JournalEntryStatuses.Posted &&
                x.PostedAt != null));
        Assert.Equal(
            15,
            await db.JournalEntryLines.CountAsync(x =>
                demoJournalIds.Contains(x.JournalEntryId)));
        Assert.Equal(
            33,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.GeneralJournal));
        var journalFieldKeys = await db.FieldDefinitions.Where(x => x.Resource == PermissionResources.GeneralJournal)
            .Select(x => x.FieldKey).ToListAsync();
        Assert.All(new[] { "schedule.definition", "budget.definition", "fx.definition" }, key => Assert.Contains(key, journalFieldKeys));
        Assert.True(
            await db.FinanceAccounts.CountAsync(x =>
                x.HasPostedActivity &&
                x.FirstPostedAt != null) >= 3);
        Assert.Equal(
            8,
            await db.FiscalYears.CountAsync(x =>
                x.Status == FiscalYearStatuses.Closed));
        Assert.Equal(
            10,
            await db.BusinessPartnerGroups.CountAsync(x =>
                !x.IsDeleted));
        Assert.Equal(
            5,
            await db.BusinessPartnerGroups.CountAsync(x =>
                x.GroupKind == BusinessPartnerGroupKinds.Customer &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.Equal(
            5,
            await db.BusinessPartnerGroups.CountAsync(x =>
                x.GroupKind == BusinessPartnerGroupKinds.Supplier &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.False(
            await db.BusinessPartners.AnyAsync(x =>
                x.IsActive &&
                (x.PartnerType == "Customer" ||
                 x.PartnerType == "Both") &&
                x.CustomerGroupId == null));
        Assert.False(
            await db.BusinessPartners.AnyAsync(x =>
                x.IsActive &&
                (x.PartnerType == "Supplier" ||
                 x.PartnerType == "Both") &&
                x.SupplierGroupId == null));
        Assert.Equal(
            10,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.BusinessPartnerGroup));
        Assert.Equal(
            10,
            await db.HolidayCalendarEvents.CountAsync(x =>
                x.Code.StartsWith("HLD") &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.Equal(
            5,
            await db.HolidayCalendarEvents.CountAsync(x =>
                x.Code.StartsWith("HLD") &&
                x.BranchId == null &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.Equal(
            5,
            await db.HolidayCalendarEvents.CountAsync(x =>
                x.Code.StartsWith("HLD") &&
                x.BranchId != null &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.Equal(
            10,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.HolidayCalendar));
        Assert.Equal(
            10,
            await db.PaymentMethods.CountAsync(x =>
                x.Code.StartsWith("PM") &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.Equal(
            12,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.PaymentMethod));
        Assert.Equal(
            26,
            await db.OpenItems.CountAsync(x =>
                x.Number.StartsWith("OI")));
        Assert.Equal(
            25,
            await db.OpenItems.CountAsync(x =>
                x.Number.StartsWith("OI") &&
                x.Status == OpenItemStatuses.Open));
        Assert.Equal(
            1,
            await db.OpenItems.CountAsync(x =>
                x.Number.StartsWith("OI") &&
                x.Status == OpenItemStatuses.Settled));
        // Draft demo payments do not settle invoices. Only posted settlement
        // evidence determines the current outstanding/status caches.
        Assert.All(await db.OpenItems.Where(x => x.Number.StartsWith("OI")).ToListAsync(), item =>
            Assert.Equal(item.OriginalAmount > item.SettledAmount ? OpenItemStatuses.Open : OpenItemStatuses.Settled, item.Status));
        // This tests the core bootstrap. The bounded application-startup
        // upgrade and its unposted FX Drafts have separate seed-service tests.
        Assert.False(await db.ForeignCurrencyOpenings.AnyAsync());
        Assert.False(await db.JournalScheduleOccurrences.AnyAsync());
        Assert.False(await db.BudgetCommitments.AnyAsync());
        Assert.Equal(
            5,
            await db.OpenItems.CountAsync(x =>
                x.Number.StartsWith("OIAP") &&
                x.ItemType == OpenItemTypes.Payable &&
                x.SourceType == "SupplierInvoice"));
        Assert.Equal(
            6,
            await db.OpenItems.CountAsync(x =>
                x.Number.StartsWith("OIAR") &&
                x.ItemType == OpenItemTypes.Receivable &&
                x.SourceType == "SalesInvoice"));
        Assert.Equal(
            6,
            await db.Payments.CountAsync(x =>
                x.Number.StartsWith("PAY")));
        Assert.Equal(
            16,
            await db.PaymentAllocations.CountAsync());
        Assert.Equal(
            15,
            await db.PaymentInstruments.CountAsync());
        var paymentFieldKeys = await db.FieldDefinitions.Where(x => x.Resource == PermissionResources.Payment).Select(x => x.FieldKey).ToListAsync();
        Assert.Contains("amount", paymentFieldKeys);
        Assert.Contains("allocation.amount", paymentFieldKeys);
        Assert.Contains("allocation.feeAmount", paymentFieldKeys);
        Assert.Contains("openItem.outstanding", paymentFieldKeys);
        Assert.Equal(
            5,
            await db.PurchaseRequests.CountAsync(x =>
                x.Number.StartsWith("PRQ") &&
                x.Status == PurchaseRequestStatuses.FullySourced));
        Assert.Equal(
            15,
            await db.PurchaseRequestLines.CountAsync());
        Assert.Equal(
            5,
            await db.PurchaseOrders.CountAsync(x =>
                x.Number.StartsWith("PO") &&
                x.Status == PurchaseOrderStatuses.Invoiced));
        Assert.Equal(
            15,
            await db.PurchaseOrderLines.CountAsync());
        Assert.Equal(
            5,
            await db.PurchaseReceipts.CountAsync(x =>
                x.Number.StartsWith("GR") &&
                x.Status == PurchaseReceiptStatuses.Posted));
        Assert.Equal(
            15,
            await db.PurchaseReceiptLines.CountAsync());
        Assert.Equal(
            5,
            await db.SupplierInvoices.CountAsync(x =>
                x.Number.StartsWith("API") &&
                x.Status == SupplierInvoiceStatuses.Approved &&
                x.OpenItemId != null));
        Assert.Equal(
            15,
            await db.SupplierInvoiceLines.CountAsync());
        Assert.Equal(
            15,
            await db.ThreeWayMatches.CountAsync(x =>
                x.Status == ThreeWayMatchStatuses.Matched));
        var purchasingFieldKeys = await db.FieldDefinitions.Where(x => x.Resource == PermissionResources.Purchasing).Select(x => x.FieldKey).ToListAsync();
        Assert.Contains("supplierId", purchasingFieldKeys);
        Assert.Contains("invoicedQuantity", purchasingFieldKeys);
        Assert.Contains("referenceNumber", purchasingFieldKeys);
        Assert.Equal(
            5,
            await db.Opportunities.CountAsync(x =>
                x.Number.StartsWith("OPP-2026-") &&
                !x.IsDeleted));
        Assert.Equal(
            1,
            await db.Opportunities.CountAsync(x =>
                x.Number.StartsWith("OPP-2026-") &&
                x.Status == OpportunityStatuses.Won &&
                x.ClosedAt != null &&
                x.ClosedBy != null &&
                x.WonLostReason != null));
        Assert.Equal(
            15,
            await db.OpportunityActivities.CountAsync());
        Assert.Equal(
            16,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.Opportunity &&
                x.IsSystem));
        Assert.Equal(
            17,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.Opportunity));
        Assert.Equal(
            5,
            await db.Quotations.CountAsync(x =>
                x.Number.StartsWith("QT-2026-") &&
                !x.IsDeleted &&
                x.ExchangeRate > 0 &&
                x.RevisionNumber >= 1));
        Assert.Equal(
            16,
            await db.QuotationLines.CountAsync(x =>
                x.BaseUnitPrice == x.UnitPrice &&
                x.TaxPercent >= 0));
        Assert.Equal(
            4,
            await db.QuotationLines.CountAsync(x =>
                x.AcceptedQuantity > 0));
        Assert.Equal(
            27,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.Quotation &&
                x.IsSystem));
        Assert.Equal(
            2,
            await db.Quotations.CountAsync(x =>
                x.Status == QuotationStatuses.Accepted &&
                x.AcceptedAt != null &&
                x.AcceptedBy != null));
        var demoSalesOrderIds = await db.SalesOrders
            .Where(x =>
                x.Number.StartsWith("SO-2026-") &&
                !x.IsDeleted &&
                x.ExchangeRate > 0 &&
                x.Version >= 1)
            .Select(x => x.Id)
            .ToListAsync();
        Assert.Equal(5, demoSalesOrderIds.Count);
        Assert.Equal(
            15,
            await db.SalesOrderLines.CountAsync(x =>
                demoSalesOrderIds.Contains(x.SalesOrderId) &&
                x.QuotationLineId != null &&
                x.BaseUnitPrice == x.UnitPrice &&
                x.TaxPercent >= 0));
        Assert.Equal(
            4,
            await db.SalesOrders.CountAsync(x =>
                x.Number.StartsWith("SO-2026-") &&
                x.Status != SalesOrderStatuses.Draft &&
                x.SubmittedAt != null &&
                x.ConfirmedAt != null));
        Assert.Equal(
            29,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.SalesOrder &&
                x.IsSystem));
        var demoSalesInvoiceIds = await db.SalesInvoices
            .Where(x =>
                x.Number.StartsWith("SI-2026-") &&
                x.Status == SalesInvoiceStatuses.Approved &&
                x.OpenItemId != null &&
                x.TotalAmount > 0)
            .Select(x => x.Id)
            .ToListAsync();
        Assert.Equal(5, demoSalesInvoiceIds.Count);
        Assert.Equal(
            15,
            await db.SalesInvoiceLines.CountAsync(x =>
                demoSalesInvoiceIds.Contains(x.SalesInvoiceId) &&
                x.SalesOrderLineId != Guid.Empty &&
                x.LineTotal > 0));
        var invoiceFieldKeys = await db.FieldDefinitions.Where(x => x.Resource == PermissionResources.SalesInvoice && x.IsSystem).Select(x => x.FieldKey).ToListAsync();
        Assert.Contains("number", invoiceFieldKeys);
        Assert.Contains("line.quantity", invoiceFieldKeys);
        Assert.Contains("salespersonId", invoiceFieldKeys);
        Assert.Contains("referenceNumber", invoiceFieldKeys);
        Assert.Equal(
            10,
            await db.ReportDefinitions.CountAsync(x =>
                x.Code.StartsWith("RPT") &&
                x.Status == ReportDefinitionStatuses.Published &&
                x.IsSystem &&
                !x.IsDeleted));
        Assert.Equal(
            10,
            await db.ReportSavedViews.CountAsync(x =>
                x.Code.StartsWith("RV") &&
                x.Scope == SavedViewScopes.Private &&
                !x.IsDeleted));
        Assert.Equal(
            10,
            await db.Dashboards.CountAsync(x =>
                x.Code.StartsWith("DB") &&
                x.OwnerType == DashboardOwnerTypes.Role &&
                x.IsActive &&
                !x.IsDeleted));
        Assert.Equal(
            30,
            await db.DashboardWidgets.CountAsync());
        Assert.Equal(
            10,
            await db.ReportSchedules.CountAsync(x =>
                x.Code.StartsWith("RSC") &&
                x.Status == ReportScheduleStatuses.Active &&
                !x.IsDeleted));
        Assert.Equal(
            5,
            await db.ReportExecutions.CountAsync(x =>
                x.Number.StartsWith("REX") &&
                x.Status == ReportExecutionStatuses.Completed));
        Assert.Equal(
            15,
            await db.ReportExports.CountAsync(x =>
                x.MaskingApplied &&
                x.SensitiveFieldsSuppressed));
        var demoCases = await db.ServiceCases
            .Where(x =>
                x.Number.StartsWith("DEMO-CASE-") &&
                !x.IsDeleted)
            .ToListAsync();
        Assert.Equal(10, demoCases.Count);
        var demoWorkOrderTotal = 0;
        var demoAssignmentTotal = 0;
        var demoLineItemTotal = 0;
        foreach (var serviceCase in demoCases)
        {
            var workOrders = await db.WorkOrders
                .Where(x =>
                    x.ServiceCaseId == serviceCase.Id &&
                    !x.IsDeleted)
                .ToListAsync();
            Assert.InRange(workOrders.Count, 1, 3);
            demoWorkOrderTotal += workOrders.Count;
            foreach (var workOrder in workOrders)
            {
                var assignmentCount =
                    await db.ServiceAssignments.CountAsync(x =>
                        x.WorkOrderId == workOrder.Id &&
                        !x.IsDeleted);
                var lineItemCount =
                    await db.WorkOrderLineItems.CountAsync(x =>
                        x.WorkOrderId == workOrder.Id &&
                        !x.IsDeleted);
                Assert.InRange(
                    assignmentCount,
                    1,
                    2);
                Assert.InRange(
                    lineItemCount,
                    1,
                    4);
                demoAssignmentTotal += assignmentCount;
                demoLineItemTotal += lineItemCount;
            }
        }
        Assert.Equal(21, demoWorkOrderTotal);
        Assert.Equal(35, demoAssignmentTotal);
        Assert.Equal(46, demoLineItemTotal);
        Assert.True(await db.AuditLogs.AnyAsync(x =>
            x.Action == "SERVICE_DEMO_SEED"));
        Assert.Equal(
            36,
            await db.FieldDefinitions.CountAsync(x =>
                x.Resource == PermissionResources.Reporting));
        Assert.Equal(
            16,
            await db.FormDefinitions.CountAsync());
        Assert.Equal(
            16,
            await db.FormVersions.CountAsync(x =>
                x.Status == FormVersionStatuses.Published));
        var demoOrders = await db.SalesOrders.Where(x => x.Number.StartsWith("SO-2026-")).ToListAsync();
        foreach (var order in demoOrders)
        {
            Assert.NotNull(order.CompanyId);
            Assert.NotNull(order.BranchId);
            var orderWarehouseIds = await db.SalesOrderLines.Where(x => x.SalesOrderId == order.Id)
                .Select(x => x.WarehouseId).Distinct().ToArrayAsync();
            Assert.False(await db.Warehouses.AnyAsync(x => orderWarehouseIds.Contains(x.Id) && x.BranchId != order.BranchId));
        }
        foreach (var serviceCase in demoCases)
            Assert.False(await db.WorkOrders.AnyAsync(x => x.ServiceCaseId == serviceCase.Id && x.BranchId != serviceCase.BranchId));

        await DemoPresenceSeedData.EnsureAsync(db);
        var demoPresenceCount = await db.DailyPresences.CountAsync();
        Assert.Equal(5, demoPresenceCount);
        Assert.Empty(await db.PresenceCaptures.ToListAsync());
        Assert.Equal(1, await db.PresenceCorrections.CountAsync(x => x.Status == SOPMODEL.Entities.Presence.CorrectionStatus.Pending));
        await DemoPresenceSeedData.EnsureAsync(db);
        Assert.Equal(demoPresenceCount, await db.DailyPresences.CountAsync());
        var editedProduct = await db.Products.OrderBy(x => x.Code).FirstAsync();
        var warehouseRole = await db.Roles.SingleAsync(x => x.Code == "RL0007");
        var inventoryPost = await db.RolePermissions.SingleAsync(x => x.RoleId == warehouseRole.Id &&
            x.Resource == PermissionResources.Inventory && x.Action == "POST");
        Assert.True(inventoryPost.IsAllowed, "The demo warehouse role must be able to post unit operations.");
        inventoryPost.IsAllowed = false;
        Assert.All(await db.StockSerialIdentifiers.Where(x => x.IdentifierType == "IMEI").Select(x => x.Value).ToListAsync(),
            value => Assert.True(value.Length == 15 && value.All(char.IsDigit), "Synthetic demo IMEI must contain 15 digits."));
        editedProduct.Name = "Administrator-edited demo product";
        var editedId = editedProduct.Id;
        await db.SaveChangesAsync();
        await SeedData.InitializeAsync(provider, configuration, new TestEnvironment());
        await using var restartedScope = provider.CreateAsyncScope();
        var restarted = restartedScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("Administrator-edited demo product", await restarted.Products.AsNoTracking().Where(x => x.Id == editedId).Select(x => x.Name).SingleAsync());
        Assert.False(await restarted.RolePermissions.AsNoTracking().Where(x => x.Id == inventoryPost.Id).Select(x => x.IsAllowed).SingleAsync());
        var physicalBeforeLocations = await restarted.StockBalances.SumAsync(x => x.OnHandQuantity);
        var reservedBeforeLocations = await restarted.StockBalances.SumAsync(x => x.ReservedQuantity);
        var ledgerBeforeLocations = await restarted.StockLedgerEntries.CountAsync();
        await DemoLocationSeedData.EnsureAsync(restarted);
        Assert.Single(await restarted.SystemSettings.Where(x => x.SettingKey == DemoLocationSeedData.Marker).ToListAsync());
        foreach (var balance in await restarted.StockBalances.AsNoTracking().ToListAsync())
            Assert.True(await restarted.WarehouseProductLocations.AnyAsync(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId && x.IsActive && x.IsDefaultReceipt && x.IsDefaultIssue));
        Assert.Equal(physicalBeforeLocations, await restarted.StockBalances.SumAsync(x => x.OnHandQuantity));
        Assert.Equal(reservedBeforeLocations, await restarted.StockBalances.SumAsync(x => x.ReservedQuantity));
        Assert.Equal(ledgerBeforeLocations, await restarted.StockLedgerEntries.CountAsync());
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } =
            Environments.Development;
        public string ApplicationName { get; set; } = "SOP.Tests";
        public string ContentRootPath { get; set; } =
            Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } =
            new NullFileProvider();
    }
}
