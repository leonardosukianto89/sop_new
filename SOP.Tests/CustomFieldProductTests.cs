using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using SOP.Pages.MasterData;
using SOPAPPLICATION.Configuration;
using SOPAPPLICATION.Realtime;
using SOPDB.Configuration;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Product_published_field_appears_in_create_edit_and_overview_and_saves_typed_value()
    {
        await using var db = CreateDatabase();
        var actor = User("product-custom-admin", builtin: true); db.Users.Add(actor); await db.SaveChangesAsync();
        await PublishAsync(db, actor, Command("warranty", "Number", Version(precision: 6, scale: 0, searchable: true))
            with { Resource = PermissionResources.Product });
        await ConfigurationService(db).CreateAsync(Principal(actor), Command("unpublished", "Text", Version())
            with { Resource = PermissionResources.Product });
        var create = await ProductCreatePageAsync(db, actor);
        Assert.IsType<PageResult>(await create.OnGetAsync());
        var field = Assert.Single(create.ProductFields.Fields);
        Assert.Equal("custom.warranty", field.Key); Assert.False(field.ReadOnly);
        create.CustomFields["warranty"] = ["24"];
        Assert.IsType<RedirectToPageResult>(await create.OnPostAsync());
        db.ChangeTracker.Clear();
        var product = await db.Products.SingleAsync();
        Assert.Equal(24m, JsonNode.Parse(product.CustomData)!["warranty"]!.GetValue<decimal>());
        Assert.Equal(24m, (await db.CustomFieldIndexes.SingleAsync()).NumberValue);
        Assert.Equal(product.Id, (await db.ProductUoms.SingleAsync()).ProductId);
        var edit = ProductEditPage(db, actor, product.Id);
        Assert.IsType<PageResult>(await edit.OnGetAsync());
        Assert.Equal("24", Assert.Single(edit.ProductFields!.Fields).Value);
        edit.CustomFields["warranty"] = ["36"];
        Assert.IsType<RedirectToPageResult>(await edit.OnPostAsync());
        db.ChangeTracker.Clear();
        var overview = new OverviewModel(db, new AllowAllPermissionChecker(), new UiPreferenceService(db))
        { Type = "product", PageContext = ProductContext(actor) };
        Assert.IsType<PageResult>(await overview.OnGetAsync(product.Id));
        Assert.Equal("36", Assert.Single(overview.ProductCustomFields!.Fields).Value);
        Assert.Equal(36m, (await db.CustomFieldIndexes.SingleAsync()).NumberValue);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-number")]
    public async Task Product_invalid_required_custom_value_preserves_posted_form_without_creating_product(string value)
    {
        await using var db = CreateDatabase();
        var actor = User("product-required-admin", builtin: true); db.Users.Add(actor); await db.SaveChangesAsync();
        await PublishAsync(db, actor, Command("warranty", "Number", Version(precision: 6, scale: 0, required: true, searchable: true,
            defaultKind: "Literal", defaultValue: "12"))
            with { Resource = PermissionResources.Product });
        var page = await ProductCreatePageAsync(db, actor);
        page.CustomFields["warranty"] = [value];
        Assert.IsType<PageResult>(await page.OnPostAsync());
        Assert.False(page.ModelState.IsValid);
        Assert.Equal(value, Assert.Single(page.ProductFields.Fields).Value);
        Assert.Empty(await db.Products.ToListAsync());
        Assert.Empty(await db.ProductUoms.ToListAsync());
        Assert.Empty(await db.CustomFieldIndexes.ToListAsync());
    }

    [Fact]
    public async Task Product_custom_default_is_visible_and_persisted_when_not_posted()
    {
        await using var db = CreateDatabase();
        var actor = User("product-default-admin", builtin: true); db.Users.Add(actor); await db.SaveChangesAsync();
        await PublishAsync(db, actor, Command("warranty", "Number", Version(precision: 6, scale: 0,
            defaultKind: "Literal", defaultValue: "12")) with { Resource = PermissionResources.Product });
        var page = await ProductCreatePageAsync(db, actor);
        Assert.IsType<PageResult>(await page.OnGetAsync());
        Assert.Equal("12", Assert.Single(page.ProductFields.Fields).Value);
        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync());
        Assert.Equal(12m, JsonNode.Parse((await db.Products.SingleAsync()).CustomData)!["warranty"]!.GetValue<decimal>());
    }

    [Fact]
    public async Task Product_custom_autosave_preserves_other_values_and_rejects_stale_or_invalid_input()
    {
        await using var db = CreateDatabase();
        var actor = User("product-socket-admin", builtin: true); db.Users.Add(actor); await db.SaveChangesAsync();
        await PublishAsync(db, actor, Command("warranty", "Number", Version(precision: 6, scale: 0, searchable: true))
            with { Resource = PermissionResources.Product });
        var page = await ProductCreatePageAsync(db, actor); page.CustomFields["warranty"] = ["12"];
        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync());
        var product = await db.Products.SingleAsync(); product.CustomData = """{"warranty":12,"importedLegacy":"Keep"}"""; await db.SaveChangesAsync();
        var service = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db));
        var realtime = new RealtimeExtendedMutationService(db, service, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        var changed = await realtime.ApplyAsync(Principal(actor), ProductMutation(product.Id, 1, "24"));
        Assert.True(changed.Succeeded, changed.Error);
        Assert.Equal(2, product.Version);
        Assert.Equal(24m, JsonNode.Parse(product.CustomData)!["warranty"]!.GetValue<decimal>());
        Assert.Equal("Keep", JsonNode.Parse(product.CustomData)!["importedLegacy"]!.GetValue<string>());
        var stale = await realtime.ApplyAsync(Principal(actor), ProductMutation(product.Id, 1, "48"));
        Assert.True(stale.IsConflict);
        var invalid = await realtime.ApplyAsync(Principal(actor), ProductMutation(product.Id, 2, "invalid"));
        Assert.False(invalid.Succeeded);
        Assert.Equal(24m, (await db.CustomFieldIndexes.SingleAsync()).NumberValue);
        var clear = await realtime.ApplyAsync(Principal(actor), new RealtimeMutation(PermissionResources.Product,
            product.Id, "custom.warranty", JsonSerializer.SerializeToElement((string?)null), 2, "qa-clear"));
        Assert.True(clear.Succeeded, clear.Error);
        Assert.Null(JsonNode.Parse(product.CustomData)!["warranty"]);
        Assert.Empty(await db.CustomFieldIndexes.ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Product_custom_hidden_or_readonly_fields_reject_forged_autosave(bool readOnly)
    {
        await using var db = CreateDatabase();
        var actor = User("product-security-admin", builtin: true); db.Users.Add(actor); await db.SaveChangesAsync();
        await PublishAsync(db, actor, Command("warranty", "Text", Version()) with { Resource = PermissionResources.Product });
        var create = await ProductCreatePageAsync(db, actor);create.CustomFields["warranty"] = ["Keep"];
        Assert.IsType<RedirectToPageResult>(await create.OnPostAsync());
        actor.IsBuiltinAdmin = false; actor.PrimaryRoleId = Guid.NewGuid();
        var definition = await db.FieldDefinitions.SingleAsync(x => x.Resource == PermissionResources.Product && x.FieldKey == "custom.warranty");
        db.RoleFieldAccesses.Add(new RoleFieldAccess { RoleId = actor.PrimaryRoleId.Value, FieldDefinitionId = definition.Id,
            FormVisible = readOnly, IsReadOnly = readOnly });await db.SaveChangesAsync();
        var product = await db.Products.SingleAsync();
        var edit = ProductEditPage(db, actor, product.Id);
        Assert.IsType<PageResult>(await edit.OnGetAsync());
        if (readOnly) Assert.True(Assert.Single(edit.ProductFields!.Fields).ReadOnly);
        else Assert.Empty(edit.ProductFields!.Fields);
        var service = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db));
        var realtime = new RealtimeExtendedMutationService(db, service, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        var result = await realtime.ApplyAsync(Principal(actor), ProductMutation(product.Id, 1, "Forged"));
        Assert.False(result.Succeeded);
        Assert.Equal("Keep", JsonNode.Parse(product.CustomData)!["warranty"]!.GetValue<string>());
        Assert.Equal(1, product.Version);
    }

    private static RealtimeMutation ProductMutation(Guid id, long version, string value) =>
        new(PermissionResources.Product, id, "custom.warranty", JsonSerializer.SerializeToElement(value), version, Guid.NewGuid().ToString());
    private static PageContext ProductContext(ApplicationUser actor) => new()
    { HttpContext = new DefaultHttpContext { User = Principal(actor) } };
    private static EditModel ProductEditPage(ApplicationDbContext db, ApplicationUser actor, Guid id) =>
        new(db, new AllowAllPermissionChecker(), new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db)))
        { Type = "product", Id = id, PageContext = ProductContext(actor), TempData = new TempDataDictionary(new DefaultHttpContext(), new ProductTemp()) };

    private static async Task<CreateProductModel> ProductCreatePageAsync(ApplicationDbContext db, ApplicationUser actor)
    {
        var category = new ProductCategory { Code = "CAT", Name = "Category" };
        var brand = new ProductBrand { Code = "BRAND", Name = "Brand" };
        var type = new ProductTypeMaster { Code = "TYPE", Name = "Type" };
        var unit = new UnitOfMeasure { Code = "PCS", Name = "Pieces", Symbol = "PCS" };
        db.AddRange(category, brand, type, unit);await db.SaveChangesAsync();
        return new CreateProductModel(db, new AllowAllPermissionChecker(), new MasterCodeService(db), new AuditService(db), new FieldAccessService(db))
        {
            PageContext = ProductContext(actor), TempData = new TempDataDictionary(new DefaultHttpContext(), new ProductTemp()),
            Input = new() { Name = "Custom product", CategoryId = category.Id, BrandId = brand.Id, ProductTypeMasterId = type.Id, BaseUomId = unit.Id }
        };
    }

    private sealed class ProductTemp : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
