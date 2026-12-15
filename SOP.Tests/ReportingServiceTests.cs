using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed partial class ReportingServiceTests
{
    [Fact]
    public async Task Create_test_publish_save_view_schedule_preview_and_export()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        await SeedCompanyAsync(db, user.Id);
        var service = Service(db);
        var principal = Principal(user);

        var created = await service.CreateDefinitionAsync(
            new CreateReportDefinitionCommand(
                "Company Health Report",
                ReportDatasetCodes.Company,
                ReportDefinitionTypes.Custom,
                """[{"field":"code","label":"Code"}]""",
                "{}",
                """[{"field":"code","direction":"asc"}]""",
                "[]",
                "[]",
                "[]",
                """{"type":"Table"}""",
                100,
                "Unit test report"),
            principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("RPT0001", created.Code);

        var definition = await db.ReportDefinitions.SingleAsync();
        var tested = await service.TestDefinitionAsync(
            definition.Id,
            definition.Version,
            principal);
        Assert.True(tested.Succeeded, string.Join("; ", tested.Errors ?? []));

        await db.Entry(definition).ReloadAsync();
        var published = await service.PublishDefinitionAsync(
            definition.Id,
            definition.Version,
            principal);
        Assert.True(published.Succeeded, string.Join("; ", published.Errors ?? []));

        var view = await service.SaveViewAsync(
            new SaveReportViewCommand(
                definition.Id,
                "My company list",
                SavedViewScopes.Private,
                null,
                null,
                "{}",
                """[{"field":"code","direction":"asc"}]""",
                """[{"field":"code"},{"field":"name"}]""",
                true),
            principal);
        Assert.True(view.Succeeded, string.Join("; ", view.Errors ?? []));

        var schedule = await service.CreateScheduleAsync(
            new CreateReportScheduleCommand(
                definition.Id,
                view.Id,
                "Daily company export",
                ReportScheduleFrequencies.Daily,
                "Asia/Jakarta",
                null,
                new TimeOnly(8, 0),
                new DateOnly(2026, 7, 28),
                null,
                [ReportOutputFormats.Csv, ReportOutputFormats.Xlsx],
                [user.Id],
                true,
                72,
                3),
            principal);
        Assert.True(schedule.Succeeded, string.Join("; ", schedule.Errors ?? []));

        var preview = await service.RunAsync(
            new RunReportCommand(
                definition.Id,
                view.Id,
                new DateOnly(2026, 7, 28),
                "{}",
                ReportOutputFormats.Screen),
            principal);
        Assert.True(preview.Succeeded, string.Join("; ", preview.Errors ?? []));
        Assert.Equal(1, preview.RowCount);
        Assert.NotEmpty(preview.SnapshotKey!);

        var export = await service.ExportAsync(
            new RunReportCommand(
                definition.Id,
                view.Id,
                new DateOnly(2026, 7, 28),
                "{}",
                ReportOutputFormats.Csv),
            principal);
        Assert.True(export.Succeeded, string.Join("; ", export.Errors ?? []));
        Assert.NotNull(export.ExportId);

        Assert.Equal(1, await db.ReportSavedViews.CountAsync());
        Assert.Equal(1, await db.ReportSchedules.CountAsync());
        Assert.Equal(2, await db.ReportExecutions.CountAsync());
        Assert.Equal(1, await db.ReportExports.CountAsync());
        Assert.Equal(7, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Reporting));
        Assert.True(await db.ReportExports.AllAsync(x =>
            x.MaskingApplied &&
            x.SensitiveFieldsSuppressed &&
            x.ExpiresAt > x.CreatedAt));
    }

    [Fact]
    public async Task Create_definition_rejects_raw_sql_or_script_filter()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);

        var result = await service.CreateDefinitionAsync(
            new CreateReportDefinitionCommand(
                "Unsafe report",
                ReportDatasetCodes.Company,
                ReportDefinitionTypes.Custom,
                "[]",
                """{"raw":"select * from users"}""",
                "[]",
                "[]",
                "[]",
                "[]",
                "{}",
                100,
                null),
            Principal(user));

        Assert.False(result.Succeeded);
        Assert.Contains("raw SQL/script", string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.ReportDefinitions.CountAsync());
    }

    [Fact]
    public async Task Preview_rejects_missing_dataset_permission()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var definition = new ReportDefinition
        {
            Code = "RPT0001",
            Name = "Company Published",
            DatasetCode = ReportDatasetCodes.Company,
            RequiredResource = PermissionResources.Company,
            ReportType = ReportDefinitionTypes.Custom,
            Status = ReportDefinitionStatuses.Published,
            ColumnJson = "[]",
            FilterJson = "{}",
            SortJson = "[]",
            GroupJson = "[]",
            AggregateJson = "[]",
            CalculatedFieldJson = "[]",
            VisualizationJson = "{}",
            PreviewRowLimit = 100,
            PublishedAt = DateTime.UtcNow,
            PublishedBy = user.Id,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.ReportDefinitions.Add(definition);
        await db.SaveChangesAsync();

        var service = Service(
            db,
            new DatasetDenyPermissionChecker(PermissionResources.Company));
        var result = await service.RunAsync(
            new RunReportCommand(
                definition.Id,
                null,
                null,
                "{}",
                ReportOutputFormats.Screen),
            Principal(user));

        Assert.False(result.Succeeded);
        Assert.Contains("dataset", string.Join("; ", result.Errors ?? []));
        Assert.Equal(0, await db.ReportExecutions.CountAsync());
    }

    [Fact]
    public async Task Db_context_rejects_published_report_definition_mutation()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var definition = new ReportDefinition
        {
            Code = "RPT0001",
            Name = "Published Company",
            DatasetCode = ReportDatasetCodes.Company,
            RequiredResource = PermissionResources.Company,
            ReportType = ReportDefinitionTypes.Custom,
            Status = ReportDefinitionStatuses.Published,
            ColumnJson = "[]",
            FilterJson = "{}",
            SortJson = "[]",
            GroupJson = "[]",
            AggregateJson = "[]",
            CalculatedFieldJson = "[]",
            VisualizationJson = "{}",
            PreviewRowLimit = 100,
            PublishedAt = DateTime.UtcNow,
            PublishedBy = user.Id,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.ReportDefinitions.Add(definition);
        await db.SaveChangesAsync();

        definition.Name = "Mutated published report";
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("Published immutable", exception.Message);
    }

    private static ReportingService Service(
        ApplicationDbContext db,
        IPermissionChecker? permissionChecker = null) => new(
        db,
        permissionChecker ?? new AllowAllPermissionChecker(),
        new MasterCodeService(db),
        new TransactionNumberService(db),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<ApplicationUser> SeedUserAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "report.user",
            Email = "report.user@example.co.id",
            FullName = "Report User",
            Status = UserStatuses.Active
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static async Task SeedCompanyAsync(
        ApplicationDbContext db,
        Guid userId)
    {
        db.Companies.Add(new Company
        {
            Code = "CMP0001",
            LegalName = "PT Report Demo",
            DisplayName = "Report Demo",
            Timezone = "Asia/Jakarta",
            DefaultLanguage = "id-ID",
            FiscalYearStartMonth = 1,
            CreatedBy = userId,
            UpdatedBy = userId
        });
        await db.SaveChangesAsync();
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName)
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(true);
    }

    private sealed class DatasetDenyPermissionChecker(
        string deniedResource) : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(!(
                resource == deniedResource &&
                action == PermissionActions.View));
    }
}
