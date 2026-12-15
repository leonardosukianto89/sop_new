using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_pr_po_receipt_invoice_and_ap_open_item(bool saveReceiptDraft)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        await db.SaveChangesAsync();
        var service = Service(db);
        var principal = Principal(seed.User);

        var pr = await service.CreatePurchaseRequestAsync(
            new CreatePurchaseRequestCommand(
                seed.Branch.Id,
                seed.Department.Id,
                seed.Warehouse.Id,
                seed.Currency.Id,
                null,
                new DateOnly(2026, 7, 28),
                new DateOnly(2026, 8, 4),
                "Manual",
                null,
                "Unit test PR",
                "pr-test-001"),
            principal);
        Assert.True(pr.Succeeded, string.Join("; ", pr.Errors ?? []));
        Assert.Equal("PRQ00001", pr.Number);

        var addedLine = await service.AddPurchaseRequestLineAsync(
            new AddPurchaseRequestLineCommand(
                pr.Id!.Value,
                seed.Product.Id,
                PurchaseNeedTypes.Stock,
                "PCS",
                10m,
                new DateOnly(2026, 8, 4),
                seed.Supplier.Id,
                100m,
                "Need stock"),
            principal);
        Assert.True(addedLine.Succeeded, string.Join("; ", addedLine.Errors ?? []));

        var request = await db.PurchaseRequests.SingleAsync();
        var submitted = await service.SubmitPurchaseRequestAsync(
            request.Id,
            request.Version,
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        await db.Entry(request).ReloadAsync();
        var approved = await service.ApprovePurchaseRequestAsync(
            request.Id,
            request.Version,
            principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        await db.Entry(request).ReloadAsync();
        Assert.Equal(PurchaseRequestStatuses.Approved, request.Status);

        var requestLine = await db.PurchaseRequestLines.SingleAsync();
        var po = await service.CreatePurchaseOrderFromRequestAsync(
            new CreatePurchaseOrderFromRequestCommand(
                request.Id,
                seed.Supplier.Id,
                seed.PaymentTerm.Id,
                new DateOnly(2026, 7, 29),
                new DateOnly(2026, 8, 5),
                1m,
                0m,
                "PO unit test",
                "po-test-001",
                [
                    new CreatePurchaseOrderLineFromRequestCommand(
                        requestLine.Id,
                        10m,
                        100m,
                        0m,
                        0m,
                        null)
                ]),
            principal);
        Assert.True(po.Succeeded, string.Join("; ", po.Errors ?? []));
        await db.Entry(request).ReloadAsync();
        Assert.Equal(PurchaseRequestStatuses.FullySourced, request.Status);

        var order = await db.PurchaseOrders.SingleAsync();
        var approvedPo = await service.ApprovePurchaseOrderAsync(
            order.Id,
            order.Version,
            principal);
        Assert.True(approvedPo.Succeeded, string.Join("; ", approvedPo.Errors ?? []));
        await db.Entry(order).ReloadAsync();
        Assert.Equal(PurchaseOrderStatuses.Approved, order.Status);

        var poLine = await db.PurchaseOrderLines.SingleAsync();
        var receiptCommand = new CreatePurchaseReceiptCommand(
                order.Id,
                PurchaseReceiptTypes.Goods,
                new DateOnly(2026, 7, 30),
                "Receipt unit test",
                "gr-test-001",
                [
                    new CreatePurchaseReceiptLineCommand(
                        poLine.Id,
                        10m,
                        10m,
                        0m,
                        100m,
                        "{}",
                        null)
                ]);
        if (saveReceiptDraft)
        {
            var draft = await service.CreatePurchaseReceiptAsync(receiptCommand with { SaveAsDraft = true }, principal);
            Assert.True(draft.Succeeded, string.Join("; ", draft.Errors ?? []));
            var saved = await db.PurchaseReceipts.SingleAsync();
            Assert.Equal(PurchaseReceiptStatuses.Draft, saved.Status);
            Assert.Empty(await db.StockLedgerEntries.ToListAsync());
            Assert.Equal(0m, poLine.ReceivedQuantity);
            var edited = await service.CreatePurchaseReceiptAsync(receiptCommand with
            {
                SaveAsDraft = true, DraftId = saved.Id, DraftVersion = saved.Version, Note = "Edited draft"
            }, principal);
            Assert.True(edited.Succeeded, string.Join("; ", edited.Errors ?? []));
            Assert.Equal("Edited draft", (await db.PurchaseReceipts.AsNoTracking().SingleAsync()).Note);
            receiptCommand = receiptCommand with { DraftId = saved.Id, DraftVersion = saved.Version, Note = "Edited draft" };
        }
        var receipt = await service.CreatePurchaseReceiptAsync(receiptCommand, principal);
        Assert.True(receipt.Succeeded, string.Join("; ", receipt.Errors ?? []));
        await db.Entry(order).ReloadAsync();
        Assert.Equal(PurchaseOrderStatuses.Received, order.Status);
        var stockBalance = await db.StockBalances.SingleAsync(
            x => x.ProductId == seed.Product.Id &&
                 x.WarehouseId == seed.Warehouse.Id);
        Assert.Equal(10m, stockBalance.OnHandQuantity);
        Assert.Equal(0m, stockBalance.ReservedQuantity);
        Assert.Equal("A-01-01", stockBalance.Shelf);
        Assert.Equal(2, stockBalance.Version);
        var stockLedger = await db.StockLedgerEntries.SingleAsync();
        Assert.Equal("PurchaseReceipt", stockLedger.MovementType);
        Assert.Equal("PurchaseReceipt", stockLedger.SourceType);
        Assert.Equal(receipt.Number, stockLedger.SourceNumber);
        Assert.Equal(10m, stockLedger.Quantity);
        Assert.Equal(100m, stockLedger.UnitCost);
        Assert.Equal("A-01-01", stockLedger.Shelf);
        Assert.Equal("A-01-01", await db.PurchaseReceiptLines
            .Select(x => x.Shelf)
            .SingleAsync());

        var invoice = await service.CreateSupplierInvoiceAsync(
            new CreateSupplierInvoiceCommand(
                order.Id,
                "SUP-INV-001",
                new DateOnly(2026, 7, 31),
                new DateOnly(2026, 8, 30),
                0m,
                "Invoice unit test",
                "api-test-001",
                [
                    new CreateSupplierInvoiceLineCommand(
                        poLine.Id,
                        null,
                        10m,
                        100m,
                        0m,
                        null)
                ]),
            principal);
        Assert.True(invoice.Succeeded, string.Join("; ", invoice.Errors ?? []));
        var supplierInvoice = await db.SupplierInvoices.SingleAsync();
        Assert.Equal(SupplierInvoiceStatuses.Matched, supplierInvoice.Status);

        var approvedInvoice = await service.ApproveSupplierInvoiceAsync(
            supplierInvoice.Id,
            supplierInvoice.Version,
            principal);
        Assert.True(approvedInvoice.Succeeded, string.Join("; ", approvedInvoice.Errors ?? []));
        await db.Entry(supplierInvoice).ReloadAsync();
        Assert.Equal(SupplierInvoiceStatuses.Approved, supplierInvoice.Status);
        Assert.NotNull(supplierInvoice.OpenItemId);
        Assert.Equal(1, await db.OpenItems.CountAsync(x =>
            x.ItemType == OpenItemTypes.Payable &&
            x.SourceType == "SupplierInvoice"));
        Assert.Equal(saveReceiptDraft ? 11 : 9, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Purchasing));
    }

    [Fact]
    public async Task Receipt_rejects_quantity_above_po_remaining()
    {
        await using var db = CreateDatabase();
        var seed = await CreateApprovedOrderAsync(db);
        var service = Service(db);
        var result = await service.CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                seed.Order.Id,
                PurchaseReceiptTypes.Goods,
                new DateOnly(2026, 7, 30),
                null,
                null,
                [
                    new CreatePurchaseReceiptLineCommand(
                        seed.OrderLine.Id,
                        11m,
                        11m,
                        0m,
                        100m,
                        "{}",
                        null)
                ]),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("melebihi sisa", string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.PurchaseReceipts.CountAsync());
    }

    [Fact]
    public async Task Service_receipt_does_not_post_inventory_balance_or_ledger()
    {
        await using var db = CreateDatabase();
        var seed = await CreateApprovedOrderAsync(
            db,
            PurchaseNeedTypes.Service,
            isInventoryProduct: false);
        var service = Service(db);

        var result = await service.CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                seed.Order.Id,
                PurchaseReceiptTypes.Service,
                new DateOnly(2026, 7, 30),
                null,
                null,
                [
                    new CreatePurchaseReceiptLineCommand(
                        seed.OrderLine.Id,
                        10m,
                        10m,
                        0m,
                        100m,
                        "{}",
                        null)
                ]),
            Principal(seed.User));

        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.StockBalances.CountAsync());
        Assert.Equal(0, await db.StockLedgerEntries.CountAsync());
    }

    [Fact]
    public async Task Stock_receipt_rejects_missing_warehouse_without_mutating()
    {
        await using var db = CreateDatabase();
        var seed = await CreateDraftOrderAsync(
            db,
            PurchaseNeedTypes.Stock,
            isInventoryProduct: true,
            withWarehouse: false);
        seed.Order.Status = PurchaseOrderStatuses.Approved;
        seed.Order.ApprovedAt = DateTime.UtcNow;
        seed.Order.ApprovedBy = seed.User.Id;
        await db.SaveChangesAsync();
        var service = Service(db);

        var result = await service.CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                seed.Order.Id,
                PurchaseReceiptTypes.Goods,
                new DateOnly(2026, 7, 30),
                null,
                null,
                [
                    new CreatePurchaseReceiptLineCommand(
                        seed.OrderLine.Id,
                        10m,
                        10m,
                        0m,
                        100m,
                        "{}",
                        null)
                ]),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("Warehouse wajib", string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.PurchaseReceipts.CountAsync());
        Assert.Equal(0m, seed.OrderLine.ReceivedQuantity);
        Assert.Equal(0, await db.StockBalances.CountAsync());
        Assert.Equal(0, await db.StockLedgerEntries.CountAsync());
    }

    [Fact]
    public async Task Stock_purchase_order_requires_warehouse_before_approval()
    {
        await using var db = CreateDatabase();
        var seed = await CreateDraftOrderAsync(
            db,
            PurchaseNeedTypes.Stock,
            isInventoryProduct: true,
            withWarehouse: false);

        var result = await Service(db).ApprovePurchaseOrderAsync(
            seed.Order.Id,
            seed.Order.Version,
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains(
            "Warehouse wajib dipilih pada Purchase Order",
            string.Join("; ", result.Errors ?? []));
        Assert.Equal(PurchaseOrderStatuses.Draft, seed.Order.Status);
    }

    [Fact]
    public async Task Stock_purchase_request_does_not_require_warehouse()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);

        var created = await service.CreatePurchaseRequestAsync(
            new CreatePurchaseRequestCommand(
                seed.Branch.Id,
                seed.Department.Id,
                null,
                seed.Currency.Id,
                null,
                new DateOnly(2026, 8, 27),
                new DateOnly(2026, 9, 3),
                "Manual",
                null,
                "Kebutuhan stock tanpa alokasi warehouse",
                "pr-without-warehouse"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));

        var addedLine = await service.AddPurchaseRequestLineAsync(
            new AddPurchaseRequestLineCommand(
                created.Id!.Value,
                seed.Product.Id,
                PurchaseNeedTypes.Stock,
                "PCS",
                5m,
                new DateOnly(2026, 9, 3),
                null,
                100m,
                "Minat pembelian stock"),
            principal);
        Assert.True(addedLine.Succeeded, string.Join("; ", addedLine.Errors ?? []));

        var request = await db.PurchaseRequests.SingleAsync();
        Assert.Null(request.WarehouseId);

        var submitted = await service.SubmitPurchaseRequestAsync(
            request.Id,
            request.Version,
            principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));

        await db.Entry(request).ReloadAsync();
        var approved = await service.ApprovePurchaseRequestAsync(
            request.Id,
            request.Version,
            principal);
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        Assert.Null(request.WarehouseId);
    }

    [Fact]
    public async Task Stock_receipt_rejects_product_without_default_shelf()
    {
        await using var db = CreateDatabase();
        var seed = await CreateApprovedOrderAsync(db);
        db.WarehouseProductLocations.RemoveRange(db.WarehouseProductLocations);
        await db.SaveChangesAsync();

        var result = await Service(db).CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                seed.Order.Id,
                PurchaseReceiptTypes.Goods,
                new DateOnly(2026, 7, 30),
                null,
                null,
                [
                    new CreatePurchaseReceiptLineCommand(
                        seed.OrderLine.Id,
                        10m,
                        10m,
                        0m,
                        100m,
                        "{}",
                        null)
                ]),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("Shelf default Goods Receipt", string.Join("; ", result.Errors ?? []));
        Assert.Empty(db.PurchaseReceipts);
        Assert.Empty(db.StockLedgerEntries);
    }

    [Fact]
    public async Task Supplier_invoice_rejects_quantity_above_received()
    {
        await using var db = CreateDatabase();
        var seed = await CreateReceivedOrderAsync(db);
        var service = Service(db);
        var result = await service.CreateSupplierInvoiceAsync(
            new CreateSupplierInvoiceCommand(
                seed.Order.Id,
                "SUP-INV-OVER",
                new DateOnly(2026, 7, 31),
                new DateOnly(2026, 8, 30),
                0m,
                null,
                null,
                [
                    new CreateSupplierInvoiceLineCommand(
                        seed.OrderLine.Id,
                        null,
                        11m,
                        100m,
                        0m,
                        null)
                ]),
            Principal(seed.User));

        Assert.False(result.Succeeded);
        Assert.Contains("melebihi receipt", string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.SupplierInvoices.CountAsync());
    }

    [Fact]
    public async Task Db_context_rejects_physical_purchase_order_delete()
    {
        await using var db = CreateDatabase();
        var seed = await CreateApprovedOrderAsync(db);
        db.PurchaseOrders.Remove(seed.Order);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        Assert.Contains("tidak boleh dihapus fisik", exception.Message);
    }

    private static async Task<ReceivedOrderState> CreateReceivedOrderAsync(
        ApplicationDbContext db)
    {
        var seed = await CreateApprovedOrderAsync(db);
        var service = Service(db);
        var result = await service.CreatePurchaseReceiptAsync(
            new CreatePurchaseReceiptCommand(
                seed.Order.Id,
                PurchaseReceiptTypes.Goods,
                new DateOnly(2026, 7, 30),
                null,
                null,
                [
                    new CreatePurchaseReceiptLineCommand(
                        seed.OrderLine.Id,
                        10m,
                        10m,
                        0m,
                        100m,
                        "{}",
                        null)
                ]),
            Principal(seed.User));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        await db.Entry(seed.Order).ReloadAsync();
        await db.Entry(seed.OrderLine).ReloadAsync();
        return new ReceivedOrderState(
            seed.User,
            seed.Order,
            seed.OrderLine);
    }

    private static async Task<ApprovedOrderState> CreateApprovedOrderAsync(
        ApplicationDbContext db,
        string needType = PurchaseNeedTypes.Stock,
        bool isInventoryProduct = true,
        bool withWarehouse = true)
    {
        var state = await CreateDraftOrderAsync(
            db,
            needType,
            isInventoryProduct,
            withWarehouse);
        var approved = await Service(db).ApprovePurchaseOrderAsync(
            state.Order.Id,
            state.Order.Version,
            Principal(state.User));
        Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
        await db.Entry(state.Order).ReloadAsync();
        return state;
    }

    private static async Task<ApprovedOrderState> CreateDraftOrderAsync(
        ApplicationDbContext db,
        string needType = PurchaseNeedTypes.Stock,
        bool isInventoryProduct = true,
        bool withWarehouse = true)
    {
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        if (!isInventoryProduct)
        {
            seed.Product.ProductType = "Service";
            seed.Product.IsInventoryItem = false;
            seed.Product.IsSellable = false;
            await db.SaveChangesAsync();
        }
        var request = new PurchaseRequest
        {
            Number = "PRQ00001",
            RequestDate = new DateOnly(2026, 7, 28),
            RequiredDate = new DateOnly(2026, 8, 4),
            RequesterUserId = seed.User.Id,
            BranchId = seed.Branch.Id,
            DepartmentId = seed.Department.Id,
            WarehouseId = withWarehouse ? seed.Warehouse.Id : null,
            CurrencyId = seed.Currency.Id,
            EstimatedTotal = 1000m,
            Status = PurchaseRequestStatuses.Approved,
            SourceType = "Manual",
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        var requestLine = new PurchaseRequestLine
        {
            PurchaseRequestId = request.Id,
            LineNumber = 1,
            ProductId = seed.Product.Id,
            NeedType = needType,
            Uom = "PCS",
            RequestedQuantity = 10m,
            EstimatedUnitPrice = 100m,
            RequiredDate = request.RequiredDate,
            CreatedBy = seed.User.Id
        };
        db.PurchaseRequests.Add(request);
        db.PurchaseRequestLines.Add(requestLine);
        await db.SaveChangesAsync();

        var created = await service.CreatePurchaseOrderFromRequestAsync(
            new CreatePurchaseOrderFromRequestCommand(
                request.Id,
                seed.Supplier.Id,
                seed.PaymentTerm.Id,
                new DateOnly(2026, 7, 29),
                new DateOnly(2026, 8, 5),
                1m,
                0m,
                null,
                null,
                [
                    new CreatePurchaseOrderLineFromRequestCommand(
                        requestLine.Id,
                        10m,
                        100m,
                        0m,
                        0m,
                        null)
                ]),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var order = await db.PurchaseOrders.SingleAsync();
        var orderLine = await db.PurchaseOrderLines.SingleAsync();
        return new ApprovedOrderState(
            seed.User,
            order,
            orderLine);
    }

    private static PurchasingService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new TransactionNumberService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        if (SspRelationalTestDatabase.TryCreate() is { } relational) return relational;
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "purchase-tester",
            NormalizedUserName = "PURCHASE-TESTER",
            Email = "purchase@example.test",
            NormalizedEmail = "PURCHASE@EXAMPLE.TEST",
            EmailCanonical = "purchase@example.test",
            FullName = "Purchase Tester",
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
        var supplier = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Supplier Test",
            PartnerType = "Supplier",
            IsActive = true
        };
        var product = new Product
        {
            Code = "PR0001",
            Name = "Inventory Item",
            ProductType = "Stock",
            DefaultUom = "PCS",
            IsPurchasable = true,
            IsInventoryItem = true,
            IsActive = true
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
        db.WarehouseProductLocations.Add(new WarehouseProductLocation
        {
            WarehouseId = warehouse.Id,
            ProductId = product.Id,
            Shelf = "A-01-01",
            UpdatedBy = user.Id
        });
        db.BusinessPartners.Add(supplier);
        db.Products.Add(product);
        db.PaymentTerms.Add(paymentTerm);
        db.PaymentTermLines.Add(paymentTermLine);
        await db.SaveChangesAsync();
        await SupplierQualificationTestSupport.PrepareDefaultAsync(db);
        return new SeedState(
            user,
            branch,
            department,
            warehouse,
            supplier,
            product,
            currency,
            paymentTerm);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser User,
        Branch Branch,
        Department Department,
        Warehouse Warehouse,
        BusinessPartner Supplier,
        Product Product,
        Currency Currency,
        PaymentTerm PaymentTerm);

    private sealed record ApprovedOrderState(
        ApplicationUser User,
        PurchaseOrder Order,
        PurchaseOrderLine OrderLine);

    private sealed record ReceivedOrderState(
        ApplicationUser User,
        PurchaseOrder Order,
        PurchaseOrderLine OrderLine);
}
