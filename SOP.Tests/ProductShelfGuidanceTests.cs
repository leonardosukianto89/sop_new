using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed class ProductShelfGuidanceTests
{
    [Fact]
    public async Task Goods_issue_reloads_persisted_location_targets_after_invalid_post_and_preserves_quantity_selection()
    {
        await using var db = Database(); var (user, product, warehouse, principal) = await SeedAsync(db);
        var customer = new BusinessPartner { Code = "BP1", Name = "Customer" };
        var order = new SalesOrder { Number = "SO1", CustomerId = customer.Id, Status = "Confirmed", CreatedBy = user.Id, OrderDate = new(2026, 11, 2), Subtotal = 300, GrandTotal = 300,
            SubmittedAt = new(2026, 11, 2, 8, 0, 0, DateTimeKind.Utc), SubmittedBy = user.Id, ConfirmedAt = new(2026, 11, 2, 9, 0, 0, DateTimeKind.Utc), ConfirmedBy = user.Id };
        var line = new SalesOrderLine { SalesOrderId = order.Id, WarehouseId = warehouse.Id, ProductId = product.Id, Quantity = 3, ReservedQuantity = 2, UnitPrice = 100, BaseUnitPrice = 100, LineNumber = 1, Description = "Existing product", LineTotal = 300 };
        db.AddRange(customer, order, line); await db.SaveChangesAsync();
        var page = new SOP.Pages.SalesOrders.CreateGoodsIssueModel(db, null!, new PermissionChecker(db)) { SalesOrderId = order.Id, PageContext = Context(principal) };
        Assert.IsType<PageResult>(await page.OnGetAsync()); Assert.True(page.CanConfigureLocations);
        Assert.Equal(warehouse.Id, page.LocationTargets[line.Id].WarehouseId); Assert.Equal(product.Id, page.LocationTargets[line.Id].ProductId);
        var posted = page.Input.Lines.Single(); posted.IsSelected = false; posted.Quantity = 0.75m; posted.ProductLabel = "FORGED"; posted.WarehouseLabel = "FORGED"; posted.Shelf = "FORGED";
        page.ModelState.AddModelError("Input.IssueDate", "Invalid date");
        Assert.IsType<PageResult>(await page.OnPostAsync(default));
        var reloaded = page.Input.Lines.Single(); Assert.False(reloaded.IsSelected); Assert.Equal(0.75m, reloaded.Quantity);
        Assert.Equal("PR1 · Product", reloaded.ProductLabel); Assert.Equal("WH1 · Warehouse", reloaded.WarehouseLabel); Assert.Null(reloaded.Shelf);
        Assert.Equal(warehouse.Id, page.LocationTargets[line.Id].WarehouseId); Assert.Empty(await db.SalesGoodsIssues.ToListAsync());
    }

    [Fact]
    public async Task Configuration_link_prefills_only_an_active_inventory_product()
    {
        await using var db = Database(); var (_, product, warehouse, principal) = await SeedAsync(db);
        var page = new SOP.Pages.MasterData.AssignWarehouseProductModel(db, new PermissionChecker(db), new SOPDB.Services.AuditService(db))
        { ParentType = "warehouse", ParentId = warehouse.Id, ProductId = product.Id, PageContext = Context(principal) };
        Assert.IsType<PageResult>(await page.OnGetAsync()); Assert.Equal(warehouse.Id, page.Input.WarehouseId); Assert.Equal(product.Id, page.Input.ProductId);
        product.IsActive = false; await db.SaveChangesAsync();
        Assert.IsType<NotFoundResult>(await page.OnGetAsync()); Assert.Empty(await db.WarehouseProductLocations.ToListAsync());
    }

    [Theory]
    [InlineData("Sales", true, false, false)]
    [InlineData("Sales", false, true, true)]
    [InlineData("Purchase", false, true, false)]
    [InlineData("Purchase", true, false, true)]
    public async Task Return_guidance_uses_the_document_direction_and_actual_product_location(string direction, bool receipt, bool issue, bool missing)
    {
        await using var db = Database(); var (user, product, warehouse, principal) = await SeedAsync(db);
        var document = new TradeReturn { Number = "RET1", Direction = direction, WarehouseId = warehouse.Id, CreatedBy = user.Id };
        db.AddRange(document, new TradeReturnLine { TradeReturnId = document.Id, ProductId = product.Id, Quantity = 1 },
            new WarehouseProductLocation { ProductId = product.Id, WarehouseId = warehouse.Id, Shelf = "ACTUAL", IsActive = true, IsDefaultReceipt = receipt, IsDefaultIssue = issue });
        await db.SaveChangesAsync();
        var page = new SOP.Pages.Returns.OverviewModel(db, null!, new PermissionChecker(db)) { Id = document.Id, PageContext = Context(principal) };
        Assert.IsType<PageResult>(await page.OnGetAsync()); Assert.True(page.CanConfigureLocations);
        Assert.Equal(missing ? 1 : 0, page.MissingLocations.Count);
        if (missing) Assert.Equal(product.Id, page.MissingLocations.Single().ProductId);
        Assert.Equal("Draft", document.Status); Assert.Empty(await db.StockLedgerEntries.ToListAsync());
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("location-guidance-" + Guid.NewGuid()).Options);
    private static PageContext Context(ClaimsPrincipal principal) => new() { HttpContext = new DefaultHttpContext { User = principal } };
    private static async Task<(ApplicationUser, Product, Warehouse, ClaimsPrincipal)> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser { UserName = "shelf-admin", FullName = "Admin", IsBuiltinAdmin = true, Status = "Active" };
        var product = new Product { Code = "PR1", Name = "Product", IsActive = true, IsInventoryItem = true, TrackingType = "None" };
        var company = new Company { Code = "CO-TEST", LegalName = "Test Company", DisplayName = "Test Company" };
        var branch = new Branch { Code = "BR-TEST", Name = "Test Branch", CompanyId = company.Id };
        db.AddRange(company, branch);
        var warehouse = new Warehouse { Code = "WH1", Name = "Warehouse", BranchId = branch.Id };
        db.AddRange(user, product, warehouse); await db.SaveChangesAsync();
        return (user, product, warehouse, new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test")));
    }
}
