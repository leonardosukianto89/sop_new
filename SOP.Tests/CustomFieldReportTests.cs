using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Configuration;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Custom_report_columns_filter_sort_group_and_export_use_typed_values()
    {
        await using var db = CreateDatabase(); var admin = await SeedCustomReportAsync(db);
        await CheckCustomReportAsync(db, admin);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Custom_report_correlated_filter_sort_and_export_execute_in_relational_database()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { var admin = await SeedCustomReportAsync(db); await CheckCustomReportAsync(db, admin); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Nonexportable_custom_field_is_omitted_from_export_and_cannot_supply_an_export_aggregate()
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("internalScore", "Number", Version(precision: 10, scale: 2, sortable: true) with { IsExportable = false }) with { Resource = "BUSINESS_PARTNER" });
        Assert.True((await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Internal score customer", "Customer", null, null, null, null,
            CustomDataPatch: """{"internalScore":12.5}"""), Principal(admin))).Succeeded);
        await new CustomFieldIndexMaintenanceService(db, RuntimeService(db)).ProcessPendingAsync();
        var report = PartnerReport(); report.ColumnJson = """["code","custom.internalScore"]""";
        var result = await ReadReportAsync(db, admin, report, "{}", "[]", 100000);
        Assert.DoesNotContain("custom.internalScore", result.Columns); Assert.Single(result.Rows);
        report.AggregateJson = """[{"field":"custom.internalScore","operation":"sum","alias":"totalScore"}]""";
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadReportAsync(db, admin, report, "{}", "[]", 100000));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Custom_report_cannot_disclose_or_filter_hidden_and_masked_fields(bool visible)
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("privateNote", "Text", Version(filterable: true, sortable: true) with { IsSensitive = true }) with { Resource = "BUSINESS_PARTNER" });
        Assert.True((await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Private report customer", "Customer", null, null, null, null,
            CustomDataPatch: """{"privateNote":"Confidential business value"}"""), Principal(admin))).Succeeded);
        await new CustomFieldIndexMaintenanceService(db, RuntimeService(db)).ProcessPendingAsync();
        var role = Role("Restricted report role"); var user = User("restricted-report-user"); user.PrimaryRoleId = role.Id;
        db.Roles.Add(role); db.Users.Add(user);
        var code = await db.FieldDefinitions.SingleAsync(x => x.FieldKey == "code");
        var secret = await db.FieldDefinitions.SingleAsync(x => x.FieldKey == "custom.privateNote");
        db.RoleFieldAccesses.AddRange(new RoleFieldAccess { RoleId = role.Id, FieldDefinitionId = code.Id, TableVisible = true, FormVisible = true },
            new RoleFieldAccess { RoleId = role.Id, FieldDefinitionId = secret.Id, TableVisible = visible, FormVisible = visible, CanViewUnmasked = false });
        await db.SaveChangesAsync(); var report = PartnerReport(); report.ColumnJson = """["code","custom.privateNote"]""";
        foreach (var limit in new[] { 100, 100000 })
        {
            var projected = await ReadReportAsync(db, user, report, "{}", "[]", limit); Assert.Single(projected.Rows);
            Assert.Equal(visible, projected.Columns.Contains("custom.privateNote"));
            Assert.DoesNotContain("Confidential", JsonSerializer.Serialize(projected));
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadReportAsync(db, user, report, """{"custom.privateNote":"Confidential business value"}""", "[]"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReadReportAsync(db, user, report, "{}", """["custom.privateNote"]"""));
    }

    private static async Task<ApplicationUser> SeedCustomReportAsync(ApplicationDbContext db)
    {
        var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("segment", "Text", Version(searchable: true, filterable: true, sortable: true)) with { Resource = "BUSINESS_PARTNER" });
        await PublishAsync(db, admin, Command("score", "Number", Version(precision: 10, scale: 2, filterable: true, sortable: true)) with { Resource = "BUSINESS_PARTNER" });
        foreach (var item in new[] { ("Retail", 2m), ("Retail", 10m), ("Wholesale", 1m) })
            Assert.True((await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Report customer " + Guid.NewGuid().ToString("N"), "Customer", null, null, null, null,
                CustomDataPatch: JsonSerializer.Serialize(new { segment = item.Item1, score = item.Item2 })), Principal(admin))).Succeeded);
        await new CustomFieldIndexMaintenanceService(db, RuntimeService(db)).ProcessPendingAsync();
        return admin;
    }

    private static async Task CheckCustomReportAsync(ApplicationDbContext db, ApplicationUser admin)
    {
        var report = PartnerReport(); report.ColumnJson = """["code","custom.segment","custom.score"]""";
        var filtered = await ReadReportAsync(db, admin, report, """{"custom.segment":{"contains":" retail "},"custom.score":{"gte":2}}""", """["-custom.score"]""");
        Assert.Equal(2, filtered.Rows.Count); Assert.Equal(new[] { 10m, 2m }, filtered.Rows.Select(x => (decimal)x["custom.score"]!).ToArray());
        Assert.All(filtered.Rows, x => Assert.Equal("Retail", x["custom.segment"]));
        var exported = await ReadReportAsync(db, admin, report, "{}", """["custom.score"]""", 100000);
        Assert.Equal(3, exported.Rows.Count); Assert.Equal(1m, exported.Rows[0]["custom.score"]);
        report.GroupJson = """["custom.segment"]""";
        report.AggregateJson = """[{"field":"custom.score","operation":"sum","alias":"totalScore"}]""";
        var grouped = await ReadReportAsync(db, admin, report, "{}", "[]");
        Assert.Equal(2, grouped.Rows.Count); Assert.Equal(12m, grouped.Rows.Single(x => (string)x["custom.segment"]! == "Retail")["totalScore"]);
    }

    private static ReportDefinition PartnerReport() => new()
    {
        Code = "CUSTOM-BP-TEST", Name = "Custom Business Partners", DatasetCode = ReportDatasetCodes.BusinessPartner,
        RequiredResource = "BUSINESS_PARTNER", Status = "Published", ColumnJson = "[]", FilterJson = "{}", SortJson = "[]",
        GroupJson = "[]", AggregateJson = "[]", CalculatedFieldJson = "[]"
    };

    [Fact]
    public async Task Calendar_date_timestamp_and_boolean_custom_filters_preserve_their_types()
    {
        await using var db = CreateDatabase(); await CheckCustomDatesAsync(db);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Calendar_date_timestamp_and_boolean_custom_filters_run_in_native_database()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await CheckCustomDatesAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task CheckCustomDatesAsync(ApplicationDbContext db)
    {
        var admin = await PartnerAdminAsync(db);
        foreach (var item in new[] { ("anniversary", "Date"), ("contactedAt", "DateTime"), ("subscribed", "Boolean") })
            await PublishAsync(db, admin, Command(item.Item1, item.Item2, Version(filterable: true, sortable: true)) with { Resource = "BUSINESS_PARTNER" });
        var created = await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Calendar date customer", "Customer", null, null, null, null,
            CustomDataPatch: """{"anniversary":"2026-11-03","contactedAt":"2026-11-03T08:00:00+07:00","subscribed":true}"""), Principal(admin));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        await new CustomFieldIndexMaintenanceService(db, RuntimeService(db)).ProcessPendingAsync();
        var date = await db.CustomFieldIndexes.SingleAsync(x => x.DateValue != null);
        Assert.Equal(new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc), date.DateValue);
        Assert.Equal(DateTimeKind.Utc, date.DateValue!.Value.Kind);
        var report = PartnerReport(); report.ColumnJson = """["code","custom.anniversary","custom.contactedAt","custom.subscribed"]""";
        var result = await ReadReportAsync(db, admin, report,
            """{"custom.anniversary":{"eq":"2026-11-03"},"custom.contactedAt":{"eq":"2026-11-03T01:00:00Z"},"custom.subscribed":true}""",
            """["custom.anniversary"]""");
        Assert.Single(result.Rows); Assert.True((bool)result.Rows[0]["custom.subscribed"]!);
        var missing = await ReadReportAsync(db, admin, report, """{"custom.anniversary":"2026-11-04"}""", "[]"); Assert.Empty(missing.Rows);
    }

    [Theory]
    [InlineData("2026-11-03T08:00:00")]
    [InlineData("03/11/2026 08:00 +07:00")]
    [InlineData("2026-11-31T08:00:00Z")]
    public async Task Custom_timestamp_rejects_missing_offset_locale_dates_and_invalid_days(string timestamp)
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        await PublishAsync(db, admin, Command("contactedAt", "DateTime", Version(filterable: true)) with { Resource = "BUSINESS_PARTNER" });
        var result = await AtomicPartner(db).CreateBusinessPartnerAsync(new(Guid.NewGuid(), "Invalid timestamp", "Customer", null, null, null, null,
            CustomDataPatch: JsonSerializer.Serialize(new { contactedAt = timestamp })), Principal(admin));
        Assert.False(result.Succeeded); Assert.Empty(await db.BusinessPartners.ToListAsync()); Assert.Empty(await db.CustomFieldIndexes.ToListAsync());
    }

    [Theory]
    [InlineData("Date", "03/11/2026")]
    [InlineData("DateTime", "2026-11-03T08:00:00")]
    [InlineData("DateTime", "03/11/2026 08:00 +07:00")]
    public async Task Calendar_custom_defaults_are_validated_before_a_definition_can_be_published(string type, string value)
    {
        await using var db = CreateDatabase(); var admin = await PartnerAdminAsync(db);
        var result = await ConfigurationService(db).CreateAsync(Principal(admin), Command("invalidDefault", type,
            Version(defaultKind: "Literal", defaultValue: JsonSerializer.Serialize(value))) with { Resource = "BUSINESS_PARTNER" });
        Assert.False(result.Succeeded); Assert.Empty(await db.CustomFieldDefinitions.ToListAsync());
    }
    private static Task<ReportTable> ReadReportAsync(ApplicationDbContext db, ApplicationUser admin, ReportDefinition report,
        string filter, string sort, int limit = 100) =>
        new ReportDataEngine(db).ReadAsync(report, Principal(admin), null, filter, sort, report.ColumnJson, limit, default);
}
