using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SOPAPPLICATION.Communication;
using SOPDB.Communication;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class LocalDemoEmailTests
{
    [Fact]
    public async Task Capture_is_encrypted_survives_restart_and_does_not_render_html()
    {
        using var f=new Fixture();const string secret="activation-token-secret-not-in-files";
        var result=await f.Delivery.SendAsync(new("demo@example.invalid","Subject","https://demo.example/Account/Register?token="+secret,"<script>alert('x')</script>"));
        Assert.True(result.Succeeded);Assert.Equal("local-demo",result.Channel);Assert.True(await f.Delivery.CheckHealthAsync());
        var files=Directory.GetFiles(f.Root);Assert.Single(files);Assert.EndsWith(".mail",files[0]);
        var bytes=await File.ReadAllBytesAsync(files[0]);Assert.DoesNotContain(secret,Encoding.UTF8.GetString(bytes));Assert.DoesNotContain("demo@example.invalid",Encoding.UTF8.GetString(bytes));
        var restarted=f.NewDelivery();var list=await restarted.ListAsync();Assert.Single(list);Assert.Equal("demo@example.invalid",list[0].Recipient);
        var preview=await restarted.PreviewAsync(list[0].Id);Assert.Contains(secret,preview!.TextBody);Assert.DoesNotContain("<script>",preview.TextBody);
        var wrongKeys=new LocalDemoEmailDelivery(Microsoft.Extensions.Options.Options.Create(f.Options),new EphemeralDataProtectionProvider(),f.Environment,f.Clock);
        Assert.Null(await wrongKeys.PreviewAsync(list[0].Id));Assert.False(await wrongKeys.CheckHealthAsync());
    }

    [Fact]
    public async Task Expiry_hides_body_and_manual_cleanup_removes_only_expired_captures()
    {
        using var f=new Fixture();await f.Delivery.SendAsync(new("one@example.invalid","Old","old token"));
        f.Clock.Utc=f.Clock.Utc.AddDays(6);await f.Delivery.SendAsync(new("two@example.invalid","New","new token"));
        f.Clock.Utc=f.Clock.Utc.AddDays(2);var list=await f.Delivery.ListAsync();Assert.Equal(2,list.Count);
        var old=list.Single(x=>x.Subject=="Old");Assert.True(old.Expired);Assert.Null((await f.Delivery.PreviewAsync(old.Id))!.TextBody);
        Assert.Equal(1,await f.Delivery.RemoveExpiredAsync());Assert.Single(await f.Delivery.ListAsync());
        Assert.Equal(0,await f.Delivery.RemoveExpiredAsync());Assert.Contains("new token",(await f.Delivery.PreviewAsync(list.Single(x=>x.Subject=="New").Id))!.TextBody);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("relative")]
    [InlineData("content")]
    [InlineData("retention")]
    public async Task Explicit_safe_configuration_is_required(string kind)
    {
        using var f=new Fixture();if(kind=="disabled")f.Options.Enabled=false;if(kind=="relative")f.Options.StorageRoot="relative-mail";
        if(kind=="content")f.Options.StorageRoot=Path.Combine(f.Environment.ContentRootPath,"wwwroot","mail");if(kind=="retention")f.Options.RetentionDays=0;
        var delivery=f.NewDelivery();Assert.False(delivery.IsConfigured);Assert.False(await delivery.CheckHealthAsync());
        Assert.Equal("DEMO_EMAIL_NOT_CONFIGURED",(await delivery.SendAsync(new("test@example.invalid","Subject","Body"))).ErrorCode);
    }

    [Fact]
    public async Task Full_or_unwritable_store_fails_clearly_and_retry_works_after_recovery()
    {
        using var f=new Fixture();f.Options.MaxMessages=1;
        Assert.True((await f.Delivery.SendAsync(new("test@example.invalid","First","Body"))).Succeeded);
        Assert.Equal("DEMO_EMAIL_INBOX_FULL",(await f.Delivery.SendAsync(new("test@example.invalid","Second","Body"))).ErrorCode);Assert.False(await f.Delivery.CheckHealthAsync());
        f.Clock.Utc=f.Clock.Utc.AddDays(8);Assert.Equal(1,await f.Delivery.RemoveExpiredAsync());Assert.True(await f.Delivery.CheckHealthAsync());
        Assert.True((await f.Delivery.SendAsync(new("test@example.invalid","Retry","Body"))).Succeeded);
        var blocked=Path.Combine(f.Root,"blocked");await File.WriteAllTextAsync(blocked,"not a directory");f.Options.StorageRoot=blocked;
        Assert.False(await f.NewDelivery().CheckHealthAsync());Assert.Equal("DEMO_EMAIL_CAPTURE_FAILED",(await f.NewDelivery().SendAsync(new("test@example.invalid","Subject","Body"))).ErrorCode);
    }

    [Fact]
    public async Task Concurrent_captures_are_distinct_and_tampering_fails_closed()
    {
        using var f=new Fixture();var results=await Task.WhenAll(Enumerable.Range(0,12).Select(i=>f.Delivery.SendAsync(new("test@example.invalid","Subject "+i,"Body "+i))));
        Assert.All(results,x=>Assert.True(x.Succeeded));var list=await f.Delivery.ListAsync();Assert.Equal(12,list.Count);Assert.Equal(12,list.Select(x=>x.Id).Distinct().Count());
        var path=Path.Combine(f.Root,list[0].Id.ToString("N")+".mail");await File.WriteAllBytesAsync(path,[1,2,3,4]);
        Assert.Null(await f.Delivery.PreviewAsync(list[0].Id));Assert.Equal(11,(await f.Delivery.ListAsync()).Count);Assert.False(await f.Delivery.CheckHealthAsync());
    }

    [Fact]
    public async Task Persisted_key_ring_reopens_capture_with_a_new_provider_and_oversized_payload_is_not_stored()
    {
        using var f=new Fixture();var keys=Path.Combine(f.Root,"keys");
        var first=new LocalDemoEmailDelivery(Microsoft.Extensions.Options.Options.Create(f.Options),DataProtectionProvider.Create(new DirectoryInfo(keys)),f.Environment,f.Clock);
        Assert.True((await first.SendAsync(new("test@example.invalid","Persisted","restart token"))).Succeeded);
        var second=new LocalDemoEmailDelivery(Microsoft.Extensions.Options.Options.Create(f.Options),DataProtectionProvider.Create(new DirectoryInfo(keys)),f.Environment,f.Clock);
        Assert.Equal("restart token",(await second.PreviewAsync((await second.ListAsync()).Single().Id))!.TextBody);
        Assert.Equal("DEMO_EMAIL_TOO_LARGE",(await first.SendAsync(new("test@example.invalid","Large",new string('\u4e00',65536)))).ErrorCode);
        Assert.Single(await first.ListAsync());
    }

    [Theory]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public async Task Inbox_pages_recheck_active_builtin_admin_before_accessing_captures(bool builtin,bool active)
    {
        using var f=new Fixture();await f.Delivery.SendAsync(new("test@example.invalid","Subject","Do not leak"));var message=(await f.Delivery.ListAsync()).Single();
        await using var db=Database();var user=User(builtin,active);db.Users.Add(user);await db.SaveChangesAsync();var principal=Principal(user);
        PageContext Context()=>new() {HttpContext=new DefaultHttpContext {User=principal}};
        var index=new SOP.Pages.DemoMail.IndexModel(db,f.Delivery,f.Delivery,new AuditService(db)) {PageContext=Context()};
        var details=new SOP.Pages.DemoMail.DetailsModel(db,f.Delivery,f.Delivery,new AuditService(db)) {PageContext=Context()};
        if(builtin&&active){Assert.IsType<PageResult>(await index.OnGetAsync(default));Assert.Single(index.Messages);Assert.IsType<PageResult>(await details.OnGetAsync(message.Id,default));Assert.Single(await db.AuditLogs.ToListAsync());}
        else {Assert.IsType<ForbidResult>(await index.OnGetAsync(default));Assert.IsType<ForbidResult>(await index.OnPostCleanupAsync(default));Assert.IsType<ForbidResult>(await details.OnGetAsync(message.Id,default));Assert.Empty(await db.AuditLogs.ToListAsync());}
    }

    [Fact]
    public async Task Preview_links_stay_on_application_and_audit_never_contains_tokens()
    {
        using var f=new Fixture();const string token="private-token";await f.Delivery.SendAsync(new("test@example.invalid","Subject","Use https://untrusted.example/Account/Register?email=test%40example.invalid&token="+token));
        var message=(await f.Delivery.ListAsync()).Single();await using var db=Database();var admin=User(true,true);db.Users.Add(admin);await db.SaveChangesAsync();
        var page=new SOP.Pages.DemoMail.DetailsModel(db,f.Delivery,f.Delivery,new AuditService(db)) {PageContext=new() {HttpContext=new DefaultHttpContext {User=Principal(admin)}}};
        Assert.IsType<PageResult>(await page.OnGetAsync(message.Id,default));Assert.StartsWith("/Account/Register?",page.ActionPath);Assert.DoesNotContain("untrusted.example",page.ActionPath);
        var audit=await db.AuditLogs.SingleAsync();Assert.Equal("DEMO_EMAIL_PREVIEW",audit.Action);Assert.DoesNotContain(token,System.Text.Json.JsonSerializer.Serialize(audit));Assert.Equal("no-referrer",page.Response.Headers["Referrer-Policy"]);
    }
    private static ApplicationDbContext Database()=>new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static ApplicationUser User(bool builtin,bool active)=>new() {UserName="email-test",Email="test@example.invalid",EmailCanonical="test@example.invalid",FullName="Test",IsBuiltinAdmin=builtin,Status=active?UserStatuses.Active:UserStatuses.Disabled};
    private static ClaimsPrincipal Principal(ApplicationUser user)=>new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,user.Id.ToString())],"Test"));
    private sealed class Fixture:IDisposable
    {
        public string Root {get;}=Path.Combine(Path.GetTempPath(),"sop-demo-mail-tests",Guid.NewGuid().ToString("N"));
        public LocalDemoEmailOptions Options {get;}
        public EphemeralDataProtectionProvider Keys {get;}=new();public TestEnvironment Environment {get;}=new();public TestClock Clock {get;}=new();
        public LocalDemoEmailDelivery Delivery {get;}
        public Fixture(){Options=new() {Enabled=true,StorageRoot=Root};Delivery=NewDelivery();}
        public LocalDemoEmailDelivery NewDelivery()=>new(Microsoft.Extensions.Options.Options.Create(Options),Keys,Environment,Clock);
        public void Dispose(){var resolved=Path.GetFullPath(Root);Assert.StartsWith(Path.Combine(Path.GetTempPath(),"sop-demo-mail-tests")+Path.DirectorySeparatorChar,resolved);if(Directory.Exists(resolved))Directory.Delete(resolved,true);}
    }
    private sealed class TestClock:TimeProvider {public DateTimeOffset Utc {get;set;}=new(2026,11,2,0,0,0,TimeSpan.Zero);public override DateTimeOffset GetUtcNow()=>Utc;}
    private sealed class TestEnvironment:IHostEnvironment
    {
        public string EnvironmentName {get;set;}="Production";public string ApplicationName {get;set;}="SOP.Tests";
        public string ContentRootPath {get;set;}=Path.Combine(Path.GetTempPath(),"sop-demo-mail-app");public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
    }
}
