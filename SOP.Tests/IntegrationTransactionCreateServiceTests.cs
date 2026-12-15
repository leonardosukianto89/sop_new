using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Finance;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed class IntegrationTransactionCreateServiceTests
{
    [Fact]
    public async Task Create_payment_runs_domain_service_and_returns_field_filtered_data()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "payments",
                "create-payment-api-001",
                "number,status",
                PaymentDirections.Inbound,
                seed.Branch.Id,
                seed.Partner.Id,
                seed.Currency.Id,
                seed.PaymentMethod.Id,
                null,
                null,
                new DateOnly(2026, 7, 29),
                new DateOnly(2026, 7, 29),
                125m,
                1m,
                "API-PAY-001",
                "Created from Integration API test",
                null,
                null,
                null,
                null,
                null,
                null,
                null),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.Payment, result.Resource);
        Assert.Equal("PAY00001", result.Number);
        Assert.Equal(1, result.Version);
        Assert.NotNull(result.Payload);
        Assert.Equal("W/\"1\"", result.Payload!["etag"]);

        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload["data"]);
        Assert.Equal("PAY00001", data["number"]);
        Assert.Equal(PaymentStatuses.Draft, data["status"]);
        Assert.False(data.ContainsKey("amount"));
        Assert.Equal(1, await db.Payments.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Payment &&
            x.Action == "CREATE"));
    }

    [Fact]
    public async Task Create_purchase_request_runs_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "purchase-requests",
                "create-pr-api-001",
                "number,status,requestDate",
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
                "Created from Integration API test",
                seed.Department.Id,
                seed.Warehouse.Id,
                seed.User.Id,
                new DateOnly(2026, 7, 29),
                new DateOnly(2026, 8, 5),
                "Manual",
                "API-PR-001"),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.Purchasing, result.Resource);
        Assert.Equal("PRQ00001", result.Number);
        Assert.Equal(1, result.Version);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("PRQ00001", data["number"]);
        Assert.Equal(PurchaseRequestStatuses.Draft, data["status"]);
        Assert.Equal(new DateOnly(2026, 7, 29), data["requestDate"]);
        Assert.Equal(1, await db.PurchaseRequests.CountAsync(x => x.Number == "PRQ00001"));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Purchasing &&
            x.Action == "CREATE"));
    }

    [Fact]
    public async Task Create_purchase_order_runs_purchasing_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            BaseCommand(
                "purchase-orders",
                "create-po-api-001",
                "number,status,totalAmount,line.orderedQuantity,line.unitPrice") with
            {
                PurchaseRequestId = seed.ApprovedPurchaseRequest.Id,
                SupplierId = seed.Supplier.Id,
                PaymentTermId = seed.PaymentTerm.Id,
                PurchaseOrderDate = new DateOnly(2026, 7, 30),
                RequiredDate = new DateOnly(2026, 8, 6),
                ExchangeRateSnapshot = 1m,
                FreightAmount = 12.5m,
                Quantities = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseRequestLine.Id] = 4m
                },
                UnitPrices = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseRequestLine.Id] = 125m
                },
                DiscountAmounts = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseRequestLine.Id] = 10m
                },
                TaxAmounts = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseRequestLine.Id] = 53.9m
                }
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.Purchasing, result.Resource);
        Assert.Equal("PO00001", result.Number);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("PO00001", data["number"]);
        Assert.Equal(PurchaseOrderStatuses.Draft, data["status"]);
        Assert.Equal(556.4m, data["totalAmount"]);
        var lines = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(
            data["lines"]);
        var line = Assert.Single(lines);
        Assert.Equal(4m, line["orderedQuantity"]);
        Assert.Equal(125m, line["unitPrice"]);
        Assert.Equal(1, await db.PurchaseOrders.CountAsync(x => x.Number == "PO00001"));
        Assert.Equal(4m, await db.PurchaseRequestLines
            .Where(x => x.Id == seed.ApprovedPurchaseRequestLine.Id)
            .Select(x => x.SourcedQuantity)
            .SingleAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Purchasing &&
            x.Action == "CREATE"));
    }

    [Fact]
    public async Task Create_purchase_receipt_runs_purchasing_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            BaseCommand(
                "purchase-receipts",
                "create-gr-api-001",
                "number,status,totalAmount,line.acceptedQuantity,line.rejectedQuantity") with
            {
                PurchaseOrderId = seed.ApprovedPurchaseOrder.Id,
                ReceiptType = PurchaseReceiptTypes.Goods,
                ReceiptDate = new DateOnly(2026, 7, 31),
                Quantities = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseOrderLine.Id] = 5m
                },
                UnitCosts = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseOrderLine.Id] = 100m
                },
                RejectedQuantities = new Dictionary<Guid, decimal>
                {
                    [seed.ApprovedPurchaseOrderLine.Id] = 1m
                }
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.Purchasing, result.Resource);
        Assert.Equal("GR00001", result.Number);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("GR00001", data["number"]);
        Assert.Equal(PurchaseReceiptStatuses.Posted, data["status"]);
        Assert.Equal(400m, data["totalAmount"]);
        var lines = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(
            data["lines"]);
        var line = Assert.Single(lines);
        Assert.Equal(4m, line["acceptedQuantity"]);
        Assert.Equal(1m, line["rejectedQuantity"]);
        Assert.Equal(1, await db.PurchaseReceipts.CountAsync());
        Assert.Equal(4m, await db.PurchaseOrderLines
            .Where(x => x.Id == seed.ApprovedPurchaseOrderLine.Id)
            .Select(x => x.ReceivedQuantity)
            .SingleAsync());
        Assert.Equal(PurchaseOrderStatuses.PartiallyReceived, await db.PurchaseOrders
            .Where(x => x.Id == seed.ApprovedPurchaseOrder.Id)
            .Select(x => x.Status)
            .SingleAsync());
    }

    [Fact]
    public async Task Create_supplier_invoice_runs_purchasing_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            BaseCommand(
                "supplier-invoices",
                "create-supplier-invoice-api-001",
                "number,status,totalAmount,line.invoicedQuantity,line.unitPrice") with
            {
                PurchaseOrderId = seed.ReceivedPurchaseOrder.Id,
                SupplierInvoiceNumber = "SUP-INV-API-001",
                InvoiceDate = new DateOnly(2026, 8, 1),
                DueDate = new DateOnly(2026, 8, 31),
                FreightAmount = 10m,
                Quantities = new Dictionary<Guid, decimal>
                {
                    [seed.ReceivedPurchaseOrderLine.Id] = 3m
                },
                UnitPrices = new Dictionary<Guid, decimal>
                {
                    [seed.ReceivedPurchaseOrderLine.Id] = 100m
                },
                TaxAmounts = new Dictionary<Guid, decimal>
                {
                    [seed.ReceivedPurchaseOrderLine.Id] = 33m
                }
            },
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.Purchasing, result.Resource);
        Assert.Equal("API00001", result.Number);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("API00001", data["number"]);
        Assert.Equal(SupplierInvoiceStatuses.Matched, data["status"]);
        Assert.Equal(343m, data["totalAmount"]);
        var lines = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(
            data["lines"]);
        var line = Assert.Single(lines);
        Assert.Equal(3m, line["invoicedQuantity"]);
        Assert.Equal(100m, line["unitPrice"]);
        Assert.Equal(1, await db.SupplierInvoices.CountAsync());
        Assert.Equal(1, await db.SupplierInvoiceLines.CountAsync());
        Assert.Equal(1, await db.ThreeWayMatches.CountAsync());
        Assert.Equal(3m, await db.PurchaseOrderLines
            .Where(x => x.Id == seed.ReceivedPurchaseOrderLine.Id)
            .Select(x => x.InvoicedQuantity)
            .SingleAsync());
    }

    [Fact]
    public async Task Create_quotation_runs_sales_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "quotations",
                "create-quotation-api-001",
                "number,status,quotationDate",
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
                "Created from Integration API test",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                seed.Opportunity.Id,
                seed.PriceList.Id,
                seed.PaymentTerm.Id,
                new DateTime(2026, 7, 29),
                new DateTime(2026, 12, 31),
                1m,
                "Quotation note from API",
                "Term from API"),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.Quotation, result.Resource);
        Assert.Equal("QT0001", result.Number);
        Assert.Equal(1, result.Version);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("QT0001", data["number"]);
        Assert.Equal(QuotationStatuses.Draft, data["status"]);
        Assert.Equal(new DateTime(2026, 7, 29), data["quotationDate"]);
        Assert.Equal(2, await db.Quotations.CountAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Quotation &&
            x.Action == "CREATE"));
    }

    [Fact]
    public async Task Create_sales_order_runs_sales_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "sales-orders",
                "create-sales-order-api-001",
                "number,status,grandTotal,line.quantity",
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
                "Created from Integration API test",
                null,
                seed.Warehouse.Id,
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
                seed.AcceptedQuotation.Id,
                new DateTime(2026, 7, 30),
                new Dictionary<Guid, decimal>
                {
                    [seed.AcceptedQuotationLine.Id] = 2m
                }),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.SalesOrder, result.Resource);
        Assert.Equal("SO0001", result.Number);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("SO0001", data["number"]);
        Assert.Equal(SalesOrderStatuses.Draft, data["status"]);
        Assert.Equal(222m, data["grandTotal"]);
        var lines = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(
            data["lines"]);
        Assert.Equal(2m, Assert.Single(lines)["quantity"]);
        Assert.Equal(1, await db.SalesOrders.CountAsync(x => x.Number == "SO0001"));
        Assert.Equal(1, await db.SalesOrderLines.CountAsync(x =>
            x.SalesOrderId == result.Id!.Value));
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesOrder &&
            x.Action == "CREATE_FROM_QUOTATION"));
    }

    [Fact]
    public async Task Create_sales_invoice_runs_sales_domain_service()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "sales-invoices",
                "create-sales-invoice-api-001",
                "number,status,totalAmount,line.quantity,line.salesOrderLineId",
                null,
                seed.Branch.Id,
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
                "Created from Integration API test",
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
                "Sales invoice note from API",
                null,
                null,
                null,
                new Dictionary<Guid, decimal>
                {
                    [seed.ConfirmedSalesOrderLine.Id] = 2m
                },
                new DateOnly(2026, 7, 31),
                new DateOnly(2026, 8, 30),
                5m),
            Principal(seed.User));

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(201, result.StatusCode);
        Assert.Equal(PermissionResources.SalesInvoice, result.Resource);
        Assert.Equal("SI00001", result.Number);
        Assert.Equal(1, result.Version);
        var data = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(
            result.Payload!["data"]);
        Assert.Equal("SI00001", data["number"]);
        Assert.Equal(SalesInvoiceStatuses.Draft, data["status"]);
        Assert.Equal(227m, data["totalAmount"]);
        var lines = Assert.IsAssignableFrom<IReadOnlyList<Dictionary<string, object?>>>(
            data["lines"]);
        var line = Assert.Single(lines);
        Assert.Equal(seed.ConfirmedSalesOrderLine.Id, line["salesOrderLineId"]);
        Assert.Equal(2m, line["quantity"]);
        Assert.Equal(1, await db.SalesInvoices.CountAsync());
        Assert.Equal(1, await db.SalesInvoiceLines.CountAsync());
        Assert.Equal(2m, await db.SalesOrderLines
            .Where(x => x.Id == seed.ConfirmedSalesOrderLine.Id)
            .Select(x => x.InvoicedQuantity)
            .SingleAsync());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesInvoice &&
            x.Action == "CREATE_FROM_SALES_ORDER"));
    }

    [Fact]
    public async Task Create_requires_document_specific_required_fields()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "payments",
                "create-invalid-payment",
                null,
                PaymentDirections.Inbound,
                null,
                null,
                seed.Currency.Id,
                seed.PaymentMethod.Id,
                null,
                null,
                new DateOnly(2026, 7, 29),
                new DateOnly(2026, 7, 29),
                125m,
                1m,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal("invalid_request", result.ErrorCode);
        Assert.Contains("branchId", result.ErrorMessage);
    }

    [Fact]
    public async Task Create_rejects_unsupported_document_type()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            new IntegrationTransactionCreateCommand(
                "stock-transfers",
                "create-stock-transfer-api-001",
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
                null,
                null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Equal(404, result.StatusCode);
        Assert.Equal("unsupported_document_type", result.ErrorCode);
    }

    private static IntegrationTransactionCreateService Service(
        ApplicationDbContext db)
    {
        var permission = new AllowAllPermissionChecker();
        var numberService = new TransactionNumberService(db);
        var audit = new AuditService(db);
        return new IntegrationTransactionCreateService(
            db,
            new PaymentService(
                db,
                permission,
                new MasterCodeService(db),
                numberService,
                audit),
            new PurchasingService(db, permission, numberService, audit),
            new QuotationService(db, permission, numberService, audit),
            new SalesOrderService(db, permission, numberService, audit),
            new SalesInvoiceService(db, permission, numberService, audit),
            new IntegrationTransactionReadService(
                db,
                permission,
                new FieldAccessService(db)));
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
            UserName = "integration-create",
            NormalizedUserName = "INTEGRATION-CREATE",
            Email = "integration-create@example.test",
            NormalizedEmail = "INTEGRATION-CREATE@EXAMPLE.TEST",
            EmailCanonical = "integration-create@example.test",
            FullName = "Integration Create",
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
            AppliesTo = PaymentTermAppliesTo.Sales,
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
        var priceList = new SalesPriceList
        {
            Code = "SPL0001",
            Name = "Sales Price",
            CurrencyId = currency.Id,
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var opportunity = new Opportunity
        {
            BusinessPartnerId = partner.Id,
            OwnerUserId = user.Id,
            CurrencyId = currency.Id,
            Number = "OPP0001",
            Title = "Qualified opportunity",
            Stage = OpportunityStages.Qualified,
            Status = OpportunityStatuses.Open,
            Probability = 70,
            EstimatedValue = 5_000_000m,
            ExpectedCloseDate = new DateTime(2026, 8, 15),
            Source = "Manual",
            LeadScore = 70,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var category = new UomCategory
        {
            Code = "UOMCAT",
            Name = "Unit"
        };
        var uom = new UnitOfMeasure
        {
            UomCategoryId = category.Id,
            Code = "PCS",
            Name = "Pieces",
            Symbol = "pcs",
            IsReferenceUom = true,
            FactorToReference = 1m,
            IsActive = true
        };
        var product = new Product
        {
            Code = "PR0001",
            Name = "Sellable Item",
            ProductType = "Stock",
            DefaultUom = "PCS",
            UnitPrice = 100m,
            IsSellable = true,
            IsPurchasable = true,
            IsInventoryItem = true,
            IsActive = true
        };
        var approvedPurchaseRequest = new PurchaseRequest
        {
            Number = "PRQ-APPROVED",
            RequestDate = new DateOnly(2026, 7, 29),
            RequiredDate = new DateOnly(2026, 8, 5),
            RequesterUserId = user.Id,
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            EstimatedTotal = 1_000m,
            Status = PurchaseRequestStatuses.Approved,
            SourceType = "Manual",
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var approvedPurchaseRequestLine = new PurchaseRequestLine
        {
            PurchaseRequestId = approvedPurchaseRequest.Id,
            LineNumber = 1,
            ProductId = product.Id,
            NeedType = PurchaseNeedTypes.Stock,
            Uom = "PCS",
            RequestedQuantity = 10m,
            RequiredDate = new DateOnly(2026, 8, 5),
            SuggestedSupplierId = supplier.Id,
            EstimatedUnitPrice = 100m,
            CreatedBy = user.Id
        };
        var approvedPurchaseOrder = new PurchaseOrder
        {
            Number = "PO-APPROVED",
            OrderDate = new DateOnly(2026, 7, 29),
            RequiredDate = new DateOnly(2026, 8, 5),
            SupplierId = supplier.Id,
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            PaymentTermId = paymentTerm.Id,
            ExchangeRateSnapshot = 1m,
            SubtotalAmount = 1_000m,
            TotalAmount = 1_000m,
            Status = PurchaseOrderStatuses.Approved,
            ApprovedAt = new DateTime(2026, 7, 29, 10, 0, 0),
            ApprovedBy = user.Id,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var approvedPurchaseOrderLine = new PurchaseOrderLine
        {
            PurchaseOrderId = approvedPurchaseOrder.Id,
            LineNumber = 1,
            ProductId = product.Id,
            NeedType = PurchaseNeedTypes.Stock,
            Uom = "PCS",
            OrderedQuantity = 10m,
            UnitPrice = 100m,
            LineTotal = 1_000m,
            CreatedBy = user.Id
        };
        var receivedPurchaseOrder = new PurchaseOrder
        {
            Number = "PO-RECEIVED",
            OrderDate = new DateOnly(2026, 7, 29),
            RequiredDate = new DateOnly(2026, 8, 5),
            SupplierId = supplier.Id,
            BranchId = branch.Id,
            DepartmentId = department.Id,
            WarehouseId = warehouse.Id,
            CurrencyId = currency.Id,
            PaymentTermId = paymentTerm.Id,
            ExchangeRateSnapshot = 1m,
            SubtotalAmount = 1_000m,
            TotalAmount = 1_000m,
            ReceivedAmount = 1_000m,
            Status = PurchaseOrderStatuses.Received,
            ApprovedAt = new DateTime(2026, 7, 29, 10, 0, 0),
            ApprovedBy = user.Id,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        var receivedPurchaseOrderLine = new PurchaseOrderLine
        {
            PurchaseOrderId = receivedPurchaseOrder.Id,
            LineNumber = 1,
            ProductId = product.Id,
            NeedType = PurchaseNeedTypes.Stock,
            Uom = "PCS",
            OrderedQuantity = 10m,
            ReceivedQuantity = 10m,
            UnitPrice = 100m,
            LineTotal = 1_000m,
            CreatedBy = user.Id
        };
        var acceptedQuotation = new Quotation
        {
            OpportunityId = opportunity.Id,
            CustomerId = partner.Id,
            CurrencyId = currency.Id,
            CreatedBy = user.Id,
            SalesPriceListId = priceList.Id,
            PaymentTermId = paymentTerm.Id,
            Number = "QT-ACCEPTED",
            Status = QuotationStatuses.Accepted,
            RevisionNumber = 1,
            QuotationDate = new DateTime(2026, 7, 28),
            ValidUntil = new DateTime(2026, 12, 31),
            ExchangeRate = 1m,
            Subtotal = 500m,
            TaxAmount = 55m,
            GrandTotal = 555m,
            SubmittedAt = new DateTime(2026, 7, 28, 10, 0, 0),
            SubmittedBy = user.Id,
            ApprovedAt = new DateTime(2026, 7, 28, 11, 0, 0),
            ApprovedBy = user.Id,
            AcceptedAt = new DateTime(2026, 7, 29, 9, 0, 0),
            AcceptedBy = user.Id,
            UpdatedBy = user.Id
        };
        var acceptedQuotationLine = new QuotationLine
        {
            QuotationId = acceptedQuotation.Id,
            ProductId = product.Id,
            UnitOfMeasureId = uom.Id,
            LineNumber = 1,
            Description = product.Name,
            Quantity = 5m,
            BaseUnitPrice = 100m,
            UnitPrice = 100m,
            TaxPercent = 11m,
            TaxAmount = 55m,
            LineTotal = 555m,
            AcceptedQuantity = 5m
        };
        var confirmedSalesOrder = new SalesOrder
        {
            QuotationId = acceptedQuotation.Id,
            CustomerId = partner.Id,
            CurrencyId = currency.Id,
            CreatedBy = user.Id,
            SalesPriceListId = priceList.Id,
            PaymentTermId = paymentTerm.Id,
            Number = "SO-CONFIRMED",
            Status = SalesOrderStatuses.Confirmed,
            OrderDate = new DateTime(2026, 7, 29),
            ExchangeRate = 1m,
            Subtotal = 500m,
            TaxAmount = 55m,
            GrandTotal = 555m,
            SubmittedAt = new DateTime(2026, 7, 29, 10, 0, 0),
            SubmittedBy = user.Id,
            ConfirmedAt = new DateTime(2026, 7, 29, 11, 0, 0),
            ConfirmedBy = user.Id,
            UpdatedBy = user.Id
        };
        var confirmedSalesOrderLine = new SalesOrderLine
        {
            SalesOrderId = confirmedSalesOrder.Id,
            ProductId = product.Id,
            UnitOfMeasureId = uom.Id,
            WarehouseId = warehouse.Id,
            LineNumber = 1,
            Description = product.Name,
            Quantity = 5m,
            BaseUnitPrice = 100m,
            UnitPrice = 100m,
            TaxPercent = 11m,
            TaxAmount = 55m,
            LineTotal = 555m
        };
        db.Users.Add(user);
        db.Currencies.Add(currency);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.Departments.Add(department);
        db.Warehouses.Add(warehouse);
        db.WarehouseProductLocations.Add(new WarehouseProductLocation
        {
            WarehouseId = warehouse.Id,
            ProductId = product.Id,
            Shelf = "A-01-01",
            UpdatedBy = user.Id
        });
        db.BusinessPartners.Add(partner);
        db.BusinessPartners.Add(supplier);
        db.PaymentMethods.Add(paymentMethod);
        db.PaymentTerms.Add(paymentTerm);
        db.PaymentTermLines.Add(paymentTermLine);
        db.SalesPriceLists.Add(priceList);
        db.Opportunities.Add(opportunity);
        db.UomCategories.Add(category);
        db.UnitsOfMeasure.Add(uom);
        db.Products.Add(product);
        db.PurchaseRequests.Add(approvedPurchaseRequest);
        db.PurchaseRequestLines.Add(approvedPurchaseRequestLine);
        db.PurchaseOrders.Add(approvedPurchaseOrder);
        db.PurchaseOrderLines.Add(approvedPurchaseOrderLine);
        db.PurchaseOrders.Add(receivedPurchaseOrder);
        db.PurchaseOrderLines.Add(receivedPurchaseOrderLine);
        db.Quotations.Add(acceptedQuotation);
        db.QuotationLines.Add(acceptedQuotationLine);
        db.SalesOrders.Add(confirmedSalesOrder);
        db.SalesOrderLines.Add(confirmedSalesOrderLine);
        await db.SaveChangesAsync();
        await SupplierQualificationTestSupport.PrepareDefaultAsync(db);
        return new SeedState(
            user,
            branch,
            department,
            warehouse,
            partner,
            supplier,
            currency,
            paymentMethod,
            paymentTerm,
            priceList,
            opportunity,
            acceptedQuotation,
            acceptedQuotationLine,
            confirmedSalesOrder,
            confirmedSalesOrderLine,
            approvedPurchaseRequest,
            approvedPurchaseRequestLine,
            approvedPurchaseOrder,
            approvedPurchaseOrderLine,
            receivedPurchaseOrder,
            receivedPurchaseOrderLine);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName!)
            ],
            "Test"));

    private static IntegrationTransactionCreateCommand BaseCommand(
        string documentType,
        string idempotencyKey,
        string? fields = null) =>
        new(
            documentType,
            idempotencyKey,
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
        PaymentTerm PaymentTerm,
        SalesPriceList PriceList,
        Opportunity Opportunity,
        Quotation AcceptedQuotation,
        QuotationLine AcceptedQuotationLine,
        SalesOrder ConfirmedSalesOrder,
        SalesOrderLine ConfirmedSalesOrderLine,
        PurchaseRequest ApprovedPurchaseRequest,
        PurchaseRequestLine ApprovedPurchaseRequestLine,
        PurchaseOrder ApprovedPurchaseOrder,
        PurchaseOrderLine ApprovedPurchaseOrderLine,
        PurchaseOrder ReceivedPurchaseOrder,
        PurchaseOrderLine ReceivedPurchaseOrderLine);
}
