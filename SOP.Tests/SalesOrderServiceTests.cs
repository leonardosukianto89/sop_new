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
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class SalesOrderServiceTests
{
    [Fact]
    public async Task Closing_confirmed_order_persists_final_status_and_audit()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(SalesOrderLine(order, seed.LineOne, 1m, seed.Warehouse.Id));
        await db.SaveChangesAsync();
        var service = Service(db);
        var actor = Principal(seed.User);
        var submitted = await service.SubmitAsync(new(order.Id, order.Version), actor);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(SalesOrderStatuses.Confirmed, order.Status);
        Assert.False((await service.CloseAsync(new(order.Id, "", order.Version), actor)).Succeeded);
        var result = await service.CloseAsync(new(order.Id, "QA close", order.Version), actor);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));

        var stored = await db.SalesOrders.AsNoTracking().SingleAsync(x => x.Id == order.Id);
        Assert.Equal(SalesOrderStatuses.Closed, stored.Status);
        Assert.NotNull(stored.ClosedAt);
        Assert.Equal("QA close", stored.ApprovalReason);
        Assert.Contains(await db.AuditLogs.ToListAsync(), x => x.Action == "CLOSE" && x.EntityId == order.Id.ToString());

        var permissions = new AllowAllPermissionChecker();
        var preferences = new UiPreferenceService(db);
        var context = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = actor }
        };
        var list = new SOP.Pages.SalesOrders.IndexModel(db, permissions, preferences) { PageContext = context, Search = order.Number };
        await list.OnGetAsync();
        Assert.Equal(SalesOrderStatuses.Closed, Assert.Single(list.Items).Status);
        var detail = new SOP.Pages.SalesOrders.OverviewModel(db, service, permissions, preferences) { PageContext = context, Id = order.Id };
        await detail.OnGetAsync();
        Assert.Equal(SalesOrderStatuses.Closed, detail.Item?.Status);
    }

    [Fact]
    public async Task Cancelled_quotation_cannot_create_a_sales_order()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var actor = Principal(seed.User);
        var quotation = seed.Quotation;
        quotation.Status = QuotationStatuses.Approved;
        await db.SaveChangesAsync();
        var quotations = new QuotationService(db, new AllowAllPermissionChecker(),
            new TransactionNumberService(db), new AuditService(db));
        var cancelled = await quotations.CancelAsync(new(quotation.Id, "QA cancel", quotation.Version), actor);
        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));
        await db.Entry(quotation).ReloadAsync();
        Assert.Equal(QuotationStatuses.Cancelled, quotation.Status);
        Assert.NotNull(quotation.CancelledAt);

        var result = await Service(db).CreateFromQuotationAsync(new(
            quotation.Id, new DateTime(2026, 7, 29), seed.Warehouse.Id,
            new Dictionary<Guid, decimal> { [seed.LineOne.Id] = 1m }, null, "cancelled-quote"), actor);
        Assert.False(result.Succeeded);
        Assert.Empty(await db.SalesOrders.ToListAsync());
    }

    [Fact]
    public async Task Create_from_accepted_quotation_copies_lines_and_submit_confirms()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = DomainIntegrationEventAssertions.Atomic<ISalesOrderService>(db, Service(db));
        var principal = Principal(seed.User);

        var created = await service.CreateFromQuotationAsync(
            new CreateSalesOrderFromQuotationCommand(
                seed.Quotation.Id,
                new DateTime(2026, 7, 29),
                seed.Warehouse.Id,
                new Dictionary<Guid, decimal>
                {
                    [seed.LineOne.Id] = 2m,
                    [seed.LineTwo.Id] = 1m
                },
                "SO unit test",
                "so-create-001"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("SO0001", created.Number);

        var order = await db.SalesOrders.SingleAsync();
        Assert.Equal(SalesOrderStatuses.Draft, order.Status);
        Assert.Equal(seed.Quotation.Id, order.QuotationId);
        Assert.Equal(seed.Quotation.SalesPriceListId, order.SalesPriceListId);
        Assert.Equal(seed.Quotation.PaymentTermId, order.PaymentTermId);
        Assert.Equal(380m, order.Subtotal);
        Assert.Equal(41.8m, order.TaxAmount);
        Assert.Equal(421.8m, order.GrandTotal);

        var lines = await db.SalesOrderLines
            .OrderBy(x => x.LineNumber)
            .ToListAsync();
        Assert.Collection(
            lines,
            line =>
            {
                Assert.Equal(seed.LineOne.Id, line.QuotationLineId);
                Assert.Equal(seed.ProductOne.Id, line.ProductId);
                Assert.Equal(seed.Warehouse.Id, line.WarehouseId);
                Assert.Equal(2m, line.Quantity);
                Assert.Equal(100m, line.BaseUnitPrice);
                Assert.Equal(0m, line.DiscountPercent);
            },
            line =>
            {
                Assert.Equal(seed.LineTwo.Id, line.QuotationLineId);
                Assert.Equal(seed.ProductTwo.Id, line.ProductId);
                Assert.Equal(1m, line.Quantity);
                Assert.Equal(10m, line.DiscountPercent);
                Assert.Equal(20m, line.DiscountAmount);
            });

        var submitted = await service.SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, order.Version),
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));

        await db.Entry(order).ReloadAsync();
        Assert.Equal(SalesOrderStatuses.Confirmed, order.Status);
        Assert.NotNull(order.SubmittedAt);
        Assert.NotNull(order.ConfirmedAt);
        lines = await db.SalesOrderLines
            .OrderBy(x => x.LineNumber)
            .ToListAsync();
        Assert.Equal(2m, lines[0].ReservedQuantity);
        Assert.Equal(1m, lines[1].ReservedQuantity);
        Assert.Equal(
            3m,
            await db.InventoryReservations.SumAsync(x => x.ReservedQuantity));
        var balances = await db.StockBalances
            .Where(x => x.WarehouseId == seed.Warehouse.Id)
            .OrderBy(x => x.ProductId)
            .ToListAsync();
        Assert.Equal(3m, balances.Sum(x => x.ReservedQuantity));
        Assert.Equal(2, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesOrder));
        await DomainIntegrationEventAssertions.VerifyAsync(db, "sales.sales_order.confirmed", order.Id, order.Version);
    }

    [Fact]
    public async Task Create_rejects_quantity_above_remaining_accepted_quantity()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var first = await service.CreateFromQuotationAsync(
            new CreateSalesOrderFromQuotationCommand(
                seed.Quotation.Id,
                new DateTime(2026, 7, 29),
                null,
                new Dictionary<Guid, decimal>
                {
                    [seed.LineOne.Id] = 4m
                },
                null,
                "so-create-002"),
            principal);
        Assert.True(first.Succeeded, string.Join("; ", first.Errors ?? []));

        var second = await service.CreateFromQuotationAsync(
            new CreateSalesOrderFromQuotationCommand(
                seed.Quotation.Id,
                new DateTime(2026, 7, 30),
                null,
                new Dictionary<Guid, decimal>
                {
                    [seed.LineOne.Id] = 2m
                },
                null,
                "so-create-003"),
            principal);

        Assert.False(second.Succeeded);
        Assert.Contains("melebihi sisa accepted quantity", string.Join("; ", second.Errors ?? []));
    }

    [Fact]
    public async Task Create_rejects_non_accepted_quotation()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.Quotation.Status = QuotationStatuses.Approved;
        seed.Quotation.AcceptedAt = null;
        seed.Quotation.AcceptedBy = null;
        await db.SaveChangesAsync();

        var result = await Service(db).CreateFromQuotationAsync(
            new CreateSalesOrderFromQuotationCommand(
                seed.Quotation.Id,
                new DateTime(2026, 7, 29),
                null,
                new Dictionary<Guid, decimal>(),
                null,
                null),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("Accepted", string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Stale_version_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(SalesOrderLine(order, seed.LineOne, 1m));
        await db.SaveChangesAsync();

        var result = await Service(db).SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, 99),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.StartsWith(
            "VERSION_CONFLICT",
            string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Cancel_requires_reason_and_marks_lines_cancelled()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(SalesOrderLine(order, seed.LineOne, 2m));
        await db.SaveChangesAsync();
        var service = Service(db);

        var missingReason = await service.CancelAsync(
            new CancelSalesOrderCommand(order.Id, "", order.Version),
            Principal(seed.User));
        Assert.False(missingReason.Succeeded);

        var cancelled = await service.CancelAsync(
            new CancelSalesOrderCommand(order.Id, "Customer batal", order.Version),
            Principal(seed.User));
        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));

        await db.Entry(order).ReloadAsync();
        var line = await db.SalesOrderLines.SingleAsync(x => x.SalesOrderId == order.Id);
        Assert.Equal(SalesOrderStatuses.Cancelled, order.Status);
        Assert.Equal(2m, line.CancelledQuantity);
        Assert.Equal("Cancelled", line.FulfillmentStatus);

        var resubmitted = await service.SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, order.Version),
            Principal(seed.User));
        Assert.False(resubmitted.Succeeded);
        await db.Entry(order).ReloadAsync();
        Assert.Equal(SalesOrderStatuses.Cancelled, order.Status);
    }

    [Fact]
    public async Task Submit_confirmed_order_creates_backorder_task_when_stock_short()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(SalesOrderLine(
            order,
            seed.LineOne,
            2m,
            seed.Warehouse.Id));
        var balance = await db.StockBalances.SingleAsync(
            x => x.ProductId == seed.ProductOne.Id &&
                 x.WarehouseId == seed.Warehouse.Id);
        balance.OnHandQuantity = 1m;
        await db.SaveChangesAsync();

        var result = await Service(db).SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, order.Version),
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(SalesOrderStatuses.Confirmed, order.Status);
        var line = await db.SalesOrderLines.SingleAsync(x => x.SalesOrderId == order.Id);
        Assert.Equal(1m, line.ReservedQuantity);
        Assert.Equal("PartiallyReserved", line.FulfillmentStatus);
        Assert.Equal(1, await db.InventoryReservations.CountAsync());
        Assert.Equal(1m, balance.ReservedQuantity);
        var task = await db.WorkTasks.SingleAsync();
        Assert.Equal("Backorder Sales Order SO0001", task.Title);
        Assert.Equal(PermissionResources.SalesOrder, task.Resource);
        Assert.Contains("shortage 1", task.Description);
        var assignee = await db.TaskAssignees.SingleAsync();
        Assert.Equal(seed.User.Id, assignee.UserId);
        var notification = await db.Notifications.SingleAsync();
        Assert.Equal("SALES_ORDER_BACKORDER", notification.EventCode);
        Assert.Equal(task.Id, notification.TaskId);
    }

    [Fact]
    public async Task Approve_pending_order_creates_inventory_reservation()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        order.RequiresApproval = true;
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(SalesOrderLine(
            order,
            seed.LineOne,
            3m,
            seed.Warehouse.Id));
        await db.SaveChangesAsync();
        var service = DomainIntegrationEventAssertions.Atomic<ISalesOrderService>(db, Service(db));
        var principal = Principal(seed.User);

        var submitted = await service.SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, order.Version),
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(SalesOrderStatuses.PendingApproval, order.Status);
        Assert.Equal(0, await db.InventoryReservations.CountAsync());

        var approved = await service.ApproveAsync(
            new ApproveSalesOrderCommand(order.Id, order.Version),
            principal);

        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Equal(SalesOrderStatuses.Confirmed, order.Status);
        Assert.Equal(3m, await db.InventoryReservations.SumAsync(x => x.ReservedQuantity));
        Assert.Equal(3m, await db.StockBalances
            .Where(x => x.ProductId == seed.ProductOne.Id &&
                        x.WarehouseId == seed.Warehouse.Id)
            .Select(x => x.ReservedQuantity)
            .SingleAsync());
        await DomainIntegrationEventAssertions.VerifyAsync(db, "sales.sales_order.confirmed", order.Id, order.Version);
    }

    [Fact]
    public async Task Cancel_confirmed_order_releases_inventory_reservation()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(SalesOrderLine(
            order,
            seed.LineOne,
            2m,
            seed.Warehouse.Id));
        await db.SaveChangesAsync();
        var service = Service(db);
        var principal = Principal(seed.User);
        var submitted = await service.SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, order.Version),
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal(2m, await db.StockBalances
            .Where(x => x.ProductId == seed.ProductOne.Id &&
                        x.WarehouseId == seed.Warehouse.Id)
            .Select(x => x.ReservedQuantity)
            .SingleAsync());

        var cancelled = await service.CancelAsync(
            new CancelSalesOrderCommand(order.Id, "Customer batal", order.Version),
            principal);

        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));
        Assert.Equal(SalesOrderStatuses.Cancelled, order.Status);
        var line = await db.SalesOrderLines.SingleAsync(x => x.SalesOrderId == order.Id);
        Assert.Equal(0m, line.ReservedQuantity);
        Assert.Equal(2m, line.CancelledQuantity);
        Assert.Equal(0m, await db.StockBalances
            .Where(x => x.ProductId == seed.ProductOne.Id &&
                        x.WarehouseId == seed.Warehouse.Id)
            .Select(x => x.ReservedQuantity)
            .SingleAsync());
        var reservation = await db.InventoryReservations.SingleAsync();
        Assert.Equal("Released", reservation.Status);
        Assert.Equal(2m, reservation.ReleasedQuantity);
    }

    [Fact]
    public async Task Goods_issue_consumes_reservation_and_posts_stock_from_shelf()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        var line = SalesOrderLine(
            order,
            seed.LineOne,
            2m,
            seed.Warehouse.Id);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(line);
        await db.SaveChangesAsync();
        var service = Service(db);
        var principal = Principal(seed.User);

        var submitted = await service.SubmitAsync(
            new SubmitSalesOrderCommand(order.Id, order.Version),
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));

        var issued = await service.CreateGoodsIssueAsync(
            new CreateSalesGoodsIssueCommand(
                order.Id,
                order.Version,
                new DateOnly(2026, 7, 30),
                "Kirim ke customer",
                "gi-test-001",
                [new CreateSalesGoodsIssueLineCommand(line.Id, 2m)]),
            principal);

        Assert.True(issued.Succeeded, string.Join("; ", issued.Errors ?? []));
        Assert.Equal("GI00001", issued.Number);
        await db.Entry(order).ReloadAsync();
        await db.Entry(line).ReloadAsync();
        Assert.Equal(SalesOrderStatuses.Completed, order.Status);
        Assert.Equal(2m, line.DeliveredQuantity);
        Assert.Equal(0m, line.ReservedQuantity);
        Assert.Equal("Fulfilled", line.FulfillmentStatus);

        var issue = await db.SalesGoodsIssues.SingleAsync();
        var issueLine = await db.SalesGoodsIssueLines.SingleAsync();
        Assert.Equal(order.Id, issue.SalesOrderId);
        Assert.Equal("A-01-01", issueLine.Shelf);
        Assert.Equal(2m, issueLine.Quantity);

        var balance = await db.StockBalances.SingleAsync(x =>
            x.ProductId == seed.ProductOne.Id &&
            x.WarehouseId == seed.Warehouse.Id);
        Assert.Equal(98m, balance.OnHandQuantity);
        Assert.Equal(0m, balance.ReservedQuantity);
        Assert.Equal("A-01-01", balance.Shelf);
        var ledger = await db.StockLedgerEntries.SingleAsync();
        Assert.Equal("SalesGoodsIssue", ledger.MovementType);
        Assert.Equal("SalesOrder", ledger.SourceType);
        Assert.Equal(-2m, ledger.Quantity);
        Assert.Equal("A-01-01", ledger.Shelf);
        var reservation = await db.InventoryReservations.SingleAsync();
        Assert.Equal("Consumed", reservation.Status);
        Assert.Equal(2m, reservation.ConsumedQuantity);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.SalesOrder &&
            x.Action == "GOODS_ISSUE"));
    }

    [Fact]
    public async Task Db_context_rejects_line_price_that_differs_from_base_price()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var order = SalesOrder(seed);
        db.SalesOrders.Add(order);
        db.SalesOrderLines.Add(new SalesOrderLine
        {
            SalesOrderId = order.Id,
            QuotationLineId = seed.LineOne.Id,
            ProductId = seed.ProductOne.Id,
            UnitOfMeasureId = seed.UnitOfMeasure.Id,
            LineNumber = 1,
            Description = seed.ProductOne.Name,
            Quantity = 1m,
            BaseUnitPrice = 100m,
            UnitPrice = 99m,
            TaxPercent = 11m,
            TaxAmount = 10.89m,
            LineTotal = 109.89m
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("line Sales Order", exception.Message);
    }

    private static SalesOrderService Service(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var user = User("sales.order.tester");
        user.IsBuiltinAdmin = true; // This fixture pairs with the all-access permission stub.
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "PT Customer Demo",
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
        var company = new Company
        {
            Code = "COMP0001", LegalName = "Sales Test Company", DisplayName = "Sales Test Company",
            BaseCurrencyId = currency.Id
        };
        var branch = new Branch { CompanyId = company.Id, Code = "BR0001", Name = "Main Branch" };
        var opportunity = new Opportunity
        {
            BusinessPartnerId = partner.Id,
            OwnerUserId = user.Id,
            CurrencyId = currency.Id,
            Number = "OPP0001",
            Title = "Accepted opportunity",
            Stage = OpportunityStages.Proposal,
            Status = OpportunityStatuses.Open,
            Probability = 75,
            EstimatedValue = 10_000_000m,
            ExpectedCloseDate = new DateTime(2026, 8, 15),
            Source = "Manual",
            LeadScore = 75,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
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
        var productOne = new Product
        {
            Code = "PR0001",
            Name = "Sellable Item A",
            ProductType = "Stock",
            DefaultUom = "PCS",
            UnitPrice = 100m,
            IsSellable = true,
            IsPurchasable = true,
            IsInventoryItem = true,
            IsActive = true
        };
        var productTwo = new Product
        {
            Code = "PR0002",
            Name = "Sellable Item B",
            ProductType = "Stock",
            DefaultUom = "PCS",
            UnitPrice = 200m,
            IsSellable = true,
            IsPurchasable = true,
            IsInventoryItem = true,
            IsActive = true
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
        var warehouse = new Warehouse
        {
            BranchId = branch.Id,
            Code = "WH0001",
            Name = "Main Warehouse",
            Address = "Jakarta",
            IsActive = true
        };
        var quotation = new Quotation
        {
            OpportunityId = opportunity.Id,
            CustomerId = partner.Id,
            CurrencyId = currency.Id,
            CreatedBy = user.Id,
            SalesPriceListId = priceList.Id,
            PaymentTermId = paymentTerm.Id,
            Number = "QT0001",
            Status = QuotationStatuses.Accepted,
            RevisionNumber = 1,
            QuotationDate = new DateTime(2026, 7, 28),
            ValidUntil = new DateTime(2026, 12, 31),
            ExchangeRate = 1m,
            Subtotal = 950m,
            TaxAmount = 104.5m,
            GrandTotal = 1054.5m,
            SubmittedAt = new DateTime(2026, 7, 28, 10, 0, 0),
            SubmittedBy = user.Id,
            ApprovedAt = new DateTime(2026, 7, 28, 11, 0, 0),
            ApprovedBy = user.Id,
            AcceptedAt = new DateTime(2026, 7, 29, 9, 0, 0),
            AcceptedBy = user.Id,
            UpdatedBy = user.Id
        };
        var lineOne = new QuotationLine
        {
            QuotationId = quotation.Id,
            ProductId = productOne.Id,
            UnitOfMeasureId = uom.Id,
            LineNumber = 1,
            Description = productOne.Name,
            Quantity = 5m,
            BaseUnitPrice = 100m,
            UnitPrice = 100m,
            TaxPercent = 11m,
            TaxAmount = 55m,
            LineTotal = 555m,
            AcceptedQuantity = 5m
        };
        var lineTwo = new QuotationLine
        {
            QuotationId = quotation.Id,
            ProductId = productTwo.Id,
            UnitOfMeasureId = uom.Id,
            LineNumber = 2,
            Description = productTwo.Name,
            Quantity = 3m,
            BaseUnitPrice = 200m,
            UnitPrice = 200m,
            DiscountPercent = 10m,
            DiscountAmount = 60m,
            TaxPercent = 11m,
            TaxAmount = 59.4m,
            LineTotal = 599.4m,
            AcceptedQuantity = 3m
        };

        db.Users.Add(user);
        db.BusinessPartners.Add(partner);
        db.Currencies.Add(currency);
        db.AddRange(company, branch);
        db.Opportunities.Add(opportunity);
        db.UomCategories.Add(uomCategory);
        db.UnitsOfMeasure.Add(uom);
        db.Products.AddRange(productOne, productTwo);
        db.PaymentTerms.Add(paymentTerm);
        db.PaymentTermLines.Add(paymentTermLine);
        db.SalesPriceLists.Add(priceList);
        db.Warehouses.Add(warehouse);
        db.StockBalances.AddRange(
            new StockBalance
            {
                ProductId = productOne.Id,
                WarehouseId = warehouse.Id,
                OnHandQuantity = 100m
            },
            new StockBalance
            {
                ProductId = productTwo.Id,
                WarehouseId = warehouse.Id,
                OnHandQuantity = 100m
            });
        db.WarehouseProductLocations.AddRange(
            new WarehouseProductLocation
            {
                WarehouseId = warehouse.Id,
                ProductId = productOne.Id,
                Shelf = "A-01-01",
                UpdatedBy = user.Id
            },
            new WarehouseProductLocation
            {
                WarehouseId = warehouse.Id,
                ProductId = productTwo.Id,
                Shelf = "A-01-02",
                UpdatedBy = user.Id
            });
        db.Quotations.Add(quotation);
        db.QuotationLines.AddRange(lineOne, lineTwo);
        await db.SaveChangesAsync();

        return new SeedState(
            user,
            partner,
            currency,
            opportunity,
            productOne,
            productTwo,
            uom,
            paymentTerm,
            priceList,
            warehouse,
            quotation,
            lineOne,
            lineTwo);
    }

    private static SalesOrder SalesOrder(SeedState seed) => new()
    {
        QuotationId = seed.Quotation.Id,
        CustomerId = seed.Partner.Id,
        CurrencyId = seed.Currency.Id,
        CreatedBy = seed.User.Id,
        SalesPriceListId = seed.PriceList.Id,
        PaymentTermId = seed.PaymentTerm.Id,
        Number = "SO0001",
        Status = SalesOrderStatuses.Draft,
        OrderDate = new DateTime(2026, 7, 29),
        ExchangeRate = 1m,
        UpdatedBy = seed.User.Id
    };

    private static SalesOrderLine SalesOrderLine(
        SalesOrder order,
        QuotationLine sourceLine,
        decimal quantity,
        Guid? warehouseId = null)
    {
        var gross = quantity * sourceLine.BaseUnitPrice;
        var discount = Math.Round(
            gross * sourceLine.DiscountPercent / 100m,
            2);
        var net = gross - discount;
        var tax = Math.Round(net * sourceLine.TaxPercent / 100m, 2);
        return new SalesOrderLine
        {
            SalesOrderId = order.Id,
            QuotationLineId = sourceLine.Id,
            ProductId = sourceLine.ProductId,
            UnitOfMeasureId = sourceLine.UnitOfMeasureId,
            WarehouseId = warehouseId,
            LineNumber = 1,
            Description = sourceLine.Description,
            FulfillmentStatus = "Open",
            Quantity = quantity,
            BaseUnitPrice = sourceLine.BaseUnitPrice,
            UnitPrice = sourceLine.UnitPrice,
            DiscountPercent = sourceLine.DiscountPercent,
            DiscountAmount = discount,
            TaxPercent = sourceLine.TaxPercent,
            TaxAmount = tax,
            LineTotal = net + tax
        };
    }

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
        BusinessPartner Partner,
        Currency Currency,
        Opportunity Opportunity,
        Product ProductOne,
        Product ProductTwo,
        UnitOfMeasure UnitOfMeasure,
        PaymentTerm PaymentTerm,
        SalesPriceList PriceList,
        Warehouse Warehouse,
        Quotation Quotation,
        QuotationLine LineOne,
        QuotationLine LineTwo);
}
