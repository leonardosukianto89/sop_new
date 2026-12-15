using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class HttpEditorVersionTests
{
    [Fact]
    public async Task User_http_update_advances_version_and_stale_edit_preserves_profile_and_roles()
    {
        var services=new ServiceCollection();services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider=services.BuildServiceProvider();await using var scope=provider.CreateAsyncScope();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var role=new ApplicationRole { Code="GUEST",Name="Guest",NormalizedName="GUEST" };
        var user=new ApplicationUser { UserName="version.user",Email="version@example.test",EmailCanonical="version@example.test",FullName="Original",SecurityStamp=Guid.NewGuid().ToString(),Status=UserStatuses.Active,PrimaryRoleId=role.Id };
        db.AddRange(role,user);db.UserRoles.Add(new IdentityUserRole<Guid> {UserId=user.Id,RoleId=role.Id});await db.SaveChangesAsync();
        SOP.Pages.Users.EditModel Page(long version,string name)=>new(db,userManager,new Allow(),new AuditService(db),null!)
        { BaseVersion=version,Input=new() {Id=user.Id,Username="version.user",Email="version@example.test",FullName=name,Status=UserStatuses.Active,
            PrimaryRoleId=role.Id,SelectedRoleIds=[role.Id],PreferredLanguage="id",PreferredTimezone="Asia/Jakarta"},PageContext=Context(),TempData=Temp() };
        Assert.IsType<RedirectToPageResult>(await Page(1,"FIRST").OnPostAsync(user.Id));
        Assert.Equal(2,user.Version);Assert.Equal("FIRST",user.FullName);
        foreach(var version in new long[]{1,0})
        {
            var stale=Page(version,"STALE");Assert.IsType<PageResult>(await stale.OnPostAsync(user.Id));
            Assert.False(stale.ModelState.IsValid);Assert.Equal("FIRST",user.FullName);Assert.Equal(2,user.Version);
        }
        Assert.Single(await db.UserRoles.ToListAsync());Assert.Single(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Role_http_update_advances_version_and_rejects_stale_or_missing_version()
    {
        var services = new ServiceCollection(); services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider=services.BuildServiceProvider();
        await using var scope=provider.CreateAsyncScope();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var role=new ApplicationRole { Code="QA-HTTP",Name="Original",NormalizedName="ORIGINAL" };
        db.Roles.Add(role); await db.SaveChangesAsync();
        SOP.Pages.Roles.EditModel Page(long version,string name) => new(db,
            scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),new Allow(),new AuditService(db))
        { BaseVersion=version,Input=new() { Id=role.Id,Name=name },PageContext=Context(),TempData=Temp() };
        Assert.IsType<RedirectToPageResult>(await Page(1,"FIRST").OnPostAsync(role.Id));
        Assert.Equal(2,role.Version);Assert.Equal("FIRST",role.Name);
        foreach(var version in new long[]{1,0})
        {
            var stale=Page(version,"STALE");
            Assert.IsType<PageResult>(await stale.OnPostAsync(role.Id));
            Assert.False(stale.ModelState.IsValid);
            Assert.Equal("FIRST",role.Name);Assert.Equal(2,role.Version);
        }
        Assert.Single(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Setting_http_update_advances_version_and_rejects_stale_value()
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var setting=new SystemSetting { SettingKey="qa.version",Label="QA",DataType="Integer",Value="1",Module="Custom" };
        db.SystemSettings.Add(setting);await db.SaveChangesAsync();
        var page=new SOP.Pages.Settings.IndexModel(db,new Allow(),new AuditService(db),new WorkspaceSelectionService(db,new AuditService(db)),new TransactionNumberService(db)) {PageContext=Context(),TempData=Temp()};
        await page.OnPostUpdateAsync(setting.Id,"2",1);
        Assert.Equal("2",setting.Value);Assert.Equal(2,setting.Version);
        await page.OnPostUpdateAsync(setting.Id,"3",1);
        await page.OnPostUpdateAsync(setting.Id,"4");
        Assert.Equal("2",setting.Value);Assert.Equal(2,setting.Version);
        Assert.Single(await db.AuditLogs.ToListAsync());
    }
    private static PageContext Context()=>new() { HttpContext=new DefaultHttpContext { User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,Guid.NewGuid().ToString())},"Test")) } };
    private static ITempDataDictionary Temp()=>new TempDataDictionary(new DefaultHttpContext(),new EmptyTemp());
    private sealed class EmptyTemp:ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext c)=>new Dictionary<string,object>();
        public void SaveTempData(HttpContext c,IDictionary<string,object> values){}
    }
    private sealed class Allow:IPermissionChecker
    {public Task<bool> HasPermissionAsync(ClaimsPrincipal p,string r,string a)=>Task.FromResult(true);}
}
