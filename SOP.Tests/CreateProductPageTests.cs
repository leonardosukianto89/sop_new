using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using SOP.Pages.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class CreateProductPageTests
{
    [Fact]
    public async Task New_product_loads_catalog_and_active_distribution_options()
    {
        await using var db = Database();
        var page = await PageAsync(db);
        var color = new DistributionReference { Kind = "Color", Code = "RED", Name = "Red" };
        var group = new DistributionReference { Kind = "ProductGroup", Code = "PHONE", Name = "Phone" };
        db.AddRange(color, group,
            new DistributionReference { Kind = "Color", Code = "OLD", Name = "Inactive", IsActive = false },
            new DistributionReference { Kind = "ProductGroup", Code = "OLD", Name = "Inactive", IsActive = false },
            new DistributionReference { Kind = "Condition", Code = "NEW", Name = "New" });
        await db.SaveChangesAsync();

        Assert.IsType<PageResult>(await page.OnGetAsync());

        Assert.Equal(page.Input.BrandId, Assert.Single(page.Brands).Id);
        Assert.Equal(page.Input.ProductTypeMasterId, Assert.Single(page.ProductTypes).Id);
        Assert.Equal(color.Id, Assert.Single(page.Colors).Id);
        Assert.Equal(group.Id, Assert.Single(page.DistributionGroups).Id);
        Assert.True(page.Policy.CanEdit("colorId"));
        Assert.True(page.Policy.CanEdit("distributionGroupId"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_saves_selected_classifications_and_allows_empty_optional_fields(bool selectReferences)
    {
        await using var db = Database();
        var page = await PageAsync(db);
        var color = new DistributionReference { Kind = "Color", Code = "RED", Name = "Red" };
        var group = new DistributionReference { Kind = "ProductGroup", Code = "PHONE", Name = "Phone" };
        db.AddRange(color, group);
        await db.SaveChangesAsync();
        page.Input.ColorId = selectReferences ? color.Id : null;
        page.Input.DistributionGroupId = selectReferences ? group.Id : null;

        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync());

        db.ChangeTracker.Clear();
        var saved = await db.Products.SingleAsync();
        Assert.Equal(page.Input.ColorId, saved.ColorId);
        Assert.Equal(page.Input.DistributionGroupId, saved.DistributionGroupId);
        Assert.Equal(page.Input.BrandId, saved.BrandId);
        Assert.Equal(page.Input.ProductTypeMasterId, saved.ProductTypeMasterId);
        Assert.Equal(saved.Id, (await db.ProductUoms.SingleAsync()).ProductId);
        Assert.Equal("CREATE", (await db.AuditLogs.SingleAsync()).Action);
    }

    [Theory]
    [InlineData("ColorId", "ProductGroup", true)]
    [InlineData("ColorId", "Color", false)]
    [InlineData("ColorId", "Missing", true)]
    [InlineData("DistributionGroupId", "Color", true)]
    [InlineData("DistributionGroupId", "ProductGroup", false)]
    [InlineData("DistributionGroupId", "Missing", true)]
    public async Task Invalid_reference_is_rejected_before_creating_product(string field, string kind, bool active)
    {
        await using var db = Database();
        var page = await PageAsync(db);
        var reference = new DistributionReference { Kind = kind, Code = "REF", Name = "Reference", IsActive = active };
        if (kind != "Missing")
        {
            db.Add(reference);
            await db.SaveChangesAsync();
        }
        if (field == "ColorId") page.Input.ColorId = reference.Id;
        else page.Input.DistributionGroupId = reference.Id;

        Assert.IsType<PageResult>(await page.OnPostAsync());

        Assert.NotEmpty(page.ModelState["Input." + field]!.Errors);
        Assert.Empty(await db.Products.ToListAsync());
        Assert.Empty(await db.ProductUoms.ToListAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Theory]
    [InlineData("ColorId", "colorId", "Color", false)]
    [InlineData("ColorId", "colorId", "Color", true)]
    [InlineData("DistributionGroupId", "distributionGroupId", "ProductGroup", false)]
    [InlineData("DistributionGroupId", "distributionGroupId", "ProductGroup", true)]
    public async Task Hidden_or_read_only_field_cannot_be_set_by_post(string field, string key, string kind, bool readOnly)
    {
        await using var db = Database();
        var page = await PageAsync(db);
        var actor = await db.Users.SingleAsync();
        actor.IsBuiltinAdmin = false;
        actor.PrimaryRoleId = Guid.NewGuid();
        db.Roles.Add(new ApplicationRole { Id = actor.PrimaryRoleId.Value, Code = "CREATOR", Name = "Product Creator" });
        db.UserRoles.Add(new() { UserId = actor.Id, RoleId = actor.PrimaryRoleId.Value });
        var definition = await db.FieldDefinitions.SingleAsync(x => x.FieldKey == key);
        db.RolePermissions.Add(new RolePermission
        {
            RoleId = actor.PrimaryRoleId.Value, Resource = PermissionResources.Product,
            Action = PermissionActions.Create, IsAllowed = true
        });
        db.RoleFieldAccesses.Add(new RoleFieldAccess
        {
            RoleId = actor.PrimaryRoleId.Value, FieldDefinitionId = definition.Id,
            FormVisible = readOnly, IsReadOnly = readOnly
        });
        var reference = new DistributionReference { Kind = kind, Code = "REF", Name = "Reference" };
        db.Add(reference);
        await db.SaveChangesAsync();
        Assert.IsType<PageResult>(await page.OnGetAsync());
        Assert.Equal(readOnly, page.Policy.IsFormVisible(key));
        Assert.False(page.Policy.CanEdit(key));
        Assert.Empty(page.Colors);
        Assert.Empty(page.DistributionGroups);
        if (field == "ColorId") page.Input.ColorId = reference.Id;
        else page.Input.DistributionGroupId = reference.Id;

        Assert.IsType<PageResult>(await page.OnPostAsync());

        Assert.NotEmpty(page.ModelState["Input." + field]!.Errors);
        Assert.Empty(await db.Products.ToListAsync());
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase("create-product-" + Guid.NewGuid()).Options);

    private static async Task<CreateProductModel> PageAsync(ApplicationDbContext db)
    {
        var actor = new ApplicationUser { UserName = "product-admin", IsBuiltinAdmin = true, Status = UserStatuses.Active };
        var category = new ProductCategory { Code = "CATEGORY", Name = "Category" };
        var brand = new ProductBrand { Code = "BRAND", Name = "Brand" };
        var type = new ProductTypeMaster { Code = "TYPE", Name = "Type" };
        var unit = new UnitOfMeasure { Code = "PCS", Name = "Pieces", Symbol = "PCS" };
        db.AddRange(actor, category, brand, type, unit);
        foreach (var key in new[] { "colorId", "distributionGroupId" })
            db.FieldDefinitions.Add(new FieldDefinition { Resource = PermissionResources.Product, FieldKey = key, Name = key });
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString())], "Test"))
        };
        return new CreateProductModel(db, new PermissionChecker(db), new MasterCodeService(db), new AuditService(db), new FieldAccessService(db))
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new EmptyTempDataProvider()),
            Input = new()
            {
                Name = "New Product", CategoryId = category.Id, BrandId = brand.Id,
                ProductTypeMasterId = type.Id, BaseUomId = unit.Id
            }
        };
    }

    private sealed class EmptyTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
