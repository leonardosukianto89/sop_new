using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed partial class ReportingServiceTests
{
    [Theory]
    [InlineData("column")]
    [InlineData("sort")]
    [InlineData("filter")]
    [InlineData("group")]
    [InlineData("aggregate")]
    [InlineData("column-in-grouped-report")]
    public async Task Unknown_dataset_references_cannot_pass_test_or_publish_even_on_empty_datasets(string part)
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);
        var created = await service.CreateDefinitionAsync(new("Invalid references", "Company", "Custom",
            part.StartsWith("column") ? "[\"qa_missing_field\"]" : "[\"code\"]",
            part == "filter" ? "{\"qa_missing_field\":\"value\"}" : "{}",
            part == "sort" ? "[\"qa_missing_field\"]" : "[]",
            part is "group" ? "[\"qa_missing_field\"]" : part == "column-in-grouped-report" ? "[\"code\"]" : "[]",
            part == "aggregate" ? "[{\"field\":\"qa_missing_field\",\"operation\":\"sum\"}]" : "[]",
            "[]", "{}", 20, null), Principal(user));
        Assert.True(created.Succeeded);
        var definition = await db.ReportDefinitions.SingleAsync();
        var tested = await service.TestDefinitionAsync(definition.Id, definition.Version, Principal(user));
        Assert.False(tested.Succeeded);
        Assert.Contains("qa_missing_field", string.Join("; ", tested.Errors ?? []));
        Assert.Equal("Draft", definition.Status);
        Assert.Equal(1, definition.Version);
        Assert.Null(definition.TestedAt);
        Assert.False(await db.AuditLogs.AnyAsync(x => x.Action == "TEST"));
        Assert.False((await service.PublishDefinitionAsync(definition.Id, definition.Version, Principal(user))).Succeeded);
    }

    [Fact]
    public async Task Legacy_tested_unknown_column_is_revalidated_before_publication()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var definition = new ReportDefinition { Code = "RPT-LEGACY", Name = "Legacy invalid", DatasetCode = "Company",
            RequiredResource = PermissionResources.Company, Status = "Tested", ColumnJson = "[\"qa_missing_field\"]",
            CreatedBy = user.Id, UpdatedBy = user.Id, TestedAt = DateTime.UtcNow, TestedBy = user.Id };
        db.ReportDefinitions.Add(definition);
        await db.SaveChangesAsync();
        var result = await Service(db).PublishDefinitionAsync(definition.Id, definition.Version, Principal(user));
        Assert.False(result.Succeeded);
        Assert.Equal("Tested", definition.Status);
        Assert.Null(definition.PublishedAt);
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Unsupported_calculated_configuration_is_rejected_instead_of_silently_ignored()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);
        var created = await service.CreateDefinitionAsync(new("Calculated configuration", "Company", "Custom", "[\"code\"]",
            "{}", "[]", "[]", "[]", "[{\"field\":\"unknown_formula\",\"expression\":\"missing * 2\"}]", "{}", 20, null), Principal(user));
        Assert.True(created.Succeeded);
        var definition = await db.ReportDefinitions.SingleAsync();
        var result = await service.TestDefinitionAsync(definition.Id, 1, Principal(user));
        Assert.False(result.Succeeded);
        Assert.Contains("Calculated fields", string.Join("; ", result.Errors ?? []));
        Assert.Equal("Draft", definition.Status);
    }
}
