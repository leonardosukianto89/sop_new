using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesInvoiceServiceTests
{
    [Fact]
    public async Task Create_from_multiple_sales_orders_and_approve_creates_ar_open_item()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.OrderTwoLineOne.Quantity = 3m;
        seed.OrderTwoLineOne.DeliveredQuantity = 0m;
        await db.SaveChangesAsync();
        var service = DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(db, Service(db));
        var principal = Principal(seed.User);

        var created = await service.CreateAsync(
            new CreateSalesInvoiceCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 30),
                new DateOnly(2026, 8, 29),
                10m,
                "invoice multi SO",
                "si-create-001",
                [
                    new(seed.OrderOneLineOne.Id, 2m, null),
                    new(seed.OrderOneLineTwo.Id, 1m, null),
                    new(seed.OrderTwoLineOne.Id, 3m, null)
                ]),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("SI00001", created.Number);

        var invoice = await db.SalesInvoices.SingleAsync();
        Assert.Equal(SalesInvoiceStatuses.Draft, invoice.Status);
        Assert.Equal(550m, invoice.SubtotalAmount);
        Assert.Equal(20m, invoice.DiscountAmount);
        Assert.Equal(58.3m, invoice.TaxAmount);
        Assert.Equal(598.3m, invoice.TotalAmount);
        Assert.Equal(seed.Customer.Id, invoice.CustomerId);
        Assert.Equal(seed.Currency.Id, invoice.CurrencyId);
        Assert.Equal(seed.PaymentTerm.Id, invoice.PaymentTermId);
        Assert.Equal(3, await db.SalesInvoiceLines.CountAsync());

        await db.Entry(seed.OrderOneLineOne).ReloadAsync();
        await db.Entry(seed.OrderOneLineTwo).ReloadAsync();
        await db.Entry(seed.OrderTwoLineOne).ReloadAsync();
        Assert.Equal(2m, seed.OrderOneLineOne.InvoicedQuantity);
        Assert.Equal(1m, seed.OrderOneLineTwo.InvoicedQuantity);
        Assert.Equal(3m, seed.OrderTwoLineOne.InvoicedQuantity);
        await db.Entry(seed.OrderTwo).ReloadAsync();
        Assert.NotEqual(SalesOrderStatuses.Completed, seed.OrderTwo.Status);

        var approved = await service.ApproveAsync(
            new ApproveSalesInvoiceCommand(invoice.Id, invoice.Version),
            principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));

        await db.Entry(invoice).ReloadAsync();
        var openItem = await db.OpenItems.SingleAsync();
        Assert.Equal(SalesInvoiceStatuses.Approved, invoice.Status);
        Assert.Equal(openItem.Id, invoice.OpenItemId);
        Assert.Equal("OIAR00001", openItem.Number);
        Assert.Equal(OpenItemTypes.Receivable, openItem.ItemType);
        Assert.Equal(SalesInvoiceService.SalesInvoiceOpenItemSourceType, openItem.SourceType);
        Assert.Equal(invoice.Id, openItem.SourceId);
        Assert.Equal(invoice.TotalAmount, openItem.OriginalAmount);
        Assert.Equal(2, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesInvoice));
        await DomainIntegrationEventAssertions.VerifyAsync(db, "sales.sales_invoice.approved", invoice.Id, invoice.Version);
        foreach (var message in await db.OutboxMessages.ToListAsync())
            Assert.True(await SOPDB.Integration.DomainIntegrationEventFacts.IsVerifiedAsync(db, message));
    }

    [Fact]
    public async Task Create_rejects_mixed_customer_or_currency()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, includeDifferentCustomerOrder: true);

        var result = await Service(db).CreateAsync(
            new CreateSalesInvoiceCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 30),
                new DateOnly(2026, 8, 29),
                0m,
                null,
                null,
                [
                    new(seed.OrderOneLineOne.Id, 1m, null),
                    new(seed.DifferentCustomerLine!.Id, 1m, null)
                ]),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains(
            "customer dan currency yang sama",
            string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Create_rejects_quantity_above_remaining_order_line()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);

        var result = await Service(db).CreateAsync(
            new CreateSalesInvoiceCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 30),
                new DateOnly(2026, 8, 29),
                0m,
                null,
                null,
                [new(seed.OrderOneLineOne.Id, 6m, null)]),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains(
            "melebihi sisa Sales Order",
            string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Delivered_completed_order_remains_invoiceable()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.OrderOne.Status = SalesOrderStatuses.Completed;
        var deliveredLines = await db.SalesOrderLines
            .Where(x => x.SalesOrderId == seed.OrderOne.Id)
            .ToListAsync();
        foreach (var line in deliveredLines)
        {
            line.DeliveredQuantity = line.Quantity;
        }
        await db.SaveChangesAsync();

        var result = await Service(db).CreateAsync(
            new CreateSalesInvoiceCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 30),
                new DateOnly(2026, 8, 29),
                0m,
                null,
                "si-completed-delivery-001",
                [new(seed.OrderOneLineOne.Id, 1m, null)]),
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        await db.Entry(seed.OrderOne).ReloadAsync();
        Assert.Equal(SalesOrderStatuses.Completed, seed.OrderOne.Status);
        Assert.Equal(1m, seed.OrderOneLineOne.InvoicedQuantity);
    }

    [Fact]
    public async Task Cancel_draft_reverses_invoiced_quantity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var created = await service.CreateAsync(
            new CreateSalesInvoiceCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 30),
                new DateOnly(2026, 8, 29),
                0m,
                null,
                null,
                [new(seed.OrderOneLineOne.Id, 2m, null)]),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var invoice = await db.SalesInvoices.SingleAsync();

        var cancelled = await service.CancelAsync(
            new CancelSalesInvoiceCommand(
                invoice.Id,
                "Customer minta revisi invoice.",
                invoice.Version),
            principal);
        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));

        await db.Entry(invoice).ReloadAsync();
        await db.Entry(seed.OrderOneLineOne).ReloadAsync();
        Assert.Equal(SalesInvoiceStatuses.Cancelled, invoice.Status);
        Assert.Equal(0m, seed.OrderOneLineOne.InvoicedQuantity);
        Assert.NotNull(invoice.CancelledAt);
        Assert.NotNull(invoice.CancellationReason);
        Assert.Empty(await db.OpenItems.ToListAsync());
        Assert.Empty(await db.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task Approve_rejects_stale_version()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var created = await service.CreateAsync(
            new CreateSalesInvoiceCommand(
                seed.Branch.Id,
                new DateOnly(2026, 7, 30),
                new DateOnly(2026, 8, 29),
                0m,
                null,
                null,
                [new(seed.OrderOneLineOne.Id, 1m, null)]),
            Principal(seed.User));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var invoice = await db.SalesInvoices.SingleAsync();

        var result = await service.ApproveAsync(
            new ApproveSalesInvoiceCommand(invoice.Id, 99),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.StartsWith(
            "VERSION_CONFLICT",
            string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_rejects_invalid_invoice_line()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var invoice = new SalesInvoice
        {
            Number = "SI-INVALID",
            BranchId = seed.Branch.Id,
            CustomerId = seed.Customer.Id,
            CurrencyId = seed.Currency.Id,
            InvoiceDate = new DateOnly(2026, 7, 30),
            DueDate = new DateOnly(2026, 8, 29),
            SubtotalAmount = 100m,
            TotalAmount = 100m,
            Status = SalesInvoiceStatuses.Draft,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        db.SalesInvoices.Add(invoice);
        db.SalesInvoiceLines.Add(new SalesInvoiceLine
        {
            SalesInvoiceId = invoice.Id,
            LineNumber = 1,
            SalesOrderId = seed.OrderOne.Id,
            SalesOrderLineId = seed.OrderOneLineOne.Id,
            ProductId = seed.ProductOne.Id,
            UnitOfMeasureId = seed.UnitOfMeasure.Id,
            Description = seed.ProductOne.Name,
            Quantity = 1m,
            UnitPrice = -1m,
            LineTotal = 100m,
            CreatedBy = seed.User.Id
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("line Sales Invoice", exception.Message);
    }

    private static SalesInvoiceService Service(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        if (SspRelationalTestDatabase.TryCreate() is { } relational) return relational;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(
        ApplicationDbContext db,
        bool includeDifferentCustomerOrder = false)
    {
        var user = User("sales.invoice.tester");
        user.IsBuiltinAdmin = true; // This fixture pairs with the all-access permission stub.
        var company = new Company
        {
            Code = "CMP0001",
            LegalName = "PT Demo",
            DisplayName = "PT Demo"
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Head Office",
            Address = "Jakarta",
            IsHeadOffice = true,
            IsActive = true
        };
        user.DefaultCompanyId = company.Id;
        user.DefaultBranchId = branch.Id;
        var customer = new BusinessPartner
        {
            Code = "BP0001",
            Name = "PT Customer Demo",
            PartnerType = "Customer",
            IsActive = true
        };
        var otherCustomer = new BusinessPartner
        {
            Code = "BP0002",
            Name = "PT Customer Lain",
            PartnerType = "Customer",
            IsActive = true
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
        var opportunity = Opportunity(customer, currency, user, "OPP0001");
        company.BaseCurrencyId = currency.Id;
        var quotation = Quotation(opportunity, customer, currency, user, "QT0001");
        var uomCategory = new UomCategory
        {
            Code = "UOMCAT",
            Name = "Unit"
        };
        var uom = new UnitOfMeasure
        {
            UomCategoryId = uomCategory.Id,
            Code = "PCS",
            Name = "Pieces",
            Symbol = "pcs",
            IsReferenceUom = true,
            FactorToReference = 1m,
            IsActive = true
        };
        var productOne = Product("PR0001", "Sellable Item A", 100m);
        var productTwo = Product("PR0002", "Sellable Item B", 200m);
        var productThree = Product("PR0003", "Sellable Item C", 50m);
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
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            Address = "Jakarta",
            IsActive = true
        };
        var orderOne = SalesOrder(
            quotation,
            customer,
            currency,
            paymentTerm,
            user,
            "SO0001");
        var orderTwo = SalesOrder(
            quotation,
            customer,
            currency,
            paymentTerm,
            user,
            "SO0002");
        var orderOneLineOne = SalesOrderLine(orderOne, productOne, uom, warehouse, 1, 5m, 100m, 0m);
        var orderOneLineTwo = SalesOrderLine(orderOne, productTwo, uom, warehouse, 2, 5m, 200m, 10m);
        var orderOneLineThree = SalesOrderLine(orderOne, productThree, uom, warehouse, 3, 5m, 50m, 0m);
        var orderTwoLineOne = SalesOrderLine(orderTwo, productThree, uom, warehouse, 1, 5m, 50m, 0m);

        SalesOrderLine? differentCustomerLine = null;
        if (includeDifferentCustomerOrder)
        {
            var otherOpportunity = Opportunity(otherCustomer, currency, user, "OPP0002");
            var otherQuotation = Quotation(otherOpportunity, otherCustomer, currency, user, "QT0002");
            var otherOrder = SalesOrder(
                otherQuotation,
                otherCustomer,
                currency,
                paymentTerm,
                user,
                "SO0003");
            differentCustomerLine = SalesOrderLine(otherOrder, productOne, uom, warehouse, 1, 5m, 100m, 0m);
            db.Opportunities.Add(otherOpportunity);
            db.Quotations.Add(otherQuotation);
            db.SalesOrders.Add(otherOrder);
            db.SalesOrderLines.Add(differentCustomerLine);
        }

        db.Users.Add(user);
        db.Companies.Add(company);
        db.Branches.Add(branch);
        db.BusinessPartners.AddRange(customer, otherCustomer);
        db.Currencies.Add(currency);
        db.Opportunities.Add(opportunity);
        db.Quotations.Add(quotation);
        db.UomCategories.Add(uomCategory);
        db.UnitsOfMeasure.Add(uom);
        db.Products.AddRange(productOne, productTwo, productThree);
        db.PaymentTerms.Add(paymentTerm);
        db.PaymentTermLines.Add(paymentTermLine);
        db.Warehouses.Add(warehouse);
        db.SalesOrders.AddRange(orderOne, orderTwo);
        db.SalesOrderLines.AddRange(
            orderOneLineOne,
            orderOneLineTwo,
            orderOneLineThree,
            orderTwoLineOne);
        await db.SaveChangesAsync();

        return new SeedState(
            user,
            branch,
            customer,
            currency,
            productOne,
            uom,
            paymentTerm,
            warehouse,
            orderOne,
            orderTwo,
            orderOneLineOne,
            orderOneLineTwo,
            orderTwoLineOne,
            differentCustomerLine);
    }

    private static Opportunity Opportunity(
        BusinessPartner customer,
        Currency currency,
        ApplicationUser user,
        string number) => new()
    {
        BranchId = user.DefaultBranchId,
        BusinessPartnerId = customer.Id,
        OwnerUserId = user.Id,
        CurrencyId = currency.Id,
        Number = number,
        Title = "Invoice opportunity",
        Stage = OpportunityStages.Proposal,
        Status = OpportunityStatuses.Open,
        Probability = 75,
        EstimatedValue = 10_000_000m,
        ExpectedCloseDate = new DateTime(2026, 8, 15, 0, 0, 0, DateTimeKind.Utc),
        Source = "Manual",
        LeadScore = 75,
        CreatedBy = user.Id,
        UpdatedBy = user.Id
    };

    private static Quotation Quotation(
        Opportunity opportunity,
        BusinessPartner customer,
        Currency currency,
        ApplicationUser user,
        string number) => new()
    {
        OpportunityId = opportunity.Id,
        CustomerId = customer.Id,
        CurrencyId = currency.Id,
        CreatedBy = user.Id,
        Number = number,
        Status = QuotationStatuses.Accepted,
        RevisionNumber = 1,
        QuotationDate = new DateTime(2026, 7, 28, 0, 0, 0, DateTimeKind.Utc),
        ValidUntil = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc),
        ExchangeRate = 1m,
        Subtotal = 1000m,
        TaxAmount = 110m,
        GrandTotal = 1110m,
        SubmittedAt = new DateTime(2026, 7, 28, 10, 0, 0, DateTimeKind.Utc),
        SubmittedBy = user.Id,
        ApprovedAt = new DateTime(2026, 7, 28, 11, 0, 0, DateTimeKind.Utc),
        ApprovedBy = user.Id,
        AcceptedAt = new DateTime(2026, 7, 29, 9, 0, 0, DateTimeKind.Utc),
        AcceptedBy = user.Id,
        UpdatedBy = user.Id
    };

    private static SalesOrder SalesOrder(
        Quotation quotation,
        BusinessPartner customer,
        Currency currency,
        PaymentTerm paymentTerm,
        ApplicationUser user,
        string number) => new()
    {
        QuotationId = quotation.Id,
        CustomerId = customer.Id,
        CurrencyId = currency.Id,
        CreatedBy = user.Id,
        PaymentTermId = paymentTerm.Id,
        Number = number,
        Status = SalesOrderStatuses.Confirmed,
        OrderDate = new DateTime(2026, 7, 29, 0, 0, 0, DateTimeKind.Utc),
        ExchangeRate = 1m,
        Subtotal = 1000m,
        TaxAmount = 110m,
        GrandTotal = 1110m,
        SubmittedAt = new DateTime(2026, 7, 29, 9, 0, 0, DateTimeKind.Utc),
        SubmittedBy = user.Id,
        ConfirmedAt = new DateTime(2026, 7, 29, 10, 0, 0, DateTimeKind.Utc),
        ConfirmedBy = user.Id,
        UpdatedBy = user.Id
    };

    private static SalesOrderLine SalesOrderLine(
        SalesOrder order,
        Product product,
        UnitOfMeasure uom,
        Warehouse warehouse,
        int lineNumber,
        decimal quantity,
        decimal unitPrice,
        decimal discountPercent)
    {
        var gross = quantity * unitPrice;
        var discount = Math.Round(gross * discountPercent / 100m, 2);
        var net = gross - discount;
        var tax = Math.Round(net * 11m / 100m, 2);
        return new SalesOrderLine
        {
            SalesOrderId = order.Id,
            ProductId = product.Id,
            UnitOfMeasureId = uom.Id,
            WarehouseId = warehouse.Id,
            LineNumber = lineNumber,
            Description = product.Name,
            FulfillmentStatus = "Open",
            Quantity = quantity,
            BaseUnitPrice = unitPrice,
            UnitPrice = unitPrice,
            DiscountPercent = discountPercent,
            DiscountAmount = discount,
            TaxPercent = 11m,
            TaxAmount = tax,
            LineTotal = net + tax
        };
    }

    private static Product Product(string code, string name, decimal price) => new()
    {
        Code = code,
        Name = name,
        ProductType = "Stock",
        DefaultUom = "PCS",
        UnitPrice = price,
        IsSellable = true,
        IsPurchasable = true,
        IsInventoryItem = true,
        IsActive = true
    };

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        Email = name + "@example.co.id",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName)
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
        BusinessPartner Customer,
        Currency Currency,
        Product ProductOne,
        UnitOfMeasure UnitOfMeasure,
        PaymentTerm PaymentTerm,
        Warehouse Warehouse,
        SalesOrder OrderOne,
        SalesOrder OrderTwo,
        SalesOrderLine OrderOneLineOne,
        SalesOrderLine OrderOneLineTwo,
        SalesOrderLine OrderTwoLineOne,
        SalesOrderLine? DifferentCustomerLine);
}
