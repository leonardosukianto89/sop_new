using System.Security.Claims;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Printing;
using SOPDB.Persistence;
using SOPDB.Printing;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class DocumentPrintServiceTests
{
    [Fact]
    public async Task Print_requires_view_permission_before_loading_document()
    {
        await using var db = Database();
        var checker = new TestPermissions(false);
        var result = await new DocumentPrintService(db, checker).GetAsync(User(), "purchase-order", Guid.NewGuid());
        Assert.Equal(DocumentPrintStatus.Forbidden, result.Status);
        Assert.Null(result.Document);
        Assert.Equal((PermissionResources.Purchasing, PermissionActions.View), checker.LastCheck);
    }

    [Theory]
    [InlineData("id", "214,80")]
    [InlineData("en", "214.80")]
    public async Task Purchase_order_print_uses_stored_totals_company_partner_and_ordered_lines_without_writes(string language, string total)
    {
        using var culture = new DisplayCulture(language);
        await using var db = Database();
        var s = await SeedAsync(db);
        var order = new PurchaseOrder
        {
            Number = "PO-PRINT-01", SupplierId = s.Partner.Id, BranchId = s.Branch.Id,
            DepartmentId = s.Department.Id, WarehouseId = s.Warehouse.Id, CurrencyId = s.Currency.Id,
            OrderDate = new(2026, 10, 13), RequiredDate = new(2026, 10, 20),
            SubtotalAmount = 180m, DiscountAmount = 20m, TaxAmount = 19.8m, FreightAmount = 15m,
            TotalAmount = 214.8m, CreatedBy = s.User.Id, UpdatedBy = s.User.Id
        };
        db.Add(order);
        db.AddRange(new PurchaseOrderLine { PurchaseOrderId = order.Id, ProductId = s.Product.Id, LineNumber = 2, OrderedQuantity = 1m, UnitPrice = 80m, LineTotal = 80m },
            new PurchaseOrderLine { PurchaseOrderId = order.Id, ProductId = s.Product.Id, LineNumber = 1, OrderedQuantity = 1m, UnitPrice = 100m, LineTotal = 100m });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var auditCount = await db.AuditLogs.CountAsync();

        var result = await Service(db).GetAsync(User(), "purchase-order", order.Id);
        Assert.Equal(DocumentPrintStatus.Found, result.Status);
        var d = result.Document!;
        Assert.Equal("PT Print Test", d.Company!.Name);
        Assert.Contains("Print Partner", d.Partner!.Name);
        Assert.Equal("13/10/2026", d.Date);
        Assert.Equal("1", d.Rows[0][0]);
        Assert.Equal("2", d.Rows[1][0]);
        Assert.Equal(total, d.Totals[^1].Value);
        Assert.Equal("IDR", d.Currency);
        Assert.DoesNotContain(db.ChangeTracker.Entries(), x => x.State != EntityState.Unchanged);
        Assert.Equal(auditCount, await db.AuditLogs.CountAsync());
        Assert.Equal(1, (await db.PurchaseOrders.SingleAsync()).Version);
    }

    [Theory]
    [InlineData("id", "2,5")]
    [InlineData("en", "2.5")]
    public async Task Delivery_print_lists_linked_orders_quantity_and_no_prices(string language, string quantity)
    {
        using var culture = new DisplayCulture(language);
        await using var db = Database();
        var s = await SeedAsync(db);
        var delivery = new OrderDelivery { Number = "DO-PRINT-01", CustomerId = s.Partner.Id,
            DeliveryDate = new(2026, 10, 13), Status = OrderDeliveryStatuses.Ready,
            CreatedBy = s.User.Id, UpdatedBy = s.User.Id };
        db.AddRange(delivery,
            new SalesOrderDelivery { SalesOrderId = s.Order.Id, OrderDeliveryId = delivery.Id },
            new OrderDeliveryLine { OrderDeliveryId = delivery.Id, SalesOrderLineId = s.OrderLine.Id,
                ProductId = s.Product.Id, LineNumber = 1, Quantity = 2.5m });
        await db.SaveChangesAsync();

        var d = (await Service(db).GetAsync(User(), "delivery-order", delivery.Id)).Document!;
        Assert.Contains(d.Fields, x => x.Label == "Sales Order" && x.Value == s.Order.Number);
        Assert.Equal(quantity, d.Rows.Single()[2]);
        Assert.Contains("Test Product", d.Rows.Single()[1]);
        Assert.Empty(d.Totals);
        Assert.DoesNotContain(d.Columns, x => x.Label is "Harga" or "Pajak" or "Jumlah");
    }

    [Theory]
    [InlineData("id", "100,00")]
    [InlineData("en", "100.00")]
    public async Task Quotation_print_excludes_internal_notes_and_preserves_terms_and_totals(string language, string total)
    {
        using var culture = new DisplayCulture(language);
        await using var db = Database();
        var s = await SeedAsync(db);
        s.Quotation.Notes = "Internal margin information";
        s.Quotation.TermsAndConditions = "Bayar dalam 30 hari.\nPengiriman setelah konfirmasi.";
        s.Quotation.GrandTotal = 100m;
        db.Add(new QuotationLine { QuotationId = s.Quotation.Id, ProductId = s.Product.Id,
            LineNumber = 1, Description = "Test Product", Quantity = 1m, BaseUnitPrice = 100m,
            UnitPrice = 100m, LineTotal = 100m, IsAlternative = true });
        await db.SaveChangesAsync();

        var d = (await Service(db).GetAsync(User(), "quotation", s.Quotation.Id)).Document!;
        Assert.Null(d.Notes);
        Assert.Equal(s.Quotation.TermsAndConditions, d.Terms);
        Assert.Contains("Alternatif", d.Rows.Single()[1]);
        Assert.Equal(total, d.Totals[^1].Value);
    }

    [Theory]
    [InlineData(true, "Draft", "")]
    [InlineData(false, "Draft", "25")]
    [InlineData(true, "Posted", "25")]
    public async Task Stock_count_print_honours_blind_count(bool blind, string status, string expectedSystemQty)
    {
        await using var db = Database();
        var s = await SeedAsync(db);
        var count = new InventoryStockCount { Number = "SC-PRINT-01", WarehouseId = s.Warehouse.Id,
            Status = status, IsBlindCount = blind, CountDate = new(2026, 10, 13) };
        db.AddRange(count, new InventoryStockCountLine { InventoryStockCountId = count.Id,
            ProductId = s.Product.Id, LineNumber = 1, SystemQuantity = 25m, CountedQuantity = 23m });
        await db.SaveChangesAsync();
        var d = (await Service(db).GetAsync(User(), "stock-count", count.Id)).Document!;
        Assert.Equal(expectedSystemQty, d.Rows.Single()[3]);
        if (blind && status != "Posted") Assert.Equal("", d.Rows.Single()[5]);
    }

    [Fact]
    public async Task Deleted_sales_order_and_unknown_print_kind_are_not_available()
    {
        await using var db = Database();
        var s = await SeedAsync(db);
        s.Order.IsDeleted = true;
        await db.SaveChangesAsync();
        Assert.Equal(DocumentPrintStatus.NotFound, (await Service(db).GetAsync(User(), "sales-order", s.Order.Id)).Status);
        Assert.Equal(DocumentPrintStatus.Unsupported, (await Service(db).GetAsync(User(), "company", s.Order.Id)).Status);
    }

    private sealed class DisplayCulture : IDisposable
    {
        private readonly CultureInfo previous = CultureInfo.CurrentUICulture;
        public DisplayCulture(string language) => CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        public void Dispose() => CultureInfo.CurrentUICulture = previous;
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static DocumentPrintService Service(ApplicationDbContext db) => new(db, new TestPermissions(true));
    private static ClaimsPrincipal User() => new(new ClaimsIdentity([], "Test"));

    private static async Task<Seed> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "print.tester", Email = "print@example.test", EmailCanonical = "print@example.test", FullName = "Print Tester", Status = UserStatuses.Active };
        var currency = new Currency { Code = "CUR-PRINT", CurrencyCode = "IDR", Name = "Rupiah", Symbol = "Rp" };
        var company = new Company { Code = "CO-PRINT", LegalName = "PT Print Test", DisplayName = "Print Test", BaseCurrencyId = currency.Id, Address = "Jl. Test 1" };
        var branch = new Branch { Code = "BR-PRINT", Name = "Print Branch", CompanyId = company.Id };
        var department = new Department { Code = "DEP-PRINT", Name = "Print Department", CompanyId = company.Id, BranchId = branch.Id };
        var warehouse = new Warehouse { Code = "WH-PRINT", Name = "Print Warehouse", BranchId = branch.Id };
        var partner = new BusinessPartner { Code = "BP-PRINT", Name = "Print Partner", PartnerType = "Both", Address = "Jl. Customer 2" };
        var product = new Product { Code = "PRD-PRINT", Name = "Test Product", ProductType = "Stock", DefaultUom = "PCS", IsSellable = true, IsPurchasable = true };
        var opportunity = new Opportunity { Number = "OPP-PRINT", Title = "Print Opportunity", BusinessPartnerId = partner.Id,
            OwnerUserId = user.Id, BranchId = branch.Id, CurrencyId = currency.Id, CreatedBy = user.Id, UpdatedBy = user.Id,
            ExpectedCloseDate = new(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc) };
        var quotation = new Quotation { Number = "QT-PRINT", OpportunityId = opportunity.Id, CustomerId = partner.Id,
            BranchId = branch.Id, CurrencyId = currency.Id, QuotationDate = new(2026, 10, 13, 0, 0, 0, DateTimeKind.Utc),
            ValidUntil = new(2026, 11, 13, 0, 0, 0, DateTimeKind.Utc), CreatedBy = user.Id, UpdatedBy = user.Id };
        var order = new SalesOrder { Number = "SO-PRINT", QuotationId = quotation.Id, CustomerId = partner.Id, BranchId = branch.Id,
            CurrencyId = currency.Id, OrderDate = new(2026, 10, 13, 0, 0, 0, DateTimeKind.Utc), CreatedBy = user.Id, UpdatedBy = user.Id };
        var orderLine = new SalesOrderLine { SalesOrderId = order.Id, ProductId = product.Id,
            Description = "Test Product", LineNumber = 1, Quantity = 10m, BaseUnitPrice = 123m, UnitPrice = 123m, LineTotal = 1230m };
        db.AddRange(user, currency, company, branch, department, warehouse, partner, product, opportunity, quotation, order, orderLine);
        await db.SaveChangesAsync();
        return new(user, currency, branch, department, warehouse, partner, product, quotation, order, orderLine);
    }

    private sealed class TestPermissions(bool allowed) : IPermissionChecker
    {
        public (string Resource, string Action)? LastCheck { get; private set; }
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action)
        {
            LastCheck = (resource, action);
            return Task.FromResult(allowed);
        }
    }

    private sealed record Seed(ApplicationUser User, Currency Currency, Branch Branch, Department Department,
        Warehouse Warehouse, BusinessPartner Partner, Product Product, Quotation Quotation,
        SalesOrder Order, SalesOrderLine OrderLine);
}
