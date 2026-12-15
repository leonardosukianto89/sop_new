using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.Configuration;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Partner_custom_search_sort_and_paging_use_current_typed_values()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("segment", "Text", Version(searchable: true, sortable: true)) with { Resource = "BUSINESS_PARTNER" });
        var service = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db));
        foreach (var value in new[] { "Zulu", "Alpha", "Beta" })
            Assert.True((await service.CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Customer " + Guid.NewGuid().ToString("N"), "Customer", null, null, null, null,
                CustomDataPatch: "{\"segment\":\"" + value + "\"}"), Principal(admin))).Succeeded);
        var browse = Browse(db);
        var first = (await browse.ReadAsync(Principal(admin), null, "custom.segment", "asc", 1, 1))!;
        Assert.Equal(3, first.Total); Assert.Equal(3, first.Pages); Assert.Equal("Alpha", Assert.Single(first.Rows).CustomValues["custom.segment"]);
        var second = (await browse.ReadAsync(Principal(admin), null, "custom.segment", "asc", 2, 1))!;
        Assert.Equal("Beta", Assert.Single(second.Rows).CustomValues["custom.segment"]);
        var search = (await browse.ReadAsync(Principal(admin), " zULu ", "code", "asc", 1, 20))!;
        Assert.Equal(1, search.Total); Assert.Equal("Zulu", Assert.Single(search.Rows).CustomValues["custom.segment"]);
    }

    [Fact]
    public async Task Partner_custom_numeric_sort_uses_numeric_index_instead_of_lexical_order()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("score", "Number", Version(precision: 10, scale: 2, sortable: true)) with { Resource = "BUSINESS_PARTNER" });
        var service = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db));
        foreach (var value in new[] { 2, 10, 1 })
            Assert.True((await service.CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Number customer " + value, "Customer", null, null, null, null,
                CustomDataPatch: "{\"score\":" + value + "}"), Principal(admin))).Succeeded);
        var page = (await Browse(db).ReadAsync(Principal(admin), null, "custom.score", "asc", 1, 20))!;
        Assert.Equal(new[] { "1", "2", "10" }, page.Rows.Select(x => x.CustomValues["custom.score"]).ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Partner_custom_hidden_or_masked_values_are_not_searchable_or_sortable(bool visible)
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("privateNote", "Text", Version(searchable: true, sortable: true) with { IsSensitive = true }) with { Resource = "BUSINESS_PARTNER" });
        var service = new OperationalMasterService(db, new AllowAllPermissionChecker(), new AuditService(db));
        Assert.True((await service.CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Public customer", "Customer", null, null, null, null,
            CustomDataPatch: """{"privateNote":"Private custom value"}"""), Principal(admin))).Succeeded);
        var rules = new Dictionary<string, FieldAccessRule>
        {
            ["code"] = new("code", true, 1, true, 1, true, false, true),
            ["name"] = new("name", true, 2, true, 2, false, false, true),
            ["custom.privateNote"] = new("custom.privateNote", visible, 3, visible, 3, true, true, false)
        };
        var browse = new BusinessPartnerBrowseService(db, new AllowAllPermissionChecker(), new PatchAccess(new(rules)), RuntimeService(db));
        var page = (await browse.ReadAsync(Principal(admin), null, "custom.privateNote", "asc", 1, 20))!;
        Assert.Equal(visible ? 1 : 0, page.Columns.Count); Assert.NotEqual("custom.privateNote", page.Sort);
        Assert.All(page.Columns, x => Assert.False(x.Sortable));
        Assert.DoesNotContain("Private custom value", string.Join(" ", page.Rows.SelectMany(x => x.CustomValues.Values)));
        Assert.Equal(0, (await browse.ReadAsync(Principal(admin), "Private custom value", "code", "asc", 1, 20))!.Total);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Partner_custom_browse_correlated_index_search_and_paging_execute_in_relational_database()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var admin = await PartnerAdminAsync(db);
            await PublishAsync(db, admin, Command("segment", "Text", Version(searchable: true, sortable: true)) with { Resource = "BUSINESS_PARTNER" });
            foreach (var value in new[] { "Zulu", "Alpha", "Beta" })
                Assert.True((await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Customer " + Guid.NewGuid().ToString("N"), "Customer", null, null, null, null,
                    CustomDataPatch: "{\"segment\":\"" + value + "\"}"), Principal(admin))).Succeeded);
            var browse = Browse(db);
            var page = (await browse.ReadAsync(Principal(admin), null, "custom.segment", "asc", 2, 1))!;
            Assert.Equal(3, page.Total); Assert.Equal("Beta", Assert.Single(page.Rows).CustomValues["custom.segment"]);
            Assert.Equal(1, (await browse.ReadAsync(Principal(admin), "Zulu", "custom.segment", "desc", 1, 1))!.Total);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static BusinessPartnerBrowseService Browse(ApplicationDbContext db) => new(db, new AllowAllPermissionChecker(), new FieldAccessService(db), RuntimeService(db));
}
