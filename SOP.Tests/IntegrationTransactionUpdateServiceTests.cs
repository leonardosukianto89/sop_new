using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Persistence;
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

public sealed class IntegrationTransactionUpdateServiceTests
{
    [Fact]
    public async Task Update_payment_requires_if_match_version_and_returns_filtered_data()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var payment = SeedPayment(db, seed, version: 3);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            PaymentCommand(
                seed,
                payment.Id,
                baseVersion: 3,
                amount: 175m,
                fields: "number,amount,status"),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(4, result.Version);
        Assert.Equal("W/\"4\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("PAY-UPD-001", data["number"]);
        Assert.Equal(175m, data["amount"]);
        Assert.Equal(PaymentStatuses.Draft, data["status"]);
        Assert.False(data.ContainsKey("direction"));

        await db.Entry(payment).ReloadAsync();
        Assert.Equal(175m, payment.Amount);
        Assert.Equal(4, payment.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Payment &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_purchase_request_updates_header_and_returns_etag()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var request = SeedPurchaseRequest(db, seed, version: 2);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            PurchaseRequestCommand(
                seed,
                request.Id,
                baseVersion: 2,
                requiredDate: new DateOnly(2026, 8, 10),
                fields: "number,requiredDate,status"),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(3, result.Version);
        Assert.Equal("W/\"3\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("PRQ-UPD-001", data["number"]);
        Assert.Equal(new DateOnly(2026, 8, 10), data["requiredDate"]);
        Assert.Equal(PurchaseRequestStatuses.Draft, data["status"]);

        await db.Entry(request).ReloadAsync();
        Assert.Equal(new DateOnly(2026, 8, 10), request.RequiredDate);
        Assert.Equal(3, request.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Purchasing &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_sales_invoice_updates_header_total_and_returns_etag()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var invoice = SeedSalesInvoice(db, seed, version: 5);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            BaseCommand(
                "sales-invoices",
                invoice.Id,
                baseVersion: 5,
                fields: "number,invoiceDate,dueDate,freightAmount,totalAmount,status") with
            {
                BranchId = seed.Branch.Id,
                InvoiceDate = new DateOnly(2026, 8, 1),
                DueDate = new DateOnly(2026, 8, 31),
                FreightAmount = 20m,
                Note = "Updated Sales Invoice from Integration API test"
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PermissionResources.SalesInvoice, result.Resource);
        Assert.Equal(6, result.Version);
        Assert.Equal("W/\"6\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("SI-UPD-001", data["number"]);
        Assert.Equal(new DateOnly(2026, 8, 1), data["invoiceDate"]);
        Assert.Equal(new DateOnly(2026, 8, 31), data["dueDate"]);
        Assert.Equal(20m, data["freightAmount"]);
        Assert.Equal(343m, data["totalAmount"]);
        Assert.Equal(SalesInvoiceStatuses.Draft, data["status"]);

        await db.Entry(invoice).ReloadAsync();
        Assert.Equal(new DateOnly(2026, 8, 1), invoice.InvoiceDate);
        Assert.Equal(new DateOnly(2026, 8, 31), invoice.DueDate);
        Assert.Equal(20m, invoice.FreightAmount);
        Assert.Equal(343m, invoice.TotalAmount);
        Assert.Equal(6, invoice.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesInvoice &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_purchase_order_updates_header_total_and_returns_etag()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SeedPurchaseOrder(db, seed, version: 4);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            BaseCommand(
                "purchase-orders",
                order.Id,
                baseVersion: 4,
                fields: "number,orderDate,requiredDate,freightAmount,totalAmount,status") with
            {
                SupplierId = seed.Supplier.Id,
                BranchId = seed.Branch.Id,
                DepartmentId = seed.Department.Id,
                WarehouseId = seed.Warehouse.Id,
                CurrencyId = seed.Currency.Id,
                PaymentTermId = seed.PaymentTerm.Id,
                PurchaseOrderDate = new DateOnly(2026, 8, 2),
                RequiredDate = new DateOnly(2026, 8, 12),
                ExchangeRateSnapshot = 1m,
                FreightAmount = 25m,
                Note = "Updated Purchase Order from Integration API test"
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PermissionResources.Purchasing, result.Resource);
        Assert.Equal(5, result.Version);
        Assert.Equal("W/\"5\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("PO-UPD-001", data["number"]);
        Assert.Equal(new DateOnly(2026, 8, 2), data["orderDate"]);
        Assert.Equal(new DateOnly(2026, 8, 12), data["requiredDate"]);
        Assert.Equal(25m, data["freightAmount"]);
        Assert.Equal(1125m, data["totalAmount"]);
        Assert.Equal(PurchaseOrderStatuses.Draft, data["status"]);

        await db.Entry(order).ReloadAsync();
        Assert.Equal(new DateOnly(2026, 8, 2), order.OrderDate);
        Assert.Equal(new DateOnly(2026, 8, 12), order.RequiredDate);
        Assert.Equal(25m, order.FreightAmount);
        Assert.Equal(1125m, order.TotalAmount);
        Assert.Equal(5, order.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Purchasing &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_supplier_invoice_updates_header_total_and_returns_etag()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var invoice = SeedSupplierInvoice(db, seed, version: 6);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            BaseCommand(
                "supplier-invoices",
                invoice.Id,
                baseVersion: 6,
                fields: "number,supplierInvoiceNumber,invoiceDate,dueDate,freightAmount,totalAmount,status") with
            {
                SupplierInvoiceNumber = "SUP-INV-UPD-002",
                InvoiceDate = new DateOnly(2026, 8, 3),
                DueDate = new DateOnly(2026, 9, 2),
                FreightAmount = 30m,
                Note = "Updated Supplier Invoice from Integration API test"
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PermissionResources.Purchasing, result.Resource);
        Assert.Equal(7, result.Version);
        Assert.Equal("W/\"7\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("API-UPD-001", data["number"]);
        Assert.Equal("SUP-INV-UPD-002", data["supplierInvoiceNumber"]);
        Assert.Equal(new DateOnly(2026, 8, 3), data["invoiceDate"]);
        Assert.Equal(new DateOnly(2026, 9, 2), data["dueDate"]);
        Assert.Equal(30m, data["freightAmount"]);
        Assert.Equal(1_130m, data["totalAmount"]);
        Assert.Equal(SupplierInvoiceStatuses.Draft, data["status"]);

        await db.Entry(invoice).ReloadAsync();
        Assert.Equal("SUP-INV-UPD-002", invoice.SupplierInvoiceNumber);
        Assert.Equal(new DateOnly(2026, 8, 3), invoice.InvoiceDate);
        Assert.Equal(new DateOnly(2026, 9, 2), invoice.DueDate);
        Assert.Equal(30m, invoice.FreightAmount);
        Assert.Equal(1_130m, invoice.TotalAmount);
        Assert.Equal(7, invoice.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Purchasing &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_quotation_updates_draft_header_and_returns_etag()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var opportunity = SeedOpportunity(db, seed);
        var quotation = SeedQuotation(
            db,
            seed,
            opportunity,
            QuotationStatuses.Draft,
            version: 3);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            BaseCommand(
                "quotations",
                quotation.Id,
                baseVersion: 3,
                fields: "number,quotationDate,validUntil,exchangeRate,notes,status") with
            {
                OpportunityId = opportunity.Id,
                BusinessPartnerId = seed.Partner.Id,
                CurrencyId = seed.Currency.Id,
                QuotationDate = new DateTime(2026, 8, 4),
                ValidUntil = new DateTime(2026, 9, 4),
                ExchangeRate = 1.25m,
                Notes = "Updated Quotation from Integration API test",
                TermsAndConditions = "Updated terms"
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PermissionResources.Quotation, result.Resource);
        Assert.Equal(4, result.Version);
        Assert.Equal("W/\"4\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("QUO-UPD-001", data["number"]);
        Assert.Equal(new DateTime(2026, 8, 4), data["quotationDate"]);
        Assert.Equal(new DateTime(2026, 9, 4), data["validUntil"]);
        Assert.Equal(1.25m, data["exchangeRate"]);
        Assert.Equal("Updated Quotation from Integration API test", data["notes"]);
        Assert.Equal(QuotationStatuses.Draft, data["status"]);

        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(new DateTime(2026, 8, 4), quotation.QuotationDate);
        Assert.Equal(new DateTime(2026, 9, 4), quotation.ValidUntil);
        Assert.Equal(1.25m, quotation.ExchangeRate);
        Assert.Equal("Updated Quotation from Integration API test", quotation.Notes);
        Assert.Equal("Updated terms", quotation.TermsAndConditions);
        Assert.Equal(4, quotation.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Quotation &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_sales_order_updates_draft_header_and_returns_etag()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var opportunity = SeedOpportunity(db, seed);
        var quotation = SeedQuotation(
            db,
            seed,
            opportunity,
            QuotationStatuses.Accepted,
            version: 2);
        var order = SeedSalesOrder(db, seed, quotation, version: 7);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            BaseCommand(
                "sales-orders",
                order.Id,
                baseVersion: 7,
                fields: "number,orderDate,exchangeRate,notes,status") with
            {
                QuotationId = quotation.Id,
                BusinessPartnerId = seed.Partner.Id,
                CurrencyId = seed.Currency.Id,
                OrderDate = new DateTime(2026, 8, 5),
                ExchangeRate = 1.35m,
                Notes = "Updated Sales Order from Integration API test"
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(PermissionResources.SalesOrder, result.Resource);
        Assert.Equal(8, result.Version);
        Assert.Equal("W/\"8\"", result.Payload!["etag"]);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("SO-UPD-001", data["number"]);
        Assert.Equal(new DateTime(2026, 8, 5), data["orderDate"]);
        Assert.Equal(1.35m, data["exchangeRate"]);
        Assert.Equal("Updated Sales Order from Integration API test", data["notes"]);
        Assert.Equal(SalesOrderStatuses.Draft, data["status"]);

        await db.Entry(order).ReloadAsync();
        Assert.Equal(new DateTime(2026, 8, 5), order.OrderDate);
        Assert.Equal(1.35m, order.ExchangeRate);
        Assert.Equal("Updated Sales Order from Integration API test", order.Notes);
        Assert.Equal(8, order.Version);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesOrder &&
            x.Action == "UPDATE"));
    }

    [Fact]
    public async Task Update_returns_409_with_current_version_when_stale()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var payment = SeedPayment(db, seed, version: 9);
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            PaymentCommand(
                seed,
                payment.Id,
                baseVersion: 8,
                amount: 175m,
                fields: null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Equal(409, result.StatusCode);
        Assert.Equal("stale_update", result.ErrorCode);
        Assert.Equal(9, result.Version);
        Assert.Contains("Version saat ini 9", result.ErrorMessage);
    }

    [Fact]
    public async Task Update_rejects_non_draft_documents()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var request = SeedPurchaseRequest(db, seed, version: 2);
        request.Status = PurchaseRequestStatuses.PendingApproval;
        request.SubmittedAt = DateTime.UtcNow;
        request.SubmittedBy = seed.User.Id;
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.UpdateAsync(
            PurchaseRequestCommand(
                seed,
                request.Id,
                baseVersion: 2,
                requiredDate: new DateOnly(2026, 8, 10),
                fields: null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Equal(422, result.StatusCode);
        Assert.Equal("business_rule_failed", result.ErrorCode);
    }

    private static IntegrationTransactionUpdateService Service(
        ApplicationDbContext db)
    {
        var permission = new AllowAllPermissionChecker();
        return new IntegrationTransactionUpdateService(
            db,
            permission,
            new AuditService(db),
            new IntegrationTransactionReadService(
                db,
                permission,
                new FieldAccessService(db)));
    }

    private static IntegrationTransactionUpdateCommand PaymentCommand(
        SeedState seed,
        Guid id,
        long baseVersion,
        decimal amount,
        string? fields) =>
        new(
            "payments",
            id,
            baseVersion,
            fields,
            PaymentDirections.Inbound,
            seed.Branch.Id,
            seed.Partner.Id,
            seed.Currency.Id,
            seed.PaymentMethod.Id,
            null,
            null,
            new DateOnly(2026, 7, 29),
            new DateOnly(2026, 7, 29),
            amount,
            1m,
            "PAY-REF-UPDATED",
            "Updated from Integration API test",
            null,
            null,
            null,
            null,
            null,
            null,
            null);

    private static IntegrationTransactionUpdateCommand PurchaseRequestCommand(
        SeedState seed,
        Guid id,
        long baseVersion,
        DateOnly requiredDate,
        string? fields) =>
        new(
            "purchase-requests",
            id,
            baseVersion,
            fields,
            null,
            seed.Branch.Id,
            null,
            seed.Currency.Id,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            "Updated from Integration API test",
            seed.Department.Id,
            seed.Warehouse.Id,
            seed.User.Id,
            new DateOnly(2026, 7, 29),
            requiredDate,
            "Manual",
            "API-PR-UPD-001");

    private static IntegrationTransactionUpdateCommand BaseCommand(
        string documentType,
        Guid id,
        long baseVersion,
        string? fields) =>
        new(
            documentType,
            id,
            baseVersion,
            fields,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);

    private static Payment SeedPayment(
        ApplicationDbContext db,
        SeedState seed,
        long version)
    {
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Number = "PAY-UPD-001",
            Direction = PaymentDirections.Inbound,
            BranchId = seed.Branch.Id,
            BusinessPartnerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id,
            PaymentMethodId = seed.PaymentMethod.Id,
            TransactionDate = new DateOnly(2026, 7, 29),
            ValueDate = new DateOnly(2026, 7, 29),
            Amount = 100m,
            ExchangeRateSnapshot = 1m,
            Status = PaymentStatuses.Draft,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.Payments.Add(payment);
        return payment;
    }

    private static PurchaseRequest SeedPurchaseRequest(
        ApplicationDbContext db,
        SeedState seed,
        long version)
    {
        var request = new PurchaseRequest
        {
            Id = Guid.NewGuid(),
            Number = "PRQ-UPD-001",
            RevisionNo = 0,
            BranchId = seed.Branch.Id,
            DepartmentId = seed.Department.Id,
            WarehouseId = seed.Warehouse.Id,
            CurrencyId = seed.Currency.Id,
            RequesterUserId = seed.User.Id,
            RequestDate = new DateOnly(2026, 7, 29),
            RequiredDate = new DateOnly(2026, 8, 5),
            Status = PurchaseRequestStatuses.Draft,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.PurchaseRequests.Add(request);
        return request;
    }

    private static PurchaseOrder SeedPurchaseOrder(
        ApplicationDbContext db,
        SeedState seed,
        long version)
    {
        var order = new PurchaseOrder
        {
            Id = Guid.NewGuid(),
            Number = "PO-UPD-001",
            BranchId = seed.Branch.Id,
            DepartmentId = seed.Department.Id,
            WarehouseId = seed.Warehouse.Id,
            SupplierId = seed.Supplier.Id,
            CurrencyId = seed.Currency.Id,
            PaymentTermId = seed.PaymentTerm.Id,
            OrderDate = new DateOnly(2026, 7, 30),
            RequiredDate = new DateOnly(2026, 8, 9),
            ExchangeRateSnapshot = 1m,
            SubtotalAmount = 1_000m,
            DiscountAmount = 0m,
            TaxAmount = 100m,
            FreightAmount = 0m,
            TotalAmount = 1_100m,
            Status = PurchaseOrderStatuses.Draft,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.PurchaseOrders.Add(order);
        return order;
    }

    private static SalesInvoice SeedSalesInvoice(
        ApplicationDbContext db,
        SeedState seed,
        long version)
    {
        var invoice = new SalesInvoice
        {
            Id = Guid.NewGuid(),
            Number = "SI-UPD-001",
            BranchId = seed.Branch.Id,
            CustomerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id,
            InvoiceDate = new DateOnly(2026, 7, 31),
            DueDate = new DateOnly(2026, 8, 30),
            SubtotalAmount = 300m,
            DiscountAmount = 10m,
            TaxAmount = 33m,
            FreightAmount = 0m,
            TotalAmount = 323m,
            Status = SalesInvoiceStatuses.Draft,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.SalesInvoices.Add(invoice);
        return invoice;
    }

    private static SupplierInvoice SeedSupplierInvoice(
        ApplicationDbContext db,
        SeedState seed,
        long version)
    {
        var order = new PurchaseOrder
        {
            Id = Guid.NewGuid(),
            Number = "PO-SUP-INV-UPD",
            BranchId = seed.Branch.Id,
            DepartmentId = seed.Department.Id,
            WarehouseId = seed.Warehouse.Id,
            SupplierId = seed.Supplier.Id,
            CurrencyId = seed.Currency.Id,
            PaymentTermId = seed.PaymentTerm.Id,
            OrderDate = new DateOnly(2026, 7, 30),
            RequiredDate = new DateOnly(2026, 8, 9),
            ExchangeRateSnapshot = 1m,
            SubtotalAmount = 1_000m,
            TaxAmount = 100m,
            TotalAmount = 1_100m,
            Status = PurchaseOrderStatuses.Received,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        var invoice = new SupplierInvoice
        {
            Id = Guid.NewGuid(),
            Number = "API-UPD-001",
            SupplierInvoiceNumber = "SUP-INV-UPD-001",
            SupplierId = seed.Supplier.Id,
            BranchId = seed.Branch.Id,
            PurchaseOrderId = order.Id,
            CurrencyId = seed.Currency.Id,
            InvoiceDate = new DateOnly(2026, 8, 1),
            DueDate = new DateOnly(2026, 8, 31),
            SubtotalAmount = 1_000m,
            TaxAmount = 100m,
            FreightAmount = 0m,
            TotalAmount = 1_100m,
            Status = SupplierInvoiceStatuses.Draft,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.PurchaseOrders.Add(order);
        db.SupplierInvoices.Add(invoice);
        return invoice;
    }

    private static Opportunity SeedOpportunity(
        ApplicationDbContext db,
        SeedState seed)
    {
        var opportunity = new Opportunity
        {
            Id = Guid.NewGuid(),
            Number = "OPP-UPD-001",
            Title = "Integration Update Opportunity",
            BusinessPartnerId = seed.Partner.Id,
            OwnerUserId = seed.User.Id,
            CurrencyId = seed.Currency.Id,
            Stage = OpportunityStages.Qualified,
            Status = OpportunityStatuses.Open,
            Probability = 60,
            EstimatedValue = 1_000m,
            ExpectedCloseDate = new DateTime(2099, 12, 31),
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        db.Opportunities.Add(opportunity);
        return opportunity;
    }

    private static Quotation SeedQuotation(
        ApplicationDbContext db,
        SeedState seed,
        Opportunity opportunity,
        string status,
        long version)
    {
        var quotation = new Quotation
        {
            Id = Guid.NewGuid(),
            OpportunityId = opportunity.Id,
            CustomerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id,
            CreatedBy = seed.User.Id,
            Number = "QUO-UPD-001",
            Status = status,
            RevisionNumber = 1,
            QuotationDate = new DateTime(2026, 7, 30),
            ValidUntil = new DateTime(2099, 12, 31),
            ExchangeRate = 1m,
            Subtotal = 0m,
            HeaderDiscountAmount = 0m,
            TaxAmount = 0m,
            GrandTotal = 0m,
            AcceptedAt = status == QuotationStatuses.Accepted
                ? DateTime.UtcNow
                : null,
            AcceptedBy = status == QuotationStatuses.Accepted
                ? seed.User.Id
                : null,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.Quotations.Add(quotation);
        return quotation;
    }

    private static SalesOrder SeedSalesOrder(
        ApplicationDbContext db,
        SeedState seed,
        Quotation quotation,
        long version)
    {
        var order = new SalesOrder
        {
            Id = Guid.NewGuid(),
            QuotationId = quotation.Id,
            CustomerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id,
            CreatedBy = seed.User.Id,
            SalesPriceListId = quotation.SalesPriceListId,
            PaymentTermId = quotation.PaymentTermId,
            Number = "SO-UPD-001",
            Status = SalesOrderStatuses.Draft,
            OrderDate = new DateTime(2026, 7, 31),
            ExchangeRate = 1m,
            Subtotal = 0m,
            HeaderDiscountAmount = 0m,
            TaxAmount = 0m,
            GrandTotal = 0m,
            UpdatedBy = seed.User.Id,
            Version = version
        };
        db.SalesOrders.Add(order);
        return order;
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "integration-update",
            NormalizedUserName = "INTEGRATION-UPDATE",
            Email = "integration-update@example.test",
            NormalizedEmail = "INTEGRATION-UPDATE@EXAMPLE.TEST",
            EmailCanonical = "integration-update@example.test",
            FullName = "Integration Update",
            Status = UserStatuses.Active
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            IsoNumericCode = "360",
            Name = "Rupiah",
            Symbol = "Rp",
            MinorUnitDigits = 2,
            RoundingIncrement = 0.01m,
            SymbolPosition = CurrencySymbolPositions.Before,
            IsIsoCurrency = true,
            IsSalesEnabled = true,
            IsPurchaseEnabled = true,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var company = new Company
        {
            Code = "CMP0001",
            LegalName = "Demo Company",
            DisplayName = "Demo Company",
            TaxId = "010000000000000",
            BaseCurrencyId = currency.Id
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Head Office",
            IsHeadOffice = true,
            IsActive = true
        };
        var department = new Department
        {
            CompanyId = company.Id,
            BranchId = branch.Id,
            Code = "DP0001",
            Name = "Purchasing",
            IsActive = true
        };
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            IsActive = true
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Customer Test",
            PartnerType = "Customer",
            IsActive = true
        };
        var supplier = new BusinessPartner
        {
            Code = "BP0002",
            Name = "Supplier Test",
            PartnerType = "Supplier",
            IsActive = true
        };
        var paymentMethod = new PaymentMethod
        {
            Code = "PM0001",
            Name = "Cash",
            MethodType = PaymentMethodTypes.Cash,
            SupportsInbound = true,
            SupportsOutbound = true,
            RequiresBankAccount = false,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var paymentTerm = new PaymentTerm
        {
            Code = "PTM0001",
            Name = "Net 30",
            AppliesTo = PaymentTermAppliesTo.Purchase,
            BusinessDayAdjustment = PaymentTermBusinessDayAdjustments.NextBusinessDay,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var paymentTermLine = new PaymentTermLine
        {
            PaymentTermId = paymentTerm.Id,
            SequenceNo = 1,
            Percentage = 100m,
            DueBasis = PaymentTermDueBases.InvoiceDate,
            DueDays = 30,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.Users.Add(user);
        db.Currencies.Add(currency);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.Departments.Add(department);
        db.Warehouses.Add(warehouse);
        db.BusinessPartners.Add(partner);
        db.BusinessPartners.Add(supplier);
        db.PaymentMethods.Add(paymentMethod);
        db.PaymentTerms.Add(paymentTerm);
        db.PaymentTermLines.Add(paymentTermLine);
        await db.SaveChangesAsync();
        return new SeedState(
            user,
            branch,
            department,
            warehouse,
            partner,
            supplier,
            currency,
            paymentMethod,
            paymentTerm);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName!)
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser User,
        Branch Branch,
        Department Department,
        Warehouse Warehouse,
        BusinessPartner Partner,
        BusinessPartner Supplier,
        Currency Currency,
        PaymentMethod PaymentMethod,
        PaymentTerm PaymentTerm);
}
