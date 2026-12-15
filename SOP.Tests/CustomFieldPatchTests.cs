using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Configuration;
using SOPDB.Security;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Autosave_custom_patch_preserves_omitted_hidden_data_and_typed_indexes()
    {
        await using var db = CreateDatabase();
        var admin = User("patch-admin", builtin: true); db.Users.Add(admin); await db.SaveChangesAsync();
        foreach (var key in new[] { "segment", "privateNote" })
            await PublishAsync(db, admin, Command(key, CustomFieldDataTypes.Text, Version(searchable: true)));
        var id = Guid.NewGuid();
        var initial = await RuntimeService(db).ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            """{"segment":"Retail","privateNote":"Retain private value"}""", "{}", true);
        Assert.True(initial.Succeeded);
        var policy = new FieldAccessPolicy(new Dictionary<string, FieldAccessRule>
        {
            ["custom.segment"] = new("custom.segment", true, 1, true, 1, false, false, true)
        });
        var runtime = new CustomFieldRuntimeService(db, new PatchAccess(policy), new AllowAllPermissionChecker());
        var updated = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            """{"segment":"Wholesale"}""", initial.NormalizedJson, true);
        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors));
        Assert.Equal("Retain private value", JsonNode.Parse(updated.NormalizedJson)!["privateNote"]!.GetValue<string>());
        Assert.Equal(2, await db.CustomFieldIndexes.CountAsync());
        Assert.Contains(await db.CustomFieldIndexes.ToListAsync(), x => x.TextValueNormalized == "RETAIN PRIVATE VALUE");
        var readable = await runtime.ProjectReadableAsync(Principal(admin), PermissionResources.Company, updated.NormalizedJson);
        Assert.DoesNotContain("privateNote", readable); Assert.DoesNotContain("Retain private value", readable);
        var forged = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            """{"privateNote":"Retain private value"}""", updated.NormalizedJson, true);
        Assert.False(forged.Succeeded); Assert.DoesNotContain(forged.Errors, x => x.Contains("Retain private value"));
        Assert.Equal(2, await db.CustomFieldIndexes.CountAsync());
    }

    [Fact]
    public async Task Unrelated_custom_patch_preserves_inactive_and_unknown_legacy_values()
    {
        await using var db = CreateDatabase();
        var admin = User("legacy-patch", builtin: true); db.Users.Add(admin); await db.SaveChangesAsync();
        await PublishAsync(db, admin, Command("oldLabel", CustomFieldDataTypes.Text, Version()));
        await PublishAsync(db, admin, Command("segment", CustomFieldDataTypes.Text, Version()));
        var definition = await db.CustomFieldDefinitions.SingleAsync(x => x.FieldKey == "oldLabel");
        Assert.True((await ConfigurationService(db).InactivateAsync(Principal(admin), definition.Id, definition.Version)).Succeeded);
        var result = await RuntimeService(db).ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, Guid.NewGuid(),
            """{"segment":"New"}""", """{"oldLabel":"Historical","importedLegacy":{"reference":"Keep"}}""", true);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors));
        var values = JsonNode.Parse(result.NormalizedJson)!;
        Assert.Equal("Historical", values["oldLabel"]!.GetValue<string>());
        Assert.Equal("Keep", values["importedLegacy"]!["reference"]!.GetValue<string>());
        var forged = await RuntimeService(db).ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, Guid.NewGuid(),
            """{"importedLegacy":"Changed"}""", result.NormalizedJson, true);
        Assert.False(forged.Succeeded);
    }

    [Fact]
    public async Task Omitted_stored_custom_value_is_not_replaced_by_its_literal_default()
    {
        await using var db = CreateDatabase();
        var admin = User("default-patch", builtin: true); db.Users.Add(admin); await db.SaveChangesAsync();
        await PublishAsync(db, admin, Command("segment", CustomFieldDataTypes.Text,
            Version(defaultKind: CustomFieldDefaultKinds.Literal, defaultValue: "\"Retail\"", searchable: true)));
        var runtime = RuntimeService(db); var id = Guid.NewGuid();
        var retained = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            "{}", """{"segment":"Wholesale"}""", true);
        Assert.True(retained.Succeeded); Assert.Equal("Wholesale", JsonNode.Parse(retained.NormalizedJson)!["segment"]!.GetValue<string>());
        var cleared = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            """{"segment":null}""", retained.NormalizedJson, true);
        Assert.True(cleared.Succeeded); Assert.Null(JsonNode.Parse(cleared.NormalizedJson)!["segment"]); Assert.Empty(await db.CustomFieldIndexes.ToListAsync());
        var omittedAgain = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            "{}", cleared.NormalizedJson, true);
        Assert.True(omittedAgain.Succeeded); Assert.Null(JsonNode.Parse(omittedAgain.NormalizedJson)!["segment"]);
        var newRecord = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, Guid.NewGuid(), "{}", "{}", true);
        Assert.True(newRecord.Succeeded); Assert.Equal("Retail", JsonNode.Parse(newRecord.NormalizedJson)!["segment"]!.GetValue<string>());
    }

    [Fact]
    public async Task Custom_patch_canonicalizes_field_key_without_losing_other_stored_values()
    {
        await using var db = CreateDatabase();
        var admin = User("case-patch", builtin: true); db.Users.Add(admin); await db.SaveChangesAsync();
        await PublishAsync(db, admin, Command("marketSegment", CustomFieldDataTypes.Text, Version(searchable: true)));
        var runtime = RuntimeService(db); var id = Guid.NewGuid();
        var result = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            """{"MARKETSEGMENT":"Wholesale"}""", """{"MarketSegment":"Retail","legacy":7}""", true);
        Assert.True(result.Succeeded); var values = JsonNode.Parse(result.NormalizedJson)!.AsObject();
        Assert.True(values.ContainsKey("marketSegment")); Assert.False(values.ContainsKey("MarketSegment"));
        Assert.Equal(7, values["legacy"]!.GetValue<int>()); Assert.Equal("WHOLESALE", (await db.CustomFieldIndexes.SingleAsync()).TextValueNormalized);
        var duplicate = await runtime.ValidateAndIndexAsync(Principal(admin), PermissionResources.Company, id,
            """{"marketSegment":"First","MARKETSEGMENT":"Second"}""", result.NormalizedJson, true);
        Assert.False(duplicate.Succeeded); Assert.Equal("WHOLESALE", (await db.CustomFieldIndexes.SingleAsync()).TextValueNormalized);
    }

    private sealed class PatchAccess(FieldAccessPolicy policy) : IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(ClaimsPrincipal principal, string resource, bool auditUnmasked = false,
            string? contextEntityId = null, CancellationToken cancellationToken = default) => Task.FromResult(policy);
        public Task<bool> CanEditAsync(ClaimsPrincipal principal, string resource, string fieldKey,
            CancellationToken cancellationToken = default) => Task.FromResult(policy.CanEdit(fieldKey));
    }
}
