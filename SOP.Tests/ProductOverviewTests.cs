using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOP.Pages.MasterData;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class ProductOverviewTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Product_list_filters_sorts_and_pages_in_sql()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            db.Products.AddRange(Enumerable.Range(1, 25).Select(i => new Product
            {
                Code = $"PR{i:D3}", Name = $"Paging example {i:D3}"
            }));
            db.Products.Add(new Product { Code = "OTHER", Name = "Unrelated product" });
            await db.SaveChangesAsync();

            var capture = new PagingCommandCapture();
            await using var query = SspRelationalTestDatabase.OpenExisting(db, capture);
            var page = new IndexModel(query, new Allow(), new UiPreferenceService(query))
            {
                Type = "Product", Search = "paging example", Sort = "name", Direction = "desc", CurrentPage = 2,
                PageContext = new PageContext { HttpContext = new DefaultHttpContext() }
            };

            Assert.IsType<PageResult>(await page.OnGetAsync());
            Assert.Equal(25, page.TotalCount);
            Assert.Equal(3, page.TotalPages);
            Assert.Equal(Enumerable.Range(6, 10).Reverse().Select(i => $"PR{i:D3}"), page.Items.Select(item => item.Code));
            Assert.Contains(capture.Commands, sql => sql.Contains("ORDER BY", StringComparison.OrdinalIgnoreCase) &&
                sql.Contains("LIMIT", StringComparison.OrdinalIgnoreCase) && sql.Contains("OFFSET", StringComparison.OrdinalIgnoreCase));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class PagingCommandCapture : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task Overview_displays_catalog_and_all_distribution_values_including_inactive_references()
    {
        await using var db = Database();
        var (actor, product) = await SeedAsync(db);
        var page = Page(db, actor);

        Assert.IsType<PageResult>(await page.OnGetAsync(product.Id));
        Assert.Equal(DistributionFields.Product.Length, page.ProfileFields.Count);
        Assert.Equal(product.Version, page.ProfileVersion);

        Assert.Equal("BRAND · Example brand", Field(page, "Brand"));
        Assert.Equal("TYPE · Example type", Field(page, "Product Type"));
        Assert.Equal("RED · Red", Field(page, "Warna"));
        Assert.Equal("GROUP · Phones", Field(page, "Kelompok Barang"));
        Assert.Equal("NEW · New", Field(page, "Kondisi"));
        Assert.Equal("MODEL · Model A", Field(page, "Model"));
        Assert.Equal("LEGACY-01", Field(page, "Kode Lama"));
        Assert.Equal("128 GB", Field(page, "Varian / Kapasitas"));
        Assert.Equal(product.MinimumSellingPrice.ToString("N2"), Field(page, "Harga Jual Minimum (Mata Uang Dasar)"));
        Assert.All(DistributionFields.Product, spec => Assert.Contains(page.Fields, field => field.Label == spec.Label));
    }

    [Fact]
    public async Task Overview_hides_restricted_fields_and_removes_links_from_masked_references()
    {
        await using var db = Database();
        var (actor, product) = await SeedAsync(db);
        actor.IsBuiltinAdmin = false;
        actor.PrimaryRoleId = Guid.NewGuid();
        foreach (var definition in await db.FieldDefinitions.ToListAsync())
        {
            definition.IsSensitive = definition.FieldKey is "brandId" or "colorId";
            db.RoleFieldAccesses.Add(new RoleFieldAccess
            {
                RoleId = actor.PrimaryRoleId.Value, FieldDefinitionId = definition.Id,
                FormVisible = definition.FieldKey is not "distributionGroupId" and not "unitPrice",
                CanViewUnmasked = false
            });
        }
        await db.SaveChangesAsync();
        var page = Page(db, actor);

        Assert.IsType<PageResult>(await page.OnGetAsync(product.Id));

        Assert.DoesNotContain(page.Fields, field => field.Label is "Kelompok Barang" or "Harga");
        var brand = page.Fields.Single(field => field.Label == "Brand");
        Assert.DoesNotContain("Example", brand.Value);
        Assert.Null(brand.TargetPage);
        Assert.Null(brand.TargetId);
        Assert.NotEqual("RED · Red", Field(page, "Warna"));
        Assert.Contains("•", Field(page, "Warna"));
        Assert.DoesNotContain(page.ProfileFields, field => field.Spec.Key == "distributionGroupId");
        var color = page.ProfileFields.Single(field => field.Spec.Key == "colorId");
        Assert.False(color.Editable);
        Assert.Null(color.Value);
        Assert.Empty(color.Options);
    }

    [Fact]
    public async Task Overview_saves_product_fields_and_rejects_stale_versions()
    {
        await using var db = Database();
        var (actor, product) = await SeedAsync(db);
        (await db.DistributionReferences.SingleAsync(x => x.Id == product.ColorId)).IsActive = true;
        await db.SaveChangesAsync();
        var page = Page(db, actor);
        page.ProfileVersion = product.Version;
        page.ProfileValues["Variant"] = "256 GB";

        var result = Assert.IsType<RedirectToPageResult>(await page.OnPostProfileAsync(product.Id));

        Assert.Equal("/MasterData/Overview", result.PageName);
        Assert.False(page.ProfileError);
        Assert.Equal("256 GB", (await db.Products.SingleAsync()).Variant);
        page.ProfileValues["Variant"] = "stale edit";
        await page.OnPostProfileAsync(product.Id);
        Assert.True(page.ProfileError);
        Assert.Equal("256 GB", (await db.Products.SingleAsync()).Variant);
    }

    [Fact]
    public async Task Business_partner_overview_contains_all_additional_fields_and_can_save_them()
    {
        await using var db = Database();
        var (actor, _) = await SeedAsync(db);
        var partner = new BusinessPartner { Code = "BP1", Name = "Example partner" };
        db.BusinessPartners.Add(partner);
        foreach (var spec in DistributionFields.Partner)
            db.FieldDefinitions.Add(new FieldDefinition { Resource = PermissionResources.BusinessPartner, FieldKey = spec.Key, Name = spec.Label });
        await db.SaveChangesAsync();
        var page = Page(db, actor);
        page.Type = "business-partner";

        Assert.IsType<PageResult>(await page.OnGetAsync(partner.Id));
        Assert.Equal(DistributionFields.Partner.Length, page.ProfileFields.Count);
        page.ProfileValues["InternalNote"] = "Overview note";
        await page.OnPostProfileAsync(partner.Id);
        Assert.False(page.ProfileError);
        Assert.Equal("Overview note", (await db.BusinessPartners.SingleAsync()).InternalNote);
    }

    [Fact]
    public async Task Overview_shows_readable_product_custom_fields_using_product_metadata()
    {
        await using var db = Database();
        var (actor, product) = await SeedAsync(db);
        product.CustomData = """{"warranty":"24 months","internal":"Hidden value","unregistered":"Do not expose"}""";
        foreach (var key in new[] { "warranty", "internal" })
        {
            var custom = new CustomFieldDefinition
            {
                Resource = PermissionResources.Product, FieldKey = key, NormalizedFieldKey = key.ToUpperInvariant(),
                DataType = "Text", HasEverBeenPublished = true
            };
            db.AddRange(custom, new CustomFieldVersion
            {
                CustomFieldDefinitionId = custom.Id, VersionNumber = 1, Status = "Published", Label = key + " label"
            }, new FieldDefinition
            {
                Resource = PermissionResources.Product, FieldKey = "custom." + key, Name = key,
                CustomFieldDefinitionId = custom.Id, SupportsForm = key == "warranty"
            });
        }
        await db.SaveChangesAsync();
        var page = Page(db, actor);

        Assert.IsType<PageResult>(await page.OnGetAsync(product.Id));

        var field = Assert.Single(page.ProductCustomFields!.Fields);
        Assert.Equal("custom.warranty", field.Key);
        Assert.Equal("warranty label", field.Label);
        Assert.Equal("24 months", field.Value);
        Assert.True(field.ReadOnly);
        Assert.Equal("View", page.ProductCustomFields.Context);
    }

    private static string Field(OverviewModel page, string label) => page.Fields.Single(field => field.Label == label).Value;
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase("product-overview-" + Guid.NewGuid()).Options);
    private static OverviewModel Page(ApplicationDbContext db, ApplicationUser actor) => new(db, new Allow(), new UiPreferenceService(db))
    {
        Type = "product",
        PageContext = new PageContext { HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString())], "Test"))
        } }
    };

    private static async Task<(ApplicationUser, Product)> SeedAsync(ApplicationDbContext db)
    {
        var actor = new ApplicationUser { UserName = "overview-admin", IsBuiltinAdmin = true, Status = UserStatuses.Active };
        var brand = new ProductBrand { Code = "BRAND", Name = "Example brand" };
        var type = new ProductTypeMaster { Code = "TYPE", Name = "Example type" };
        var color = new DistributionReference { Kind = "Color", Code = "RED", Name = "Red", IsActive = false };
        var group = new DistributionReference { Kind = "ProductGroup", Code = "GROUP", Name = "Phones" };
        var condition = new DistributionReference { Kind = "Condition", Code = "NEW", Name = "New" };
        var model = new DistributionReference { Kind = "Model", Code = "MODEL", Name = "Model A" };
        var product = new Product
        {
            Code = "PR1", Name = "Example product", BrandId = brand.Id, ProductTypeMasterId = type.Id,
            ColorId = color.Id, DistributionGroupId = group.Id, ConditionId = condition.Id, ModelId = model.Id,
            LegacyCode = "LEGACY-01", Variant = "128 GB", MinimumSellingPrice = 123.45m
        };
        db.AddRange(actor, brand, type, color, group, condition, model, product);
        foreach (var key in new[] { "productType", "categoryId", "brandId", "productTypeMasterId", "defaultUom", "trackingType",
                     "valuationMethod", "pickingStrategy", "unitPrice", "isSellable", "isPurchasable", "isInventoryItem" })
            db.FieldDefinitions.Add(new FieldDefinition { Resource = PermissionResources.Product, FieldKey = key, Name = key });
        foreach (var spec in DistributionFields.Product)
            db.FieldDefinitions.Add(new FieldDefinition { Resource = PermissionResources.Product, FieldKey = spec.Key, Name = spec.Label });
        await db.SaveChangesAsync();
        return (actor, product);
    }

    private sealed class Allow : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) => Task.FromResult(true);
    }
}
