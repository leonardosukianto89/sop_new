using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed partial class ReportingServiceTests
{
    [Theory]
    [InlineData(ReportDefinitionStatuses.Published, false)]
    [InlineData(ReportDefinitionStatuses.Retired, false)]
    [InlineData(ReportDefinitionStatuses.Published, true)]
    [InlineData(ReportDefinitionStatuses.Retired, true)]
    public async Task Published_or_retired_report_can_only_archive_without_changing_definition(string status, bool changeContent)
    {
        await using var db=CreateDatabase();
        var user=await SeedUserAsync(db);
        var report=new ReportDefinition {Code="RPT-ARCHIVE",Name="Archive report",Status=status,
            RequiredResource=PermissionResources.Company,CreatedBy=user.Id,UpdatedBy=user.Id};
        db.ReportDefinitions.Add(report);
        var execution=new ReportExecution {Number="REX-ARCHIVE",ReportDefinitionId=report.Id,
            RequestedBy=user.Id,SnapshotKey="archive-history",PermissionScopeHash="scope"};
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync();
        if(changeContent)
        {
            report.IsDeleted=true;report.Name="Changed content";
            await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
            return;
        }
        var http=new DefaultHttpContext {User=Principal(user)};
        var context=new PageContext {HttpContext=http};
        var page=new SOP.Pages.RecordActions.DeleteModel(db,new AllowAllPermissionChecker(),new AuditService(db), null!, null!)
        {
            Kind="report-definition",Id=report.Id,ExpectedVersion=report.Version,ReturnUrl="/Reports",
            PageContext=context,Url=new UrlHelper(new ActionContext {HttpContext=http,
                RouteData=new Microsoft.AspNetCore.Routing.RouteData(),ActionDescriptor=new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()}),
            TempData=new TempDataDictionary(http,new ArchiveTempData())
        };
        Assert.IsType<LocalRedirectResult>(await page.OnPostAsync(default));
        var archived=await db.ReportDefinitions.IgnoreQueryFilters().SingleAsync(x=>x.Id==report.Id);
        Assert.True(archived.IsDeleted);Assert.Equal("Archive report",archived.Name);
        Assert.Equal(status,archived.Status);Assert.NotNull(archived.DeletedAt);Assert.Equal(user.Id,archived.DeletedBy);
        Assert.True(await db.ReportExecutions.AnyAsync(x=>x.Id==execution.Id));
        Assert.True(await db.AuditLogs.AnyAsync(x=>x.Action=="DELETE"&&x.EntityId==report.Id.ToString()));
        archived.Name="Changed after archive";
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
    private sealed class ArchiveTempData:ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();
        public void SaveTempData(HttpContext context,IDictionary<string,object> values){}
    }
}
