using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Reporting;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;
using System.Text.Json;

namespace SOP.Tests;

public sealed partial class ReportingServiceTests
{
    [Fact]
    public async Task Saved_view_page_preview_and_export_apply_selected_filter_columns_and_as_of_date()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        db.Companies.AddRange(new Company { Code = "CMP0002", LegalName = "Second company", DisplayName = "Second", CreatedBy = user.Id },
            new Company { Code = "CMP0003", LegalName = "Third company", DisplayName = "Third", CreatedBy = user.Id }); await db.SaveChangesAsync();
        var service = Service(db); var definition = await PublishedPageReportAsync(db, user, service);
        var saved = await service.SaveViewAsync(new(definition.Id, "Second company only", SavedViewScopes.Private, null, null,
            """{"code":{"gte":"CMP0002"}}""", """[{"field":"code","direction":"desc"}]""", """[{"field":"code"}]""", false), Principal(user));
        Assert.True(saved.Succeeded, string.Join(";", saved.Errors ?? []));
        var page = ReportPage(db, user); page.Type = "saved-view"; page.Id = saved.Id!.Value;
        Assert.IsType<PageResult>(await page.OnGetAsync()); Assert.True(page.CanRun); Assert.Equal(saved.Id, page.SelectedViewId);
        page.AsOfDate = new(2026, 11, 1); page.RunParametersJson = "{}";
        page.ModelState.AddModelError("NewScheduleName", "The NewScheduleName field is required.");
        page.ModelState.AddModelError("NewViewName", "The NewViewName field is required.");
        var result = Assert.IsType<RedirectToPageResult>(await page.OnPostPreviewAsync(definition.Id));
        Assert.Equal("execution", result.RouteValues!["type"]); var execution = await db.ReportExecutions.SingleAsync();
        Assert.Equal(saved.Id, execution.SavedViewId); Assert.Equal(new DateOnly(2026, 11, 1), execution.AsOfDate);
        var table = JsonSerializer.Deserialize<ReportTable>(execution.ResultJson)!;
        Assert.Single(table.Columns); Assert.Equal(2, table.Rows.Count);
        Assert.Equal("CMP0003", table.Rows[0].Values.Single()!.ToString()); Assert.Equal("CMP0002", table.Rows[1].Values.Single()!.ToString());
        var exported = Assert.IsType<RedirectToPageResult>(await page.OnPostExportAsync(definition.Id, "CSV")); Assert.Equal("execution", exported.RouteValues!["type"]);
        Assert.Equal(2, await db.ReportExecutions.CountAsync(x => x.SavedViewId == saved.Id)); Assert.Single(await db.ReportExports.ToListAsync());
    }

    [Fact]
    public async Task Definition_selector_excludes_other_private_views_and_tampered_selection_is_rejected()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var service = Service(db); var definition = await PublishedPageReportAsync(db, user, service);
        var other = new ApplicationUser { UserName = "other-view-owner", Email = "other@example.test", FullName = "Other", Status = UserStatuses.Active }; db.Users.Add(other); await db.SaveChangesAsync();
        var saved = await service.SaveViewAsync(new(definition.Id, "Private other view", SavedViewScopes.Private, null, null, "{}", "[]", "[]", false), Principal(other)); Assert.True(saved.Succeeded);
        var page = ReportPage(db, user); page.Id = definition.Id; Assert.IsType<PageResult>(await page.OnGetAsync()); Assert.Empty(page.AvailableViews);
        page.SelectedViewId = saved.Id; Assert.IsType<NotFoundResult>(await page.OnGetAsync());
        await page.OnPostPreviewAsync(definition.Id); Assert.Empty(await db.ReportExecutions.ToListAsync());
    }

    [Fact]
    public async Task Invalid_run_date_or_unpublished_view_does_not_generate_execution()
    {
        await using var db = CreateDatabase(); var user = await SeedUserAsync(db); await SeedCompanyAsync(db, user.Id);
        var service = Service(db); var definition = await PublishedPageReportAsync(db, user, service);
        var page = ReportPage(db, user); page.ModelState.AddModelError("AsOfDate", "Invalid date"); await page.OnPostPreviewAsync(definition.Id);
        Assert.Empty(await db.ReportExecutions.ToListAsync());
        var draft = new ReportDefinition { Code = "RPT-DRAFT-PAGE", Name = "Draft", RequiredResource = "COMPANY", CreatedBy = user.Id }; db.ReportDefinitions.Add(draft); await db.SaveChangesAsync();
        page = ReportPage(db, user); page.Id = draft.Id; Assert.IsType<PageResult>(await page.OnGetAsync()); Assert.False(page.CanRun); Assert.NotNull(page.RunUnavailable);
    }

    private static SOP.Pages.Reports.OverviewModel ReportPage(SOPDB.Persistence.ApplicationDbContext db, ApplicationUser user) => new(db, Service(db), new AllowAllPermissionChecker())
    { PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = Principal(user) } } };
    private static async Task<ReportDefinition> PublishedPageReportAsync(SOPDB.Persistence.ApplicationDbContext db, ApplicationUser user, ReportingService service, string aggregateJson = "[]",
        string columnJson = """[{"field":"code"},{"field":"name"}]""")
    {
        var created = await service.CreateDefinitionAsync(new("Page company report", ReportDatasetCodes.Company, ReportDefinitionTypes.Custom,
            columnJson, "{}", "[]", "[]", aggregateJson, "[]", "{}", 100, null), Principal(user)); Assert.True(created.Succeeded);
        var definition = await db.ReportDefinitions.SingleAsync(); Assert.True((await service.TestDefinitionAsync(definition.Id, definition.Version, Principal(user))).Succeeded);
        Assert.True((await service.PublishDefinitionAsync(definition.Id, definition.Version, Principal(user))).Succeeded); return definition;
    }
}
