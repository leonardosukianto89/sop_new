using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Core;
using SOPAPPLICATION.Crm;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOPDB.Seeding;

public static class DemoExpandedExamples
{
    public const string Marker = "demo.expanded_examples.20261116.2";

    public static async Task EnsureAsync(IServiceProvider services, ClaimsPrincipal admin, CancellationToken token)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        if (!configuration.GetValue("DemoData:Enabled", false) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == Marker, token)) return;
        var today = await BusinessDateClock.CompanyTodayAsync(db, token);
        var company = await db.Companies.SingleAsync(x => x.Code == "CMP0001" && !x.IsDeleted, token);
        var sales = await db.Users.SingleAsync(x => x.UserName == "demo.user02" && !x.IsDeleted, token);
        var leadService = services.GetRequiredService<ILeadService>();
        var customer = await db.BusinessPartners.Where(x => x.IsActive && (x.PartnerType == "Customer" || x.PartnerType == "Both"))
            .OrderBy(x => x.Code).Select(x => x.Id).FirstAsync(token);
        for (var index = 1; index <= 5; index++)
        {
            var email = $"demo.lead{index:00}@example.test";
            var lead = await db.Leads.SingleOrDefaultAsync(x => x.Email == email && !x.IsDeleted, token);
            if (lead is null)
            {
                var created = await leadService.CreateAsync(new(sales.Id, company.BaseCurrencyId,
                    $"Demo Lead {index:00}", $"Calon Customer Demo {index:00}", email, null,
                    index % 2 == 0 ? "Website" : "Pameran", index * 15, index * 1000000,
                    today.AddDays(14).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), "{}"), admin, token);
                Require(created.Succeeded, created.Errors);
                lead = await db.Leads.SingleAsync(x => x.Id == created.Id, token);
            }
            if (index == 5 && lead.Status != "Converted")
            {
                var converted = await leadService.ConvertToOpportunityAsync(new(lead.Id, customer,
                    "Demo Opportunity dari konversi Lead", 60, lead.Version), admin, token);
                Require(converted.Succeeded, converted.Errors);
            }
        }

        var settings = new ConfigurationBuilder().AddConfiguration(services.GetRequiredService<IConfiguration>())
            .AddInMemoryCollection(new Dictionary<string, string?> {
                ["SupplierQualification:DemoPreparationEnabled"] = "true",
                ["PurchaseRfq:DemoPreparationEnabled"] = "true" }).Build();
        var workflowConfig = services.GetRequiredService<IWorkflowConfigurationService>();
        var audit = services.GetRequiredService<AuditService>();
        var qualifications = new SupplierQualificationDemoPreparation(db, settings,
            services.GetRequiredService<ISupplierQualificationService>(), workflowConfig, audit);
        var qualified = await qualifications.PrepareAsync(admin, token);
        Require(qualified.Succeeded, qualified.Errors);

        var sourcing = new PurchaseRfqDemoPreparation(db, settings, services.GetRequiredService<IPurchasingService>(),
            services.GetRequiredService<IPurchaseRfqService>(), workflowConfig, audit);
        var prepared = await sourcing.PrepareAsync(admin, token);
        Require(prepared.Succeeded, prepared.Errors);
        var sourceIds = await db.PurchaseRequests.Where(x => x.IdempotencyKey != null &&
            x.IdempotencyKey.StartsWith(PurchaseRfqDemoPreparation.SourcePrefix)).Select(x => x.Id).ToArrayAsync(token);
        foreach (var sourceId in sourceIds)
        {
            for (var step = 0; step < 10; step++)
            {
                var instance = await db.WorkflowInstances.SingleOrDefaultAsync(x => x.EntityId == sourceId &&
                    x.Resource == "PURCHASING" && x.Status == "Running", token);
                if (instance is null) break;
                var assignment = await db.ApprovalActions.Where(x => x.WorkflowInstanceId == instance.Id &&
                    x.WorkflowStepId == instance.CurrentStepId && x.CycleNumber == instance.CycleNumber &&
                    x.Action == "Assigned").OrderBy(x => x.ActedAt).FirstAsync(token);
                var approver = await db.Users.SingleAsync(x => x.Id == assignment.AssignedUserId &&
                    !x.IsDeleted && x.Status == "Active", token);
                var actor = new ClaimsPrincipal(new ClaimsIdentity([
                    new Claim(ClaimTypes.NameIdentifier, approver.Id.ToString()),
                    new Claim(ClaimTypes.Name, approver.FullName)], "Demo"));
                var result = await services.GetRequiredService<IWorkflowRuntimeService>().ActAsync(actor,
                    new(instance.Id, "Approved", "Persetujuan contoh PR untuk dataset demo terpisah.",
                        $"demo-expanded-pr:{instance.Id:N}:{step}", instance.Version, assignment.AssignedPositionId), token);
                if (!result.Succeeded) throw new InvalidOperationException(result.Error);
            }
        }
        prepared = await sourcing.PrepareAsync(admin, token);
        Require(prepared.Succeeded && prepared.Id != Guid.Empty, prepared.Errors);

        // Complete the dedicated demo roles' sourcing access according to their purchasing actions.
        var roleCodes = new[] { "RL0006", "RL0008", "RL0010" };
        var roleIds = await db.Roles.Where(x => roleCodes.Contains(x.Code) && !x.IsDeleted).Select(x => x.Id).ToArrayAsync(token);
        var grants = await db.RolePermissions.Where(x => roleIds.Contains(x.RoleId) &&
            x.Resource == "PURCHASING" && x.IsAllowed).ToListAsync(token);
        foreach (var grant in grants)
        foreach (var resource in new[] { "PURCHASE_RFQ", "SUPPLIER_QUALIFICATION" })
        {
            var target = await db.RolePermissions.SingleOrDefaultAsync(x => x.RoleId == grant.RoleId &&
                x.Resource == resource && x.Action == grant.Action, token);
            if (target is null) db.RolePermissions.Add(new RolePermission {
                RoleId = grant.RoleId, Resource = resource, Action = grant.Action, IsAllowed = true });
            else target.IsAllowed = true;
        }
        await db.SaveChangesAsync(token);

        var returns = services.GetRequiredService<ITradeReturnService>();
        if (!await db.TradeReturns.AnyAsync(x => x.ReferenceNumber == "DEMO-RETURN-SALES", token))
        {
            var source = await (from invoice in db.SalesInvoices.AsNoTracking()
                                join line in db.SalesInvoiceLines on invoice.Id equals line.SalesInvoiceId
                                join product in db.Products on line.ProductId equals product.Id
                                where (invoice.Status == "Approved" || invoice.Status == "Posted") &&
                                    product.TrackingType != "Serial" && line.Quantity >= 1 && line.LineTotal > 0
                                orderby invoice.Number, line.LineNumber
                                select new { Invoice = invoice, line.Id }).FirstAsync(token);
            var warehouse = await db.Warehouses.Where(x => x.IsActive && x.BranchId == source.Invoice.BranchId)
                .OrderBy(x => x.Code).Select(x => x.Id).FirstAsync(token);
            var result = await returns.CreateAsync(new("Sales", source.Invoice.Id, warehouse, today,
                "Contoh retur penjualan", "Draft latihan retur pada database demo.", "DEMO-RETURN-SALES", null,
                [new(source.Id, 1, null, null, null)]), admin, token);
            Require(result.Succeeded, result.Errors);
        }
        var purchaseSource = await (from invoice in db.SupplierInvoices.AsNoTracking()
                                    join line in db.SupplierInvoiceLines on invoice.Id equals line.SupplierInvoiceId
                                    join product in db.Products on line.ProductId equals product.Id
                                    where (invoice.Status == "Approved" || invoice.Status == "Posted") &&
                                        product.TrackingType != "Serial" && line.Quantity >= 1 && line.UnitPrice > 0
                                    orderby invoice.Number, line.LineNumber
                                    select new { Invoice = invoice, Line = line }).FirstAsync(token);
        var purchaseWarehouse = await db.Warehouses.Where(x => x.IsActive && x.BranchId == purchaseSource.Invoice.BranchId)
            .OrderBy(x => x.Code).Select(x => x.Id).FirstAsync(token);
        if (!await db.TradeReturns.AnyAsync(x => x.ReferenceNumber == "DEMO-RETURN-PURCHASE", token))
        {
            var result = await returns.CreateAsync(new("Purchase", purchaseSource.Invoice.Id, purchaseWarehouse, today,
                "Contoh retur pembelian", "Draft latihan retur pada database demo.", "DEMO-RETURN-PURCHASE", null,
                [new(purchaseSource.Line.Id, 1, null, null, null)]), admin, token);
            Require(result.Succeeded, result.Errors);
        }
        if (!await db.SupplierRefunds.AnyAsync(x => x.ReferenceNumber == "DEMO-PRICE-REFUND", token))
        {
            var result = await services.GetRequiredService<IStandaloneTransactionService>().CreateAsync(
                new(Guid.NewGuid(), "refund", purchaseSource.Invoice.SupplierId, purchaseSource.Invoice.BranchId,
                    purchaseSource.Invoice.CurrencyId, null, today, today, "DEMO-PRICE-REFUND",
                    "Contoh klaim penurunan harga supplier untuk latihan potong invoice.",
                    [new(purchaseSource.Line.ProductId, 1, decimal.Round(purchaseSource.Line.UnitPrice * 0.9m, 4),
                        InvoiceLineId: purchaseSource.Line.Id)]), admin, token);
            if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors ?? []));
        }
        var stock = await (from balance in db.StockBalances.AsNoTracking()
                           join product in db.Products on balance.ProductId equals product.Id
                           join warehouse in db.Warehouses on balance.WarehouseId equals warehouse.Id
                           join branch in db.Branches on warehouse.BranchId equals branch.Id
                           where product.IsActive && product.IsInventoryItem && product.IsSellable &&
                               product.TrackingType == "None" && warehouse.IsActive &&
                               branch.CompanyId == company.Id && balance.OnHandQuantity - balance.ReservedQuantity >= 1 &&
                               db.WarehouseProductLocations.Any(x => x.ProductId == product.Id && x.WarehouseId == warehouse.Id &&
                                   x.IsActive && x.IsDefaultIssue) &&
                               db.InventoryCostLayers.Any(x => x.ProductId == product.Id && x.WarehouseId == warehouse.Id &&
                                   x.RemainingQuantity >= 1 && x.UnitCost > 0)
                           orderby warehouse.Code, product.Code
                           select new { ProductId = product.Id, WarehouseId = warehouse.Id, branch.Id }).FirstAsync(token);
        const string deliveryKey = "demo-expanded-delivery";
        if (!await db.OrderDeliveries.AnyAsync(x => x.IdempotencyKey == deliveryKey, token))
        {
            var result = await services.GetRequiredService<IDocumentFlowService>().CreateOrderDeliveryAsync(
                new([], today, "Contoh Delivery Order langsung untuk latihan proses pengiriman.", deliveryKey,
                    [new(Guid.Empty, 1, stock.ProductId)], customer, stock.Id), admin, token);
            Require(result.Succeeded, result.Errors);
        }
        const string issueNote = "Contoh Goods Issue langsung pada database demo.";
        if (!await db.SalesGoodsIssues.AnyAsync(x => x.Note == issueNote, token))
        {
            var cost = await db.InventoryCostLayers.Where(x => x.ProductId == stock.ProductId &&
                x.WarehouseId == stock.WarehouseId && x.RemainingQuantity >= 1)
                .OrderBy(x => x.ReceivedAt).ThenBy(x => x.Id).Select(x => x.UnitCost).FirstAsync(token);
            var result = await services.GetRequiredService<IStandaloneTransactionService>().CreateAsync(
                new(Guid.NewGuid(), "issue", customer, stock.Id, company.BaseCurrencyId, stock.WarehouseId,
                    today, today, "DEMO-GOODS-ISSUE", issueNote, [new(stock.ProductId, 1, 0, UnitCost: cost)]), admin, token);
            Require(result.Succeeded, result.Errors);
        }
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = Marker,
            Label = "Contoh Lead, kualifikasi supplier, RFQ, retur dan refund disiapkan", Value = "true", IsSystem = true });
        await audit.WriteAsync(admin, "PREPARE_COMPLETE_DEMO_EXAMPLES", "SYSTEM", null,
            "Menyiapkan contoh lintas modul melalui layanan transaksi dan approval yang ditugaskan.", cancellationToken: token);
    }

    private static void Require(bool success, IReadOnlyList<string>? errors)
    {
        if (!success) throw new InvalidOperationException(string.Join("; ", errors ?? []));
    }
}
