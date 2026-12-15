using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPAPPLICATION.Crm;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Purchasing;
using SOPDB.Crm;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed class CrmDocumentFlowTests
{
    [Fact]
    public async Task Direct_delivery_has_no_sales_order_and_is_visible_in_list_and_detail()
    {
        await using var db = CreateDatabase();
        var seed = await SeedMastersAsync(db);
        var product = Product("P-DIRECT", "Direct delivery item");
        db.Products.Add(product);
        await db.SaveChangesAsync();
        var principal = Principal(seed.User);
        var command = new CreateOrderDeliveryCommand([], new DateOnly(2026, 11, 13),
            "Direct shipment", "direct-delivery-test",
            [new(Guid.Empty, 3, product.Id)], seed.Customer.Id, seed.Branch.Id);
        var service = Flow(db);
        var result = await service.CreateOrderDeliveryAsync(command, principal);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var header = await db.OrderDeliveries.SingleAsync();
        var line = await db.OrderDeliveryLines.SingleAsync();
        Assert.Equal(OrderDeliveryStatuses.Ready, header.Status);
        Assert.Equal(seed.Customer.Id, header.CustomerId);
        Assert.Equal(seed.Branch.Id, header.BranchId);
        Assert.Null(line.SalesOrderLineId);
        Assert.Equal(product.DefaultUom, line.StandaloneUom);
        Assert.Equal(3, line.Quantity);
        Assert.Empty(db.SalesOrders);
        Assert.Empty(db.SalesOrderDeliveries);
        Assert.Empty(db.StockLedgerEntries);
        var retry = await service.CreateOrderDeliveryAsync(command, principal);
        Assert.Equal(result.Id, retry.Id);
        Assert.Single(db.OrderDeliveries);
        var changed = await service.CreateOrderDeliveryAsync(command with
        {
            Lines = [new(Guid.Empty, 4, product.Id)]
        }, principal);
        Assert.False(changed.Succeeded);

        var context = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = principal }
        };
        var list = new SOP.Pages.SalesLogistics.IndexModel(db, new AllowAllPermissionChecker())
        { Kind = "delivery", PageContext = context };
        await list.OnGetAsync();
        Assert.Equal(header.Id, Assert.Single(list.Rows).Id);
        Assert.Null(Assert.Single(list.Rows).SalesOrderId);
        var detail = new SOP.Pages.SalesLogistics.DeliveryModel(db, new AllowAllPermissionChecker())
        { Id = header.Id, PageContext = context };
        await detail.OnGetAsync();
        Assert.Equal(product.DefaultUom, Assert.Single(detail.Lines).Uom);
        Assert.Empty(detail.Orders);
        var printed = await new SOPDB.Printing.DocumentPrintService(db, new AllowAllPermissionChecker())
            .GetAsync(principal, "delivery-order", header.Id);
        Assert.Equal(SOPAPPLICATION.Printing.DocumentPrintStatus.Found, printed.Status);
        Assert.Single(printed.Document!.Rows);
        Assert.Contains(product.Code, string.Join(" ", printed.Document.Rows.Single()));
    }

    [Fact]
    public async Task Direct_delivery_rejects_invalid_party_quantity_and_products_without_saving()
    {
        await using var db = CreateDatabase();
        var seed = await SeedMastersAsync(db);
        var product = Product("P-SERIAL", "Serialized item");
        product.TrackingType = "Serial";
        db.Products.Add(product);
        await db.SaveChangesAsync();
        var command = new CreateOrderDeliveryCommand([], new DateOnly(2026, 11, 13), null,
            "invalid-direct-delivery", [new(Guid.Empty, 1, product.Id)], seed.Customer.Id, seed.Branch.Id);
        var service = Flow(db);
        var user = Principal(seed.User);
        Assert.False((await service.CreateOrderDeliveryAsync(command with { CustomerId = Guid.NewGuid() }, user)).Succeeded);
        Assert.False((await service.CreateOrderDeliveryAsync(command with { Lines = [new(Guid.Empty, 0, product.Id)] }, user)).Succeeded);
        Assert.False((await service.CreateOrderDeliveryAsync(command with { Lines = [new(Guid.Empty, 1.5m, product.Id)] }, user)).Succeeded);
        Assert.False((await service.CreateOrderDeliveryAsync(command with { Lines = [new(Guid.Empty, 1, Guid.NewGuid())] }, user)).Succeeded);
        Assert.Empty(db.OrderDeliveries);
        Assert.Empty(db.OrderDeliveryLines);
    }

    [Fact]
    public async Task User_can_create_lead_and_convert_it_to_opportunity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedMastersAsync(db);
        var service = new LeadService(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new TransactionNumberService(db),
            new AuditService(db));

        var created = await service.CreateAsync(
            new CreateLeadCommand(
                seed.User.Id,
                seed.Currency.Id,
                "Budi Santoso",
                "PT Prospek Baru",
                "budi@example.test",
                "+62811111111",
                "Website",
                80,
                25_000_000m,
                new DateTime(2026, 10, 1),
                "{}"),
            Principal(seed.User));

        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var lead = await db.Leads.SingleAsync();
        var converted = await service.ConvertToOpportunityAsync(
            new ConvertLeadToOpportunityCommand(
                lead.Id, null, "Implementasi CRM", 70, lead.Version),
            Principal(seed.User));

        Assert.True(converted.Succeeded,
            string.Join("; ", converted.Errors ?? []));
        lead = await db.Leads.SingleAsync();
        var opportunity = await db.Opportunities.SingleAsync();
        var partner = await db.BusinessPartners.SingleAsync(x =>
            x.Id == converted.BusinessPartnerId);
        Assert.Equal(LeadStatuses.Converted, lead.Status);
        Assert.Equal(lead.Id, opportunity.LeadId);
        Assert.Equal(partner.Id, opportunity.BusinessPartnerId);
        Assert.Equal(OpportunityStages.Qualified, opportunity.Stage);
    }

    [Fact]
    public async Task Opportunity_has_many_quotations_and_quotation_has_many_products()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);

        Assert.Equal(2, await db.Quotations.CountAsync(
            x => x.OpportunityId == seed.Opportunity.Id));
        Assert.Equal(2, await db.QuotationLines.CountAsync(
            x => x.QuotationId == seed.Quotation1.Id));
        Assert.Equal(2, await db.QuotationLines
            .Where(x => x.QuotationId == seed.Quotation1.Id)
            .Select(x => x.ProductId)
            .Distinct()
            .CountAsync());
    }

    [Fact]
    public async Task Sales_order_can_contain_more_than_one_quotation()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db, confirmedSalesOrders: false);
        db.SalesOrderQuotations.Add(new SalesOrderQuotation
        {
            SalesOrderId = seed.SalesOrder1.Id,
            QuotationId = seed.Quotation1.Id,
            IsPrimary = true,
            LinkedBy = seed.User.Id
        });
        await db.SaveChangesAsync();

        var result = await Flow(db).AddQuotationToSalesOrderAsync(
            new AddQuotationToSalesOrderCommand(
                seed.SalesOrder1.Id,
                seed.Quotation2.Id,
                new Dictionary<Guid, decimal>(),
                seed.SalesOrder1.Version),
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(2, await db.SalesOrderQuotations.CountAsync(
            x => x.SalesOrderId == seed.SalesOrder1.Id));
        Assert.Equal(2, await db.SalesOrderLines.CountAsync(
            x => x.SalesOrderId == seed.SalesOrder1.Id));
    }

    [Fact]
    public async Task Sales_order_and_purchase_request_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);

        Assert.True((await service.LinkSalesOrdersToPurchaseRequestAsync(
            new LinkSalesOrdersToPurchaseRequestCommand(
                seed.PurchaseRequest1.Id,
                [seed.SalesOrder1.Id, seed.SalesOrder2.Id]),
            Principal(seed.User))).Succeeded);
        Assert.True((await service.LinkSalesOrdersToPurchaseRequestAsync(
            new LinkSalesOrdersToPurchaseRequestCommand(
                seed.PurchaseRequest2.Id,
                [seed.SalesOrder1.Id]),
            Principal(seed.User))).Succeeded);

        Assert.Equal(2, await db.SalesOrderPurchaseRequests.CountAsync(
            x => x.PurchaseRequestId == seed.PurchaseRequest1.Id));
        Assert.Equal(2, await db.SalesOrderPurchaseRequests.CountAsync(
            x => x.SalesOrderId == seed.SalesOrder1.Id));
    }

    [Fact]
    public async Task Purchase_request_and_purchase_order_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);

        Assert.True((await service.LinkPurchaseRequestsToPurchaseOrderAsync(
            new LinkPurchaseRequestsToPurchaseOrderCommand(
                seed.PurchaseOrder1.Id,
                [seed.PurchaseRequest1.Id, seed.PurchaseRequest2.Id]),
            Principal(seed.User))).Succeeded);
        Assert.True((await service.LinkPurchaseRequestsToPurchaseOrderAsync(
            new LinkPurchaseRequestsToPurchaseOrderCommand(
                seed.PurchaseOrder2.Id,
                [seed.PurchaseRequest1.Id]),
            Principal(seed.User))).Succeeded);

        Assert.Equal(2, await db.PurchaseRequestPurchaseOrders.CountAsync(
            x => x.PurchaseOrderId == seed.PurchaseOrder1.Id));
        Assert.Equal(2, await db.PurchaseRequestPurchaseOrders.CountAsync(
            x => x.PurchaseRequestId == seed.PurchaseRequest1.Id));
    }

    [Fact]
    public async Task Purchase_order_and_goods_receive_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);

        Assert.True((await service.LinkPurchaseOrdersToReceiptAsync(
            new LinkPurchaseOrdersToReceiptCommand(
                seed.Receipt1.Id,
                [seed.PurchaseOrder1.Id, seed.PurchaseOrder2.Id]),
            Principal(seed.User))).Succeeded);
        Assert.True((await service.LinkPurchaseOrdersToReceiptAsync(
            new LinkPurchaseOrdersToReceiptCommand(
                seed.Receipt2.Id,
                [seed.PurchaseOrder1.Id]),
            Principal(seed.User))).Succeeded);

        Assert.Equal(2, await db.PurchaseOrderReceipts.CountAsync(
            x => x.PurchaseReceiptId == seed.Receipt1.Id));
        Assert.Equal(2, await db.PurchaseOrderReceipts.CountAsync(
            x => x.PurchaseOrderId == seed.PurchaseOrder1.Id));
    }

    [Fact]
    public async Task Purchase_order_and_purchase_payment_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);

        Assert.True((await service.LinkPurchaseOrdersToPaymentAsync(
            new LinkPurchaseOrdersToPaymentCommand(
                seed.PurchasePayment1.Id,
                new Dictionary<Guid, decimal>
                {
                    [seed.PurchaseOrder1.Id] = 100m,
                    [seed.PurchaseOrder2.Id] = 100m
                }),
            Principal(seed.User))).Succeeded);
        Assert.True((await service.LinkPurchaseOrdersToPaymentAsync(
            new LinkPurchaseOrdersToPaymentCommand(
                seed.PurchasePayment2.Id,
                new Dictionary<Guid, decimal>
                {
                    [seed.PurchaseOrder1.Id] = 75m
                }),
            Principal(seed.User))).Succeeded);

        Assert.Equal(2, await db.PurchaseOrderPayments.CountAsync(
            x => x.PaymentId == seed.PurchasePayment1.Id));
        Assert.Equal(2, await db.PurchaseOrderPayments.CountAsync(
            x => x.PurchaseOrderId == seed.PurchaseOrder1.Id));
    }

    [Fact]
    public async Task Sales_order_and_order_delivery_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);

        var first = await service.CreateOrderDeliveryAsync(
            new CreateOrderDeliveryCommand(
                [seed.SalesOrder1.Id, seed.SalesOrder2.Id],
                new DateOnly(2026, 9, 10),
                null,
                "delivery-1",
                [
                    new CreateOrderDeliveryLineCommand(
                        seed.SalesOrderLine1.Id, 4m),
                    new CreateOrderDeliveryLineCommand(
                        seed.SalesOrderLine2.Id, 5m)
                ]),
            Principal(seed.User));
        var second = await service.CreateOrderDeliveryAsync(
            new CreateOrderDeliveryCommand(
                [seed.SalesOrder1.Id],
                new DateOnly(2026, 9, 11),
                null,
                "delivery-2",
                [new CreateOrderDeliveryLineCommand(
                    seed.SalesOrderLine1.Id, 6m)]),
            Principal(seed.User));

        Assert.True(first.Succeeded, string.Join("; ", first.Errors ?? []));
        Assert.True(second.Succeeded, string.Join("; ", second.Errors ?? []));
        Assert.Equal(2, await db.SalesOrderDeliveries.CountAsync(
            x => x.OrderDeliveryId == first.Id));
        Assert.Equal(2, await db.SalesOrderDeliveries.CountAsync(
            x => x.SalesOrderId == seed.SalesOrder1.Id));
    }

    [Fact]
    public async Task Opportunity_traces_order_issue_and_delivery_from_an_additional_quotation()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        seed.SalesOrder1.QuotationId = null;
        var delivery = Delivery(seed, "OD-TRACE", 4m);
        var issue = GoodsIssue(seed, "GI-TRACE", 4m);
        db.AddRange(delivery.Header, delivery.Line, issue.Header, issue.Line,
            new SalesOrderQuotation { SalesOrderId = seed.SalesOrder1.Id, QuotationId = seed.Quotation1.Id, LinkedBy = seed.User.Id },
            new SalesOrderDelivery { SalesOrderId = seed.SalesOrder1.Id, OrderDeliveryId = delivery.Header.Id, LinkedBy = seed.User.Id });
        await db.SaveChangesAsync();

        var permissions = new AllowAllPermissionChecker();
        var opportunity = new OpportunityService(db, permissions, new TransactionNumberService(db), new AuditService(db));
        var page = new SOP.Pages.Opportunities.OverviewModel(db, opportunity, permissions, new UiPreferenceService(db))
        {
            Id = seed.Opportunity.Id,
            PageContext = new() { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = Principal(seed.User) } }
        };
        Assert.IsType<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>(await page.OnGetAsync());
        Assert.Contains(page.DocumentTabs.Single(tab => tab.Key == "sales-orders").Rows, row => row.Id == seed.SalesOrder1.Id);
        var issueRow = Assert.Single(page.DocumentTabs.Single(tab => tab.Key == "goods-issues").Rows, row => row.Id == issue.Header.Id);
        var deliveryRow = Assert.Single(page.DocumentTabs.Single(tab => tab.Key == "delivery-orders").Rows, row => row.Id == delivery.Header.Id);
        Assert.Equal(seed.SalesOrder1.Id, issueRow.TargetId);
        Assert.Equal(seed.SalesOrder1.Number, deliveryRow.SourceNumber);
        Assert.Equal(delivery.Header.Id, deliveryRow.PrintDeliveryId);
    }

    [Fact]
    public async Task Order_delivery_and_goods_issue_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);
        var delivery1 = Delivery(seed, "OD00001", 4m);
        var delivery2 = Delivery(seed, "OD00002", 6m);
        db.OrderDeliveries.AddRange(delivery1.Header, delivery2.Header);
        db.OrderDeliveryLines.AddRange(delivery1.Line, delivery2.Line);
        db.SalesOrderDeliveries.AddRange(
            new SalesOrderDelivery
            {
                SalesOrderId = seed.SalesOrder1.Id,
                OrderDeliveryId = delivery1.Header.Id,
                LinkedBy = seed.User.Id
            },
            new SalesOrderDelivery
            {
                SalesOrderId = seed.SalesOrder1.Id,
                OrderDeliveryId = delivery2.Header.Id,
                LinkedBy = seed.User.Id
            });
        var issue1 = GoodsIssue(seed, "GI00001", 6m);
        var issue2 = GoodsIssue(seed, "GI00002", 4m);
        db.SalesGoodsIssues.AddRange(issue1.Header, issue2.Header);
        db.SalesGoodsIssueLines.AddRange(issue1.Line, issue2.Line);
        await db.SaveChangesAsync();

        var first = await service.LinkOrderDeliveriesToGoodsIssueAsync(
            new LinkOrderDeliveriesToGoodsIssueCommand(
                issue1.Header.Id,
                [delivery1.Header.Id, delivery2.Header.Id]),
            Principal(seed.User));
        var second = await service.LinkOrderDeliveriesToGoodsIssueAsync(
            new LinkOrderDeliveriesToGoodsIssueCommand(
                issue2.Header.Id,
                [delivery2.Header.Id]),
            Principal(seed.User));

        Assert.True(first.Succeeded, string.Join("; ", first.Errors ?? []));
        Assert.True(second.Succeeded, string.Join("; ", second.Errors ?? []));
        Assert.Equal(2, await db.OrderDeliveryGoodsIssues.CountAsync(
            x => x.SalesGoodsIssueId == issue1.Header.Id));
        Assert.Equal(2, await db.OrderDeliveryGoodsIssues.CountAsync(
            x => x.OrderDeliveryId == delivery2.Header.Id));
    }

    [Fact]
    public async Task Sales_order_and_sales_payment_are_many_to_many()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var service = Flow(db);

        Assert.True((await service.LinkSalesOrdersToPaymentAsync(
            new LinkSalesOrdersToPaymentCommand(
                seed.SalesPayment1.Id,
                new Dictionary<Guid, decimal>
                {
                    [seed.SalesOrder1.Id] = 100m,
                    [seed.SalesOrder2.Id] = 100m
                }),
            Principal(seed.User))).Succeeded);
        Assert.True((await service.LinkSalesOrdersToPaymentAsync(
            new LinkSalesOrdersToPaymentCommand(
                seed.SalesPayment2.Id,
                new Dictionary<Guid, decimal>
                {
                    [seed.SalesOrder1.Id] = 75m
                }),
            Principal(seed.User))).Succeeded);

        Assert.Equal(2, await db.SalesOrderPayments.CountAsync(
            x => x.PaymentId == seed.SalesPayment1.Id));
        Assert.Equal(2, await db.SalesOrderPayments.CountAsync(
            x => x.SalesOrderId == seed.SalesOrder1.Id));
    }

    [Fact]
    public async Task Creating_documents_from_sources_persists_relation_rows()
    {
        await using var db = CreateDatabase();
        var seed = await SeedGraphAsync(db);
        var principal = Principal(seed.User);

        var purchaseRequestService = new PurchasingService(
            db,
            new AllowAllPermissionChecker(),
            new TransactionNumberService(db),
            new AuditService(db));
        var request = await purchaseRequestService.CreatePurchaseRequestAsync(
            new CreatePurchaseRequestCommand(
                seed.Branch.Id,
                seed.Department.Id,
                seed.Warehouse.Id,
                seed.Currency.Id,
                seed.User.Id,
                new DateOnly(2026, 9, 8),
                new DateOnly(2026, 9, 20),
                "SalesOrder",
                null,
                null,
                "pr-from-sales",
                [seed.SalesOrder1.Id, seed.SalesOrder2.Id]),
            principal);
        Assert.True(request.Succeeded,
            string.Join("; ", request.Errors ?? []));
        Assert.Equal(2, await db.SalesOrderPurchaseRequests.CountAsync(
            x => x.PurchaseRequestId == request.Id));

        var paymentService = new PaymentService(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new TransactionNumberService(db),
            new AuditService(db));
        var payment = await paymentService.CreateAsync(
            new CreatePaymentCommand(
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Customer.Id,
                seed.Currency.Id,
                seed.PaymentMethod.Id,
                null,
                null,
                new DateOnly(2026, 9, 8),
                new DateOnly(2026, 9, 8),
                200m,
                1m,
                null,
                null,
                "sales-payment-create",
                SalesOrderAllocations: new Dictionary<Guid, decimal>
                {
                    [seed.SalesOrder1.Id] = 100m,
                    [seed.SalesOrder2.Id] = 100m
                }),
            principal);
        Assert.True(payment.Succeeded,
            string.Join("; ", payment.Errors ?? []));
        Assert.Equal(2, await db.SalesOrderPayments.CountAsync(
            x => x.PaymentId == payment.Id));
    }

    private static DocumentFlowService Flow(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db),
        new AuditService(db));

    private static async Task<GraphSeed> SeedGraphAsync(
        ApplicationDbContext db,
        bool confirmedSalesOrders = true)
    {
        var master = await SeedMastersAsync(db);
        var supplier = new BusinessPartner
        {
            Code = "BPS0001",
            Name = "Supplier Test",
            PartnerType = "Supplier",
            IsActive = true
        };
        var product1 = Product("P0001", "Product A");
        var product2 = Product("P0002", "Product B");
        var opportunity = new Opportunity
        {
            BusinessPartnerId = master.Customer.Id,
            OwnerUserId = master.User.Id,
            CurrencyId = master.Currency.Id,
            Number = "OPP0001",
            Title = "CRM end-to-end",
            Stage = OpportunityStages.Qualified,
            Status = OpportunityStatuses.Open,
            Probability = 70,
            EstimatedValue = 1_000m,
            ExpectedCloseDate = new DateTime(2026, 10, 1),
            Source = "Test",
            LeadScore = 80,
            CreatedBy = master.User.Id,
            UpdatedBy = master.User.Id
        };
        var quotation1 = Quotation(
            opportunity, master, "QT0001", 300m);
        var quotation2 = Quotation(
            opportunity, master, "QT0002", 100m);
        var q1l1 = QuotationLine(quotation1, product1, 1, 10m);
        var q1l2 = QuotationLine(quotation1, product2, 2, 10m);
        var q2l1 = QuotationLine(quotation2, product2, 1, 10m);
        var salesOrder1 = SalesOrder(
            quotation1,
            master,
            "SO0001",
            confirmedSalesOrders
                ? SalesOrderStatuses.Confirmed
                : SalesOrderStatuses.Draft);
        var salesOrder2 = SalesOrder(
            quotation1, master, "SO0002", SalesOrderStatuses.Confirmed);
        var soLine1 = SalesOrderLine(salesOrder1, q1l1, product1, 1, 10m,
            master.Warehouse.Id);
        var soLine2 = SalesOrderLine(salesOrder2, q1l2, product2, 1, 10m,
            master.Warehouse.Id);
        var pr1 = PurchaseRequest(master, "PRQ00001");
        var pr2 = PurchaseRequest(master, "PRQ00002");
        var po1 = PurchaseOrder(master, supplier, "PO00001");
        var po2 = PurchaseOrder(master, supplier, "PO00002");
        var receipt1 = Receipt(master, supplier, po1, "GR00001");
        var receipt2 = Receipt(master, supplier, po1, "GR00002");
        var method = new PaymentMethod
        {
            Code = "PM0001",
            Name = "Transfer",
            MethodType = PaymentMethodTypes.BankTransfer,
            SupportsInbound = true,
            SupportsOutbound = true,
            IsActive = true,
            CreatedBy = master.User.Id,
            UpdatedBy = master.User.Id
        };
        var purchasePayment1 = Payment(
            master, supplier, method, "PAY00001", PaymentDirections.Outbound, 300m);
        var purchasePayment2 = Payment(
            master, supplier, method, "PAY00002", PaymentDirections.Outbound, 300m);
        var salesPayment1 = Payment(
            master, master.Customer, method, "PAY00003", PaymentDirections.Inbound, 300m);
        var salesPayment2 = Payment(
            master, master.Customer, method, "PAY00004", PaymentDirections.Inbound, 300m);

        db.BusinessPartners.Add(supplier);
        db.Products.AddRange(product1, product2);
        db.Opportunities.Add(opportunity);
        db.Quotations.AddRange(quotation1, quotation2);
        db.QuotationLines.AddRange(q1l1, q1l2, q2l1);
        db.SalesOrders.AddRange(salesOrder1, salesOrder2);
        db.SalesOrderLines.AddRange(soLine1, soLine2);
        db.PurchaseRequests.AddRange(pr1, pr2);
        db.PurchaseOrders.AddRange(po1, po2);
        db.PurchaseReceipts.AddRange(receipt1, receipt2);
        db.PaymentMethods.Add(method);
        db.Payments.AddRange(
            purchasePayment1, purchasePayment2, salesPayment1, salesPayment2);
        await db.SaveChangesAsync();

        return new GraphSeed(
            master.User,
            master.Customer,
            supplier,
            master.Currency,
            master.Branch,
            master.Department,
            master.Warehouse,
            method,
            opportunity,
            quotation1,
            quotation2,
            salesOrder1,
            salesOrder2,
            soLine1,
            soLine2,
            pr1,
            pr2,
            po1,
            po2,
            receipt1,
            receipt2,
            purchasePayment1,
            purchasePayment2,
            salesPayment1,
            salesPayment2,
            product1,
            product2);
    }

    private static async Task<MasterSeed> SeedMastersAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "crm.tester",
            Email = "crm.tester@example.test",
            FullName = "CRM Tester",
            Status = UserStatuses.Active
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            Name = "Rupiah",
            Symbol = "Rp",
            IsActive = true
        };
        var company = new Company
        {
            Code = "CMP0001",
            LegalName = "Company Test",
            DisplayName = "Company Test",
            TaxId = "010000000000001",
            BaseCurrencyId = currency.Id
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Main Branch",
            IsHeadOffice = true,
            IsActive = true
        };
        var department = new Department
        {
            CompanyId = company.Id,
            BranchId = branch.Id,
            Code = "DEP0001",
            Name = "Sales",
            IsActive = true
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            IsActive = true
        };
        var customer = new BusinessPartner
        {
            Code = "BPC0001",
            Name = "Customer Test",
            PartnerType = "Customer",
            IsActive = true
        };
        db.Users.Add(user);
        db.Currencies.Add(currency);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.Departments.Add(department);
        db.Warehouses.Add(warehouse);
        db.BusinessPartners.Add(customer);
        await db.SaveChangesAsync();
        return new MasterSeed(
            user, customer, currency, branch, department, warehouse);
    }

    private static Product Product(string code, string name) => new()
    {
        Code = code,
        Name = name,
        ProductType = "Stock",
        DefaultUom = "PCS",
        IsSellable = true,
        IsPurchasable = true,
        IsInventoryItem = true,
        IsActive = true
    };

    private static Quotation Quotation(
        Opportunity opportunity,
        MasterSeed master,
        string number,
        decimal total) => new()
    {
        OpportunityId = opportunity.Id,
        CustomerId = master.Customer.Id,
        CurrencyId = master.Currency.Id,
        CreatedBy = master.User.Id,
        Number = number,
        Status = QuotationStatuses.Accepted,
        QuotationDate = new DateTime(2026, 9, 1),
        ValidUntil = new DateTime(2026, 10, 1),
        Subtotal = total,
        GrandTotal = total,
        AcceptedAt = DateTime.UtcNow,
        AcceptedBy = master.User.Id,
        UpdatedBy = master.User.Id
    };

    private static QuotationLine QuotationLine(
        Quotation quotation,
        Product product,
        int lineNumber,
        decimal quantity) => new()
    {
        QuotationId = quotation.Id,
        ProductId = product.Id,
        LineNumber = lineNumber,
        Description = product.Name,
        Quantity = quantity,
        AcceptedQuantity = quantity,
        BaseUnitPrice = 10m,
        UnitPrice = 10m,
        LineTotal = quantity * 10m
    };

    private static SalesOrder SalesOrder(
        Quotation quotation,
        MasterSeed master,
        string number,
        string status)
    {
        var order = new SalesOrder
        {
            QuotationId = quotation.Id,
            CustomerId = master.Customer.Id,
            CurrencyId = master.Currency.Id,
            CreatedBy = master.User.Id,
            Number = number,
            Status = status,
            OrderDate = new DateTime(2026, 9, 2),
            Subtotal = 100m,
            GrandTotal = 100m,
            UpdatedBy = master.User.Id
        };
        if (status == SalesOrderStatuses.Confirmed)
        {
            order.SubmittedAt = DateTime.UtcNow;
            order.SubmittedBy = master.User.Id;
            order.ConfirmedAt = DateTime.UtcNow;
            order.ConfirmedBy = master.User.Id;
        }
        return order;
    }

    private static SalesOrderLine SalesOrderLine(
        SalesOrder order,
        QuotationLine quotationLine,
        Product product,
        int lineNumber,
        decimal quantity,
        Guid warehouseId) => new()
    {
        SalesOrderId = order.Id,
        QuotationLineId = quotationLine.Id,
        ProductId = product.Id,
        WarehouseId = warehouseId,
        LineNumber = lineNumber,
        Description = product.Name,
        Quantity = quantity,
        BaseUnitPrice = 10m,
        UnitPrice = 10m,
        LineTotal = quantity * 10m
    };

    private static PurchaseRequest PurchaseRequest(
        MasterSeed master,
        string number) => new()
    {
        Number = number,
        RequestDate = new DateOnly(2026, 9, 3),
        RequiredDate = new DateOnly(2026, 9, 20),
        RequesterUserId = master.User.Id,
        BranchId = master.Branch.Id,
        DepartmentId = master.Department.Id,
        WarehouseId = master.Warehouse.Id,
        CurrencyId = master.Currency.Id,
        Status = PurchaseRequestStatuses.Approved,
        ApprovedAt = DateTime.UtcNow,
        ApprovedBy = master.User.Id,
        CreatedBy = master.User.Id,
        UpdatedBy = master.User.Id
    };

    private static PurchaseOrder PurchaseOrder(
        MasterSeed master,
        BusinessPartner supplier,
        string number) => new()
    {
        Number = number,
        OrderDate = new DateOnly(2026, 9, 4),
        RequiredDate = new DateOnly(2026, 9, 20),
        SupplierId = supplier.Id,
        BranchId = master.Branch.Id,
        DepartmentId = master.Department.Id,
        WarehouseId = master.Warehouse.Id,
        CurrencyId = master.Currency.Id,
        Status = PurchaseOrderStatuses.Draft,
        CreatedBy = master.User.Id,
        UpdatedBy = master.User.Id
    };

    private static PurchaseReceipt Receipt(
        MasterSeed master,
        BusinessPartner supplier,
        PurchaseOrder order,
        string number) => new()
    {
        Number = number,
        ReceiptType = PurchaseReceiptTypes.Goods,
        PurchaseOrderId = order.Id,
        SupplierId = supplier.Id,
        BranchId = master.Branch.Id,
        WarehouseId = master.Warehouse.Id,
        CurrencyId = master.Currency.Id,
        ReceiptDate = new DateOnly(2026, 9, 5),
        Status = PurchaseReceiptStatuses.Posted,
        CreatedBy = master.User.Id,
        PostedAt = DateTime.UtcNow,
        PostedBy = master.User.Id
    };

    private static Payment Payment(
        MasterSeed master,
        BusinessPartner partner,
        PaymentMethod method,
        string number,
        string direction,
        decimal amount) => new()
    {
        Number = number,
        Direction = direction,
        BranchId = master.Branch.Id,
        BusinessPartnerId = partner.Id,
        CurrencyId = master.Currency.Id,
        PaymentMethodId = method.Id,
        TransactionDate = new DateOnly(2026, 9, 8),
        ValueDate = new DateOnly(2026, 9, 8),
        Amount = amount,
        Status = PaymentStatuses.Draft,
        CreatedBy = master.User.Id,
        UpdatedBy = master.User.Id
    };

    private static DeliveryState Delivery(
        GraphSeed seed,
        string number,
        decimal quantity)
    {
        var header = new OrderDelivery
        {
            Number = number,
            CustomerId = seed.Customer.Id,
            DeliveryDate = new DateOnly(2026, 9, 10),
            Status = OrderDeliveryStatuses.Ready,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        return new DeliveryState(
            header,
            new OrderDeliveryLine
            {
                OrderDeliveryId = header.Id,
                SalesOrderLineId = seed.SalesOrderLine1.Id,
                ProductId = seed.Product1.Id,
                LineNumber = 1,
                Quantity = quantity
            });
    }

    private static GoodsIssueState GoodsIssue(
        GraphSeed seed,
        string number,
        decimal quantity)
    {
        var header = new SalesGoodsIssue
        {
            SalesOrderId = seed.SalesOrder1.Id,
            CustomerId = seed.Customer.Id,
            Number = number,
            IssueDate = new DateOnly(2026, 9, 10),
            CreatedBy = seed.User.Id,
            PostedBy = seed.User.Id
        };
        return new GoodsIssueState(
            header,
            new SalesGoodsIssueLine
            {
                SalesGoodsIssueId = header.Id,
                SalesOrderLineId = seed.SalesOrderLine1.Id,
                ProductId = seed.Product1.Id,
                WarehouseId = seed.Warehouse.Id,
                LineNumber = 1,
                Quantity = quantity
            });
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed record MasterSeed(
        ApplicationUser User,
        BusinessPartner Customer,
        Currency Currency,
        Branch Branch,
        Department Department,
        Warehouse Warehouse);

    private sealed record GraphSeed(
        ApplicationUser User,
        BusinessPartner Customer,
        BusinessPartner Supplier,
        Currency Currency,
        Branch Branch,
        Department Department,
        Warehouse Warehouse,
        PaymentMethod PaymentMethod,
        Opportunity Opportunity,
        Quotation Quotation1,
        Quotation Quotation2,
        SalesOrder SalesOrder1,
        SalesOrder SalesOrder2,
        SalesOrderLine SalesOrderLine1,
        SalesOrderLine SalesOrderLine2,
        PurchaseRequest PurchaseRequest1,
        PurchaseRequest PurchaseRequest2,
        PurchaseOrder PurchaseOrder1,
        PurchaseOrder PurchaseOrder2,
        PurchaseReceipt Receipt1,
        PurchaseReceipt Receipt2,
        Payment PurchasePayment1,
        Payment PurchasePayment2,
        Payment SalesPayment1,
        Payment SalesPayment2,
        Product Product1,
        Product Product2);

    private sealed record DeliveryState(
        OrderDelivery Header,
        OrderDeliveryLine Line);

    private sealed record GoodsIssueState(
        SalesGoodsIssue Header,
        SalesGoodsIssueLine Line);
}
