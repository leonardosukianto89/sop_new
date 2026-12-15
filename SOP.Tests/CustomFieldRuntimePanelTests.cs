using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Configuration;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Published_partner_layout_uses_defaults_for_conditions_and_preserves_group_order_width_and_readonly()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("segment", "Text", Version(defaultKind: "Literal", defaultValue: "\"Retail\"")) with { Resource = "BUSINESS_PARTNER" });
        await PublishAsync(db, admin, Command("details", "Text", Version()) with { Resource = "BUSINESS_PARTNER" });
        var forms = new FormConfigurationService(db, new AllowAllPermissionChecker(), new MasterCodeService(db), new FormLayoutValidator(db));
        var created = await forms.CreateAsync(Principal(admin), new("Partner layout", "BUSINESS_PARTNER", "All", """
            {"components":[
             {"id":"main","type":"Tab","title":"Overview","order":1},
             {"id":"identity","type":"Section","title":"Identity","parentId":"main","order":1},
             {"id":"extra","type":"Section","title":"Extra","parentId":"main","order":2},
             {"id":"segment","type":"Field","fieldKey":"custom.segment","parentId":"identity","order":50,"widthDesktop":4,"widthTablet":8,"readOnlyDisplay":true},
             {"id":"details","type":"Field","fieldKey":"custom.details","parentId":"extra","order":1,"condition":{"field":"custom.segment","operator":"Equals","value":"Retail"}}
            ]}
            """));
        Assert.True(created.Succeeded, created.Error);
        var tested = await forms.MoveToTestAsync(Principal(admin), created.VersionId!.Value, 1); Assert.True(tested.Succeeded, tested.Error);
        var published = await forms.PublishAsync(Principal(admin), created.VersionId.Value, 2); Assert.True(published.Succeeded, published.Error);
        var runtime = RuntimeFormFields.CreateDefault(db, new AllowAllPermissionChecker());
        var panel = await runtime.BuildBusinessPartnerAsync(Principal(admin), "Create", new Dictionary<string, string?>(), "{}", Guid.NewGuid());
        Assert.Equal(published.VersionId, panel.LayoutVersion);
        var segment = panel.Fields.Single(x => x.Key == "custom.segment");
        Assert.Equal("Retail", segment.Value); Assert.True(segment.ReadOnly); Assert.Equal(4, segment.Width); Assert.Equal(8, segment.TabletWidth);
        Assert.Equal("Overview / Identity", segment.Section);
        Assert.True(panel.Fields.ToList().FindIndex(x => x.Key == "custom.segment") < panel.Fields.ToList().FindIndex(x => x.Key == "custom.details"));
        var hidden = await runtime.BuildBusinessPartnerAsync(Principal(admin), "Edit", new Dictionary<string, string?>(), """{"segment":"Wholesale","details":"Hidden by condition"}""", Guid.NewGuid());
        Assert.DoesNotContain(hidden.Fields, x => x.Key == "custom.details");
    }

    [Fact]
    public async Task Publishing_new_custom_version_updates_opened_panels_and_typed_search_without_changing_stored_values()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db); var principal = Principal(admin);
        var original = await PublishAsync(db, admin, Command("segment", "Text", Version(searchable: true)) with { Resource = "BUSINESS_PARTNER" });
        var result = await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Versioned partner", "Customer", null, null, null, null,
            CustomDataPatch: """{"segment":"Existing value"}"""), principal); Assert.True(result.Succeeded);
        var partner = await db.BusinessPartners.SingleAsync(); var originalJson = partner.CustomData;
        var service = ConfigurationService(db); var draft = await service.CloneDraftAsync(principal, original.VersionId!.Value); Assert.True(draft.Succeeded, draft.Error);
        var updated = await service.UpdateDraftAsync(principal, draft.VersionId!.Value, 1, Version(searchable: true) with { Label = "Market segment v2" }); Assert.True(updated.Succeeded, updated.Error);
        var published = await service.PublishAsync(principal, draft.VersionId.Value, 2); Assert.True(published.Succeeded, published.Error);
        await new CustomFieldIndexMaintenanceService(db, RuntimeService(db)).ProcessPendingAsync();
        var panel = await RuntimeFormFields.CreateDefault(db, new AllowAllPermissionChecker()).BuildBusinessPartnerAsync(principal, "Edit",
            new Dictionary<string, string?>(), partner.CustomData, partner.Id);
        var field = panel.Fields.Single(x => x.Key == "custom.segment"); Assert.Equal("Market segment v2", field.Label); Assert.Equal("Existing value", field.Value);
        Assert.Equal(originalJson, partner.CustomData); Assert.Equal(published.VersionId, (await db.CustomFieldIndexes.SingleAsync()).CustomFieldVersionId);
        Assert.Equal("Existing value", (await db.CustomFieldIndexes.SingleAsync()).SearchValue);
        Assert.Equal(2, await db.CustomFieldVersions.CountAsync());
    }

    [Fact]
    public async Task Masked_editable_partner_field_projects_only_mask_and_hidden_fields_never_enter_the_panel()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("secret", "Text", Version() with { IsSensitive = true }) with { Resource = "BUSINESS_PARTNER" });
        await PublishAsync(db, admin, Command("hidden", "Text", Version()) with { Resource = "BUSINESS_PARTNER" });
        var role = Role("Masked partner editor"); var user = User("masked-partner-editor"); user.PrimaryRoleId = role.Id;
        db.Roles.Add(role); db.Users.Add(user);
        var definition = await db.FieldDefinitions.SingleAsync(x => x.FieldKey == "custom.secret");
        db.RoleFieldAccesses.Add(new RoleFieldAccess { RoleId = role.Id, FieldDefinitionId = definition.Id, FormVisible = true, TableVisible = true,
            IsReadOnly = false, CanViewUnmasked = false }); await db.SaveChangesAsync();
        var panel = await RuntimeFormFields.CreateDefault(db, new AllowAllPermissionChecker()).BuildBusinessPartnerAsync(Principal(user), "Edit",
            new Dictionary<string, string?>(), """{"secret":"Confidential-123456","hidden":"Do not disclose"}""", Guid.NewGuid());
        var field = Assert.Single(panel.Fields); Assert.Equal("custom.secret", field.Key); Assert.True(field.Masked); Assert.False(field.ReadOnly);
        Assert.DoesNotContain("Confidential", field.Value);
        Assert.Equal(SOPAPPLICATION.Security.FieldMasker.Mask("custom.secret", "Confidential-123456"), field.Value);
    }
}
