using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class BusinessPartnerFieldPrivacyTests
{
    [Theory]
    [InlineData(false,false,false)]
    [InlineData(true,true,false)]
    [InlineData(true,true,true)]
    [InlineData(false,true,true)]
    public async Task List_summary_detail_and_search_respect_field_visibility_and_masking(bool table,bool form,bool unmasked)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        const string secret="private.customer@example.test";
        var partner=new BusinessPartner {Code="BP-PRIVATE",Name="Privacy customer",Email=secret,Phone="PUBLIC-PHONE"};
        db.BusinessPartners.Add(partner);await db.SaveChangesAsync();
        var rules=new Dictionary<string,FieldAccessRule>();
        foreach(var key in new[]{"code","name","partnerType","phone"})rules[key]=new(key,true,1,true,1,false,false,true);
        rules["email"]=new("email",table,1,form,1,false,true,unmasked);
        var access=new Access(new FieldAccessPolicy(rules));var checker=new Checker();
        var context=new PageContext {HttpContext=new DefaultHttpContext {User=new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier,Guid.NewGuid().ToString())],"Test"))}};
        var list=new SOP.Pages.MasterData.IndexModel(db,checker,new UiPreferenceService(db),access)
            {Type="business-partner",PageContext=context};
        await list.OnGetAsync();
        var summary=Assert.Single(list.Items).Summary;
        Assert.Equal(table&&unmasked,summary.Contains(secret));
        if(!table)Assert.Equal("PUBLIC-PHONE",summary);
        if(table&&!unmasked)Assert.Contains("***",summary);
        list.Search=secret;await list.OnGetAsync();
        Assert.Equal(table&&unmasked?1:0,list.TotalCount);
        var detail=new SOP.Pages.MasterData.OverviewModel(db,checker,new UiPreferenceService(db),access)
            {Type="business-partner",PageContext=context};
        await detail.OnGetAsync(partner.Id);
        var email=detail.Fields.SingleOrDefault(x=>x.Label=="Email");
        Assert.Equal(form,email is not null);
        if(email is not null){Assert.Equal(unmasked,email.Value.Contains(secret));if(!unmasked)Assert.Contains("***",email.Value);}
    }
    private sealed class Checker:IPermissionChecker
    {public Task<bool> HasPermissionAsync(ClaimsPrincipal p,string r,string a)=>Task.FromResult(r==PermissionResources.BusinessPartner&&a==PermissionActions.View);}
    private sealed class Access(FieldAccessPolicy policy):IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(ClaimsPrincipal p,string r,bool auditUnmasked=false,string? contextEntityId=null,CancellationToken cancellationToken=default)=>Task.FromResult(policy);
        public Task<bool> CanEditAsync(ClaimsPrincipal p,string r,string key,CancellationToken cancellationToken=default)=>Task.FromResult(policy.CanEdit(key));
    }
}
