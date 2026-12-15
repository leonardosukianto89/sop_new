using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;
using System.Text.Json;

namespace SOP.Tests;

public sealed partial class ReportingServiceTests
{
    [Fact]
    public async Task Existing_demo_count_operator_runs_all_widget_types_without_rewriting_definition()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        db.Companies.Add(new Company { Code = "CMP0002", LegalName = "Second", DisplayName = "Second", CreatedBy = user.Id }); await db.SaveChangesAsync();
        const string legacyAggregate = """[{"field":"count","operator":"count"}]""";
        const string legacyColumns = """[{"field":"code"},{"field":"name"},{"field":"status"},{"field":"dataset"}]""";
        var reports = Service(db); var definition = await PublishedPageReportAsync(db, user, reports, legacyAggregate, legacyColumns);
        var version = definition.Version;
        var dashboard = new Dashboard { Code = "DB-LEGACY-COUNT", Name = "Existing demo", OwnerType = DashboardOwnerTypes.User, OwnerUserId = user.Id, CreatedBy = user.Id };
        db.Dashboards.Add(dashboard);
        foreach (var type in new[] { DashboardWidgetTypes.Kpi, DashboardWidgetTypes.Table, DashboardWidgetTypes.Chart })
            db.DashboardWidgets.Add(new DashboardWidget { DashboardId = dashboard.Id, WidgetKey = type, Title = type, WidgetType = type, ReportDefinitionId = definition.Id });
        await db.SaveChangesAsync();
        var run = await new ReportDashboardService(db, reports, new AllowAllPermissionChecker()).RunAsync(dashboard.Id, new(2026, 11, 1), "{}", Principal(user));
        Assert.True(run.Succeeded); Assert.All(run.Widgets, x => Assert.True(x.Succeeded, x.Error));
        Assert.Equal(2m, run.Widgets.Single(x => x.WidgetType == DashboardWidgetTypes.Kpi).KpiValue);
        Assert.Equal(2m, run.Widgets.Single(x => x.WidgetType == DashboardWidgetTypes.Chart).Chart.Single().Value);
        Assert.Equal("2", run.Widgets.Single(x => x.WidgetType == DashboardWidgetTypes.Table).Rows.Single().Values.Single()!.ToString());
        Assert.Equal(3, await db.ReportExecutions.CountAsync());
        Assert.Equal(legacyAggregate, definition.AggregateJson); Assert.Equal(version, definition.Version);
        Assert.Equal(legacyColumns, definition.ColumnJson);
    }

    [Fact]
    public async Task Canonical_aggregate_still_rejects_unknown_projection_and_legacy_count_validates_filter()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var definition = new ReportDefinition { DatasetCode = ReportDatasetCodes.Company, RequiredResource = "COMPANY",
            ColumnJson = """[{"field":"notAColumn"}]""", AggregateJson = """[{"field":"*","operation":"count"}]""" };
        var engine = new ReportDataEngine(db);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => engine.ReadAsync(definition, Principal(user), null, "{}", "[]", definition.ColumnJson, 100, default));
        Assert.Contains("Unknown dataset column", error.Message);
        definition.AggregateJson = """[{"field":"count","operator":"count"}]""";
        error = await Assert.ThrowsAsync<InvalidOperationException>(() => engine.ReadAsync(definition, Principal(user), null, """{"notAColumn":"value"}""", "[]", definition.ColumnJson, 100, default));
        Assert.Contains("Unknown", error.Message);
    }

    [Fact]
    public async Task Dashboard_runs_kpi_table_chart_from_real_scoped_execution_snapshots()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        db.Companies.Add(new Company { Code = "CMP0002", LegalName = "Second", DisplayName = "Second", CreatedBy = user.Id, FiscalYearStartMonth = 7 }); await db.SaveChangesAsync();
        var reports = Service(db); var definition = await PublishedPageReportAsync(db, user, reports);
        var dashboard = new Dashboard { Code = "DB-RUNTIME", Name = "Runtime", OwnerType = DashboardOwnerTypes.User, OwnerUserId = user.Id, CreatedBy = user.Id };
        db.Dashboards.Add(dashboard);
        foreach (var type in new[] { DashboardWidgetTypes.Kpi, DashboardWidgetTypes.Table, DashboardWidgetTypes.Chart })
            db.DashboardWidgets.Add(new DashboardWidget { DashboardId = dashboard.Id, WidgetKey = type, Title = type + " runtime", WidgetType = type, ReportDefinitionId = definition.Id });
        await db.SaveChangesAsync(); var runtime = new ReportDashboardService(db, reports, new AllowAllPermissionChecker());
        var run = await runtime.RunAsync(dashboard.Id, new(2026, 11, 1), "{}", Principal(user));
        Assert.True(run.Succeeded); Assert.Equal(3, run.Widgets.Count); Assert.All(run.Widgets, x => Assert.True(x.Succeeded, x.Error));
        Assert.Equal(2, run.Widgets.Single(x => x.WidgetType == DashboardWidgetTypes.Kpi).KpiValue);
        Assert.Equal(2, run.Widgets.Single(x => x.WidgetType == DashboardWidgetTypes.Table).Rows.Count);
        Assert.Equal(2, run.Widgets.Single(x => x.WidgetType == DashboardWidgetTypes.Chart).Chart.Count);
        Assert.All(run.Widgets.SelectMany(x => x.Chart), x => Assert.Equal(1, x.Value));
        Assert.Equal(3, await db.ReportExecutions.CountAsync()); Assert.All(await db.ReportExecutions.ToListAsync(), x => Assert.Equal(user.Id, x.RequestedBy));
        Assert.All(run.Widgets, x => { Assert.NotNull(x.ExecutionId); Assert.NotNull(x.SnapshotAtUtc); });
    }

    [Fact]
    public async Task Dashboard_rejects_foreign_private_ownership_without_creating_executions()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db);
        var other = new ApplicationUser { UserName = "other-dashboard", Email = "other-dashboard@example.test", FullName = "Other dashboard", Status = UserStatuses.Active }; db.Users.Add(other);
        var dashboard = new Dashboard { Code = "DB-PRIVATE", Name = "Private", OwnerType = DashboardOwnerTypes.User, OwnerUserId = other.Id }; db.Dashboards.Add(dashboard); await db.SaveChangesAsync();
        var runtime = new ReportDashboardService(db, Service(db), new AllowAllPermissionChecker());
        Assert.False((await runtime.RunAsync(dashboard.Id, new(2026, 11, 1), "{}", Principal(user))).Succeeded);
        Assert.Empty(await DashboardAccess.VisibleTo(db, user.Id).ToListAsync()); Assert.Empty(await db.ReportExecutions.ToListAsync());
        user.IsBuiltinAdmin = true; await db.SaveChangesAsync(); Assert.Empty(await DashboardAccess.VisibleTo(db, user.Id).ToListAsync());
    }

    [Fact]
    public async Task Widget_errors_and_private_saved_views_do_not_hide_successful_widgets_or_leak_rows()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var other = new ApplicationUser { UserName = "private-widget-owner", Email = "private-widget@example.test", FullName = "Other", Status = UserStatuses.Active }; db.Users.Add(other); await db.SaveChangesAsync();
        var reports = Service(db); var definition = await PublishedPageReportAsync(db, user, reports);
        var saved = await reports.SaveViewAsync(new(definition.Id, "Other private", SavedViewScopes.Private, null, null, "{}", "[]", "[]", false), Principal(other)); Assert.True(saved.Succeeded);
        var dashboard = new Dashboard { Code = "DB-PARTIAL", Name = "Partial", OwnerType = DashboardOwnerTypes.User, OwnerUserId = user.Id }; db.Dashboards.Add(dashboard);
        db.DashboardWidgets.AddRange(new DashboardWidget { DashboardId = dashboard.Id, WidgetKey = "GOOD", Title = "Visible data", ReportDefinitionId = definition.Id },
            new DashboardWidget { DashboardId = dashboard.Id, WidgetKey = "PRIVATE", Title = "Private data", ReportDefinitionId = definition.Id, SavedViewId = saved.Id },
            new DashboardWidget { DashboardId = dashboard.Id, WidgetKey = "MISSING", Title = "Missing report" }); await db.SaveChangesAsync();
        var run = await new ReportDashboardService(db, reports, new AllowAllPermissionChecker()).RunAsync(dashboard.Id, new(2026, 11, 1), "{}", Principal(user));
        Assert.True(run.Succeeded); Assert.Single(run.Widgets.Where(x => x.Succeeded)); Assert.Equal(2, run.Widgets.Count(x => x.Error is not null));
        Assert.All(run.Widgets.Where(x => x.Error is not null), x => Assert.Empty(x.Rows)); Assert.Single(await db.ReportExecutions.ToListAsync());
    }

    [Fact]
    public async Task Widget_filter_and_saved_view_apply_before_rendering_and_dataset_denial_yields_no_rows()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var reports = Service(db); var definition = await PublishedPageReportAsync(db, user, reports);
        var saved = await reports.SaveViewAsync(new(definition.Id, "Filtered", SavedViewScopes.Private, null, null, "{}", "[]", """[{"field":"code"}]""", false), Principal(user)); Assert.True(saved.Succeeded);
        var dashboard = new Dashboard { Code = "DB-FILTER", Name = "Filter", OwnerType = DashboardOwnerTypes.User, OwnerUserId = user.Id }; db.Dashboards.Add(dashboard);
        db.DashboardWidgets.Add(new DashboardWidget { DashboardId = dashboard.Id, WidgetKey = "FILTER", Title = "Filtered", ReportDefinitionId = definition.Id,
            SavedViewId = saved.Id, ConfigurationJson = """{"filter":{"code":"MISSING"}}""" }); await db.SaveChangesAsync();
        var run = await new ReportDashboardService(db, reports, new AllowAllPermissionChecker()).RunAsync(dashboard.Id, new(2026, 11, 1), "{}", Principal(user));
        Assert.True(run.Succeeded); Assert.Empty(run.Widgets.Single().Rows); Assert.Single(run.Widgets.Single().Columns);
        var deny = new DatasetDenyPermissionChecker("COMPANY");
        var rejected = await new ReportDashboardService(db, Service(db, deny), deny).RunAsync(dashboard.Id, new(2026, 11, 1), "{}", Principal(user));
        Assert.False(rejected.Succeeded); Assert.Empty(rejected.Widgets.Single().Rows); Assert.Single(await db.ReportExecutions.ToListAsync());
    }

    [Fact]
    public async Task Saved_view_validation_rejects_unknown_filter_before_allocating_code_or_audit()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var reports = Service(db); var definition = await PublishedPageReportAsync(db, user, reports); var audits = await db.AuditLogs.CountAsync();
        var result = await reports.SaveViewAsync(new(definition.Id, "Invalid", SavedViewScopes.Private, null, null, """{"unknownField":"value"}""", "[]", "[]", false), Principal(user));
        Assert.False(result.Succeeded); Assert.Empty(await db.ReportSavedViews.ToListAsync()); Assert.Equal(audits, await db.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Execution_listing_hides_other_users_and_obsolete_permission_scope_snapshots()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var reports = Service(db); var definition = await PublishedPageReportAsync(db, user, reports);
        var first = await reports.RunAsync(new(definition.Id, null, new(2026, 11, 1), "{}", "Screen"), Principal(user)); Assert.True(first.Succeeded);
        var other = new ApplicationUser { UserName = "other-execution", Email = "other-execution@example.test", FullName = "Other", Status = UserStatuses.Active }; db.Users.Add(other); await db.SaveChangesAsync();
        Assert.True((await reports.RunAsync(new(definition.Id, null, new(2026, 11, 1), "{}", "Screen"), Principal(other))).Succeeded);
        var visible = await ReportExecutionAccess.VisibleToAsync(db, Principal(user), new AllowAllPermissionChecker()); Assert.Single(await visible.ToListAsync());
        var role = new ApplicationRole { Name = "Changed report scope", NormalizedName = "CHANGED REPORT SCOPE" };
        db.Roles.Add(role); db.UserRoles.Add(new() { UserId = user.Id, RoleId = role.Id }); await db.SaveChangesAsync();
        Assert.Empty(await (await ReportExecutionAccess.VisibleToAsync(db, Principal(user), new AllowAllPermissionChecker())).ToListAsync());
    }
}
