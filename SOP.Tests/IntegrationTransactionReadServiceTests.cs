using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed class IntegrationTransactionReadServiceTests
{
    [Theory]
    [InlineData("quotations")]
    [InlineData("sales-orders")]
    [InlineData("sales-invoices")]
    [InlineData("payments")]
    [InlineData("purchase-requests")]
    [InlineData("purchase-orders")]
    [InlineData("purchase-receipts")]
    [InlineData("supplier-invoices")]
    public async Task Get_supports_active_transaction_document_types(string documentType)
    {
        await using var db = CreateDatabase();
        var id = SeedDocument(db, documentType);
        await db.SaveChangesAsync();
        var service = Service(db, allow: true);

        var result = await service.GetAsync(
            documentType,
            id,
            null,
            Principal());

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.True(result.Version > 0);
        Assert.NotNull(result.Payload);
        Assert.True(result.Payload!.ContainsKey("number"));
        Assert.True(result.Payload.ContainsKey("etag"));
    }

    [Fact]
    public async Task Get_applies_field_filter_to_header_and_line_fields()
    {
        await using var db = CreateDatabase();
        var id = Guid.NewGuid();
        db.SalesOrders.Add(new SalesOrder
        {
            Id = id,
            Number = "SO00042",
            QuotationId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            CurrencyId = Guid.NewGuid(),
            Status = SalesOrderStatuses.Draft,
            OrderDate = new DateTime(2026, 7, 29, 0, 0, 0, DateTimeKind.Utc),
            GrandTotal = 123m,
            Version = 7
        });
        db.SalesOrderLines.Add(new SalesOrderLine
        {
            SalesOrderId = id,
            LineNumber = 1,
            Description = "Integration test sales order line",
            ProductId = Guid.NewGuid(),
            Quantity = 3m,
            BaseUnitPrice = 41m,
            UnitPrice = 41m,
            LineTotal = 123m,
            FulfillmentStatus = "Open"
        });
        await db.SaveChangesAsync();
        var service = Service(db, allow: true);

        var result = await service.GetAsync(
            "sales-orders",
            id,
            "number,status,line.quantity",
            Principal());

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(7, result.Version);
        var payload = result.Payload!;
        Assert.Equal("SO00042", payload["number"]);
        Assert.Equal(SalesOrderStatuses.Draft, payload["status"]);
        Assert.False(payload.ContainsKey("grandTotal"));
        Assert.False(payload.ContainsKey("id"));

        var lines = Assert.IsType<List<Dictionary<string, object?>>>(payload["lines"]);
        var line = Assert.Single(lines);
        Assert.Equal(3m, line["quantity"]);
        Assert.False(line.ContainsKey("productId"));
        Assert.False(line.ContainsKey("id"));
    }

    [Theory]
    [InlineData("quotations")]
    [InlineData("sales-orders")]
    [InlineData("sales-invoices")]
    [InlineData("payments")]
    [InlineData("purchase-requests")]
    [InlineData("purchase-orders")]
    [InlineData("purchase-receipts")]
    [InlineData("supplier-invoices")]
    public async Task List_supports_active_transaction_document_types_with_paging_and_fields(
        string documentType)
    {
        await using var db = CreateDatabase();
        for (var index = 0; index < 3; index++)
        {
            SeedDocument(db, documentType);
        }
        await db.SaveChangesAsync();
        var service = Service(db, allow: true);

        var result = await service.ListAsync(
            documentType,
            page: 1,
            pageSize: 2,
            fields: "number,status",
            Principal());

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(1, result.Page);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
        foreach (var item in result.Items)
        {
            Assert.True(item.ContainsKey("number"));
            Assert.True(item.ContainsKey("status"));
            Assert.False(item.ContainsKey("id"));
            Assert.False(item.ContainsKey("etag"));
        }
    }

    [Fact]
    public async Task Get_rejects_when_role_cannot_view_resource()
    {
        await using var db = CreateDatabase();
        var id = SeedDocument(db, "payments");
        await db.SaveChangesAsync();
        var service = Service(db, allow: false);

        var result = await service.GetAsync(
            "payments",
            id,
            null,
            Principal());

        Assert.False(result.Succeeded);
        Assert.Equal(403, result.StatusCode);
        Assert.Equal("permission_denied", result.ErrorCode);
    }

    [Fact]
    public async Task List_rejects_when_role_cannot_view_resource()
    {
        await using var db = CreateDatabase();
        SeedDocument(db, "payments");
        await db.SaveChangesAsync();
        var service = Service(db, allow: false);

        var result = await service.ListAsync(
            "payments",
            page: null,
            pageSize: null,
            fields: null,
            Principal());

        Assert.False(result.Succeeded);
        Assert.Equal(403, result.StatusCode);
        Assert.Equal("permission_denied", result.ErrorCode);
    }

    [Fact]
    public async Task List_normalizes_invalid_paging()
    {
        await using var db = CreateDatabase();
        SeedDocument(db, "payments");
        await db.SaveChangesAsync();
        var service = Service(db, allow: true);

        var result = await service.ListAsync(
            "payments",
            page: -7,
            pageSize: 999,
            fields: null,
            Principal());

        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.Equal(1, result.Page);
        Assert.Equal(200, result.PageSize);
        Assert.Equal(1, result.TotalCount);
        Assert.Single(result.Items);
    }

    private static Guid SeedDocument(ApplicationDbContext db, string documentType)
    {
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        var branch = new Branch { Code = "BR-TEST", Name = "Test Branch", CompanyId = company.Id };
        db.AddRange(company, branch);
        var id = Guid.NewGuid();
        switch (documentType)
        {
            case "quotations":
                db.Quotations.Add(new Quotation
                {
                    Id = id,
                    Number = "Q00001",
                    BranchId = branch.Id,
                    OpportunityId = Guid.NewGuid(),
                    CustomerId = Guid.NewGuid(),
                    CurrencyId = Guid.NewGuid(),
                    QuotationDate = DateTime.UtcNow,
                    ValidUntil = DateTime.UtcNow.AddDays(7),
                    Version = 3
                });
                break;
            case "sales-orders":
                db.SalesOrders.Add(new SalesOrder
                {
                    Id = id,
                    Number = "SO00001",
                    BranchId = branch.Id,
                    QuotationId = Guid.NewGuid(),
                    CustomerId = Guid.NewGuid(),
                    CurrencyId = Guid.NewGuid(),
                    OrderDate = DateTime.UtcNow,
                    Version = 3
                });
                break;
            case "sales-invoices":
                db.SalesInvoices.Add(new SalesInvoice
                {
                    Id = id,
                    Number = "SI00001",
                    BranchId = branch.Id,
                    CustomerId = Guid.NewGuid(),
                    CurrencyId = Guid.NewGuid(),
                    SubtotalAmount = 100m,
                    TotalAmount = 100m,
                    Version = 3
                });
                break;
            case "payments":
                db.Payments.Add(new Payment
                {
                    Id = id,
                    Number = "PAY00001",
                    BranchId = branch.Id,
                    CurrencyId = Guid.NewGuid(),
                    PaymentMethodId = Guid.NewGuid(),
                    Amount = 100m,
                    Version = 3
                });
                break;
            case "purchase-requests":
                db.PurchaseRequests.Add(new PurchaseRequest
                {
                    Id = id,
                    Number = "PRQ00001",
                    RevisionNo = 1,
                    RequesterUserId = Guid.NewGuid(),
                    BranchId = branch.Id,
                    DepartmentId = Guid.NewGuid(),
                    CurrencyId = Guid.NewGuid(),
                    Version = 3
                });
                break;
            case "purchase-orders":
                db.PurchaseOrders.Add(new PurchaseOrder
                {
                    Id = id,
                    Number = "PO00001",
                    RevisionNo = 1,
                    SupplierId = Guid.NewGuid(),
                    BranchId = branch.Id,
                    DepartmentId = Guid.NewGuid(),
                    CurrencyId = Guid.NewGuid(),
                    Version = 3
                });
                break;
            case "purchase-receipts":
                db.PurchaseReceipts.Add(new PurchaseReceipt
                {
                    Id = id,
                    Number = "GR00001",
                    PurchaseOrderId = Guid.NewGuid(),
                    SupplierId = Guid.NewGuid(),
                    BranchId = branch.Id,
                    CurrencyId = Guid.NewGuid(),
                    Version = 3
                });
                break;
            case "supplier-invoices":
                db.SupplierInvoices.Add(new SupplierInvoice
                {
                    Id = id,
                    Number = "API00001",
                    SupplierInvoiceNumber = "SUP-INV-001",
                    SupplierId = Guid.NewGuid(),
                    BranchId = branch.Id,
                    PurchaseOrderId = Guid.NewGuid(),
                    CurrencyId = Guid.NewGuid(),
                    SubtotalAmount = 100m,
                    TotalAmount = 100m,
                    Version = 3
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(documentType),
                    documentType,
                    "Document type test tidak dikenali.");
        }
        return id;
    }

    private static IntegrationTransactionReadService Service(
        ApplicationDbContext db,
        bool allow) =>
        new(
            db,
            new StaticPermissionChecker(allow),
            new FieldAccessService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ClaimsPrincipal Principal() =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "integration-test")],
            "Test"));

    private sealed class StaticPermissionChecker(bool allow) : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(allow);
    }
}
