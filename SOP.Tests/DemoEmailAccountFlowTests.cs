using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Communication;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class DemoEmailAccountFlowTests
{
    [Fact]
    public async Task Anonymous_recovery_stays_neutral_and_separates_local_delivery_from_token_validation()
    {
        var services=new ServiceCollection();services.AddLogging();services.AddDbContext<ApplicationDbContext>(x=>x.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider=services.BuildServiceProvider();await using var scope=provider.CreateAsyncScope();
        var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var manager=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var active=new ApplicationUser {UserName="mail.active",Email="active@example.invalid",EmailCanonical="active@example.invalid",FullName="Active",Status=UserStatuses.Active};
        var disabled=new ApplicationUser {UserName="mail.disabled",Email="disabled@example.invalid",EmailCanonical="disabled@example.invalid",FullName="Disabled",Status=UserStatuses.Disabled};
        var admin=new ApplicationUser {UserName="mail.admin",Email="admin@example.invalid",EmailCanonical="admin@example.invalid",FullName="Admin",Status=UserStatuses.Active,IsBuiltinAdmin=true};
        foreach(var user in new[]{active,disabled,admin})Assert.True((await manager.CreateAsync(user)).Succeeded);
        var tokens=new AccountTokenService(db);var mail=new CapturingDelivery();
        async Task<SOP.Pages.Account.ForgotPasswordModel> Request(string email)
        {
            var page=new SOP.Pages.Account.ForgotPasswordModel(manager,tokens,mail,new AuditService(db))
                {PageContext=new() {HttpContext=new DefaultHttpContext()},Url=new TestUrl(),Input=new() {Email=email}};
            page.Request.Scheme="https";Assert.IsType<PageResult>(await page.OnPostAsync());Assert.True(page.IsSubmitted);Assert.Null(page.DevelopmentLink);return page;
        }
        foreach(var address in new[]{"unknown@example.invalid",disabled.Email!,admin.Email!})await Request(address);
        Assert.Empty(mail.Messages);Assert.Empty(await db.PasswordResetTokens.ToListAsync());
        await Request(active.Email!);Assert.Single(mail.Messages);Assert.Single(await db.PasswordResetTokens.ToListAsync());
        Assert.Equal("RESET_EMAIL_CAPTURED",(await db.AuditLogs.SingleAsync()).Action);Assert.DoesNotContain("unlogged-test-token",System.Text.Json.JsonSerializer.Serialize(await db.AuditLogs.ToListAsync()));
        var first=(await db.PasswordResetTokens.SingleAsync()).Id;mail.Fail=true;await Request(active.Email!);
        Assert.NotNull((await db.PasswordResetTokens.SingleAsync(x=>x.Id==first)).UsedAt);
        Assert.Contains(await db.AuditLogs.ToListAsync(),x=>x.Action=="RESET_EMAIL_FAILED"&&x.Summary.Contains("DEMO_EMAIL_CAPTURE_FAILED"));
        mail.Fail=false;await Request(active.Email!);Assert.Equal(2,mail.Messages.Count);
        var invitation=await tokens.CreateAsync(active.Id,TokenPurposes.SetPassword,TimeSpan.FromDays(2));
        Assert.NotNull(await tokens.ValidateAsync(active.Id,invitation,TokenPurposes.SetPassword));
        var replacement=await tokens.CreateAsync(active.Id,TokenPurposes.SetPassword,TimeSpan.FromDays(2));Assert.Null(await tokens.ValidateAsync(active.Id,invitation,TokenPurposes.SetPassword));
        var valid=await tokens.ValidateAsync(active.Id,replacement,TokenPurposes.SetPassword);Assert.NotNull(valid);await tokens.MarkUsedAsync(valid);Assert.Null(await tokens.ValidateAsync(active.Id,replacement,TokenPurposes.SetPassword));
        var expired=await tokens.CreateAsync(active.Id,TokenPurposes.ResetPassword,TimeSpan.FromSeconds(-1));Assert.Null(await tokens.ValidateAsync(active.Id,expired,TokenPurposes.ResetPassword));
    }
    private sealed class CapturingDelivery:IEmailDelivery
    {
        public bool IsConfigured=>true;public string Channel=>"local-demo";public bool Fail {get;set;}public List<EmailMessage> Messages {get;}=[];
        public Task<EmailDeliveryResult> SendAsync(EmailMessage message,CancellationToken cancellationToken=default){if(!Fail)Messages.Add(message);return Task.FromResult(new EmailDeliveryResult(!Fail,Fail?"DEMO_EMAIL_CAPTURE_FAILED":null,Channel));}
        public Task<bool> CheckHealthAsync(CancellationToken cancellationToken=default)=>Task.FromResult(!Fail);
    }
    private sealed class TestUrl:IUrlHelper
    {
        public ActionContext ActionContext {get;}=new() {HttpContext=new DefaultHttpContext(),RouteData=new(),ActionDescriptor=new()};
        public string? Action(UrlActionContext context)=>"https://demo.example/Account/ResetPassword?token=unlogged-test-token";
        public string? RouteUrl(UrlRouteContext context)=>"https://demo.example/Account/ResetPassword?token=unlogged-test-token";
        public string? Link(string? routeName,object? values)=>null;public string? Content(string? path)=>path;public bool IsLocalUrl(string? url)=>url?.StartsWith('/')==true;
    }
}
