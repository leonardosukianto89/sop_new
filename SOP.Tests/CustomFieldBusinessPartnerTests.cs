using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Configuration;
using SOPDB.MasterData;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Partner_create_edit_retry_and_stale_share_custom_validation_storage_indexes_and_audit()
    {
        await using var db = CreateDatabase();
        var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("marketSegment", CustomFieldDataTypes.Select,
            Version(options: """["Retail","Wholesale"]""", searchable: true, filterable: true)) with { Resource = PermissionResources.BusinessPartner });
        var principal = Principal(admin); var service = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db));
        var command = new CreateBusinessPartnerCommand(Guid.NewGuid(), "Custom customer", "Customer", null, null, null, null,
            CustomDataPatch: """{"marketSegment":"Retail"}""");
        var created = await service.CreateBusinessPartnerAsync(command, principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var partner = await db.BusinessPartners.SingleAsync();
        Assert.Equal(command.RequestId, partner.Id); Assert.Equal("Retail", JsonNode.Parse(partner.CustomData)!["marketSegment"]!.GetValue<string>());
        Assert.Equal("RETAIL", (await db.CustomFieldIndexes.SingleAsync()).TextValueNormalized);
        Assert.Equal(partner.Id, (await service.CreateBusinessPartnerAsync(command, principal)).Id);
        Assert.False((await service.CreateBusinessPartnerAsync(command with { Name = "Different payload" }, principal)).Succeeded);
        Assert.Single(await db.BusinessPartners.ToListAsync());
        var edit = new UpdateBusinessPartnerCommand(partner.Id, 1, partner.Name, partner.PartnerType, null, null, null, null,
            CustomDataPatch: """{"marketSegment":"Wholesale"}""");
        Assert.True((await service.UpdateBusinessPartnerAsync(edit, principal)).Succeeded);
        Assert.Equal(2, partner.Version); Assert.Equal("WHOLESALE", (await db.CustomFieldIndexes.SingleAsync()).TextValueNormalized);
        Assert.False((await service.UpdateBusinessPartnerAsync(edit, principal)).Succeeded);
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.EntityId == partner.Id.ToString()));
        var update = await db.AuditLogs.SingleAsync(x => x.EntityId == partner.Id.ToString() && x.Action == "UPDATE");
        Assert.Contains("Retail", update.BeforeJson); Assert.Contains("Wholesale", update.AfterJson);
        var invalid = await service.UpdateBusinessPartnerAsync(edit with { ExpectedVersion = 2, CustomDataPatch = """{"marketSegment":"Invalid"}""" }, principal);
        Assert.False(invalid.Succeeded); Assert.Equal(2, partner.Version); Assert.Equal("WHOLESALE", (await db.CustomFieldIndexes.SingleAsync()).TextValueNormalized);
    }

    [Fact]
    public async Task Partner_create_permission_does_not_require_edit_permission_for_custom_fields()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("segment", CustomFieldDataTypes.Text, Version(searchable: true)) with { Resource = PermissionResources.BusinessPartner });
        var service = new OperationalMasterService(db, new CreatePartnerOnly(), new AuditService(db));
        var result = await service.CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Create only", "Customer", null, null, null, null,
            CustomDataPatch: """{"segment":"New"}"""), Principal(admin));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var partner = await db.BusinessPartners.SingleAsync();
        Assert.False((await service.UpdateBusinessPartnerAsync(new(partner.Id, 1, partner.Name, "Customer", null, null, null, null,
            CustomDataPatch: """{"segment":"Changed"}"""), Principal(admin))).Succeeded);
        Assert.Equal("NEW", (await db.CustomFieldIndexes.SingleAsync()).TextValueNormalized);
    }

    [Fact]
    public async Task Partner_custom_audit_retains_valid_complete_json_above_the_default_audit_preview_limit()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("notes", CustomFieldDataTypes.Text, Version()) with { Resource = PermissionResources.BusinessPartner });
        var notes = new string('A', 40000);
        var result = await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Long audited customer", "Customer", null, null, null, null,
            CustomDataPatch: JsonSerializer.Serialize(new { notes })), Principal(admin));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var audit = await db.AuditLogs.SingleAsync(x => x.Resource == PermissionResources.BusinessPartner && x.Action == "CREATE");
        Assert.Equal(notes, JsonNode.Parse(audit.AfterJson!)!["CustomFields"]!["notes"]!.GetValue<string>());
    }

    [Fact]
    public async Task Runtime_panels_render_published_custom_fields_in_all_contexts_and_use_stored_values()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("marketSegment", CustomFieldDataTypes.Select,
            Version(options: """["Retail","Wholesale"]""", defaultKind: CustomFieldDefaultKinds.Literal, defaultValue: "\"Retail\"")) with { Resource = PermissionResources.BusinessPartner });
        var fields = RuntimeFormFields.CreateDefault(db, new AllowAllPermissionChecker());
        foreach (var context in new[] { "Create", "Edit", "View" })
        {
            var panel = await fields.BuildBusinessPartnerAsync(Principal(admin), context, new Dictionary<string, string?> { ["name"]="Example" },
                context == "Create" ? "{}" : """{"marketSegment":"Wholesale"}""", Guid.NewGuid());
            var field = Assert.Single(panel.Fields.Where(x => x.Key == "custom.marketSegment"));
            Assert.Equal(context == "Create" ? "Retail" : "Wholesale", field.Value);
            Assert.Equal(context == "View", field.ReadOnly); Assert.Equal(2, field.Options.Count);
            Assert.Equal("CustomFields[marketSegment]", field.Name);
        }
    }

    [Fact]
    public void Typed_binding_keeps_decimal_precision_boolean_dates_and_select_arrays()
    {
        Assert.Equal("123456789012345678.1234", RuntimeFormFields.ConvertInput("Number", false, ["123456789012345678.1234"])!.ToJsonString());
        Assert.False(RuntimeFormFields.ConvertInput("Boolean", false, ["false"])!.GetValue<bool>());
        Assert.EndsWith("Z", RuntimeFormFields.ConvertInput("DateTime", false, ["2026-11-02T08:15:00"])!.GetValue<string>());
        Assert.Equal(2, RuntimeFormFields.ConvertInput("Select", true, ["", "Retail", "Wholesale"])!.AsArray().Count);
        Assert.Null(RuntimeFormFields.ConvertInput("Select", false, [""]));
        Assert.Throws<FormatException>(() => RuntimeFormFields.ConvertInput("Text", false, ["One", "Two"]));
    }

    [Theory]
    [InlineData("{\"segment\":\"First\",\"segment\":\"Second\"}")]
    [InlineData("[]")]
    [InlineData("not-json")]
    public async Task Malformed_custom_input_is_rejected_without_throwing_or_index_mutation(string input)
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("segment", CustomFieldDataTypes.Text, Version(searchable: true)) with { Resource = PermissionResources.BusinessPartner });
        var result = await RuntimeService(db).ValidateAndIndexAsync(Principal(admin), PermissionResources.BusinessPartner, Guid.NewGuid(), input, "{}", true);
        Assert.False(result.Succeeded); Assert.Empty(await db.CustomFieldIndexes.ToListAsync());
    }

    [Fact]
    public void Audit_custom_field_projection_hides_unknown_fields_and_masks_sensitive_values()
    {
        var policy = new FieldAccessPolicy(new Dictionary<string, FieldAccessRule>
        {
            ["custom.segment"] = new("custom.segment", true, 1, true, 1, false, false, true),
            ["custom.privateEmail"] = new("custom.privateEmail", true, 2, true, 2, true, true, false)
        });
        var json = CustomFieldAuditProjection.Protect("""{"Version":2,"CustomFields":{"segment":"Retail","privateEmail":"private@example.test","hidden":"Never show"}}""", policy)!;
        Assert.Contains("Retail", json); Assert.DoesNotContain("private@example.test", json); Assert.DoesNotContain("Never show", json);
        Assert.DoesNotContain("hidden", json); Assert.Contains("***", json);
    }

    private static async Task<ApplicationUser> PartnerAdminAsync(SOPDB.Persistence.ApplicationDbContext db)
    {
        var admin = User("partner-runtime-admin", builtin: true); db.Users.Add(admin);
        db.FieldDefinitions.AddRange(new[] { "code", "name", "partnerType", "taxId", "phone", "email", "address", "isActive" }
            .Select(key => new FieldDefinition { Resource = PermissionResources.BusinessPartner, FieldKey = key, Name = key,
                DataType = "Text", SupportsForm = true, SupportsTable = true, IsActive = true, DefaultReadOnly = key == "code" }));
        await db.SaveChangesAsync(); return admin;
    }
    private sealed class CreatePartnerOnly : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) =>
            Task.FromResult(resource == PermissionResources.BusinessPartner && action == PermissionActions.Create);
    }
}
