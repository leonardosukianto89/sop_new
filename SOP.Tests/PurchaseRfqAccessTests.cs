using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class PurchaseRfqFallbackTests
{
    [Fact]
    public async Task Api_client_cannot_borrow_builtin_audit_actor_for_unconfigured_commercial_fields()
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var admin=SupplierQualificationTestSupport.Person("rfq.api-audit-admin",true);db.Users.Add(admin);await db.SaveChangesAsync();
        var user=SupplierQualificationTestSupport.Principal(admin);var permissions=new GrantedPermissions();
        Assert.True(await PurchaseRfqAccess.CanAsync(db,permissions,user,"VIEW"));
        var identity=new System.Security.Claims.ClaimsIdentity(user.Claims,"test-api");
        identity.AddClaim(new(SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId,Guid.NewGuid().ToString()));
        Assert.False(await PurchaseRfqAccess.CanAsync(db,permissions,new(identity),"VIEW"));
    }
    private sealed class GrantedPermissions : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(System.Security.Claims.ClaimsPrincipal user,string resource,string action)=>Task.FromResult(true);
    }
}

public sealed partial class PurchasingServiceTests
{
    [Fact]
    public async Task Rfq_commercial_readonly_and_masking_are_enforced_by_the_domain()
    {
        await using var db=CreateDatabase();
        await VerifyRfqLifecycleAsync(db,async (sp,context,rfq,admin,sources)=>
        {
            var role=new ApplicationRole {Id=Guid.NewGuid(),Code="RFQ-READER",Name="RFQ reader",NormalizedName="RFQ READER"};
            var reader=SupplierQualificationTestSupport.Person("rfq.reader");reader.PrimaryRoleId=role.Id;
            context.AddRange(role,reader);
            context.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid>{UserId=reader.Id,RoleId=role.Id});
            foreach(var dimension in new[]{"BRANCH","WAREHOUSE","DEPARTMENT","OWNERSHIP"})
                context.UserRoleScopePolicies.Add(new(){UserId=reader.Id,RoleId=role.Id,DimensionType=dimension,ScopeMode="ALL"});
            foreach(var resource in new[]{PermissionResources.Purchasing,PermissionResources.PurchaseRfq})
                foreach(var action in new[]{"VIEW","CREATE","EDIT","SUBMIT","APPROVE","EXPORT"}) context.RolePermissions.Add(new(){RoleId=role.Id,Resource=resource,Action=action,IsAllowed=true});
            foreach(var key in new[]{"lines","bids","selectionReason"})
            {
                var field=await context.FieldDefinitions.SingleOrDefaultAsync(x=>x.Resource==PermissionResources.PurchaseRfq&&x.FieldKey==key);
                if(field is null){field=new FieldDefinition{Resource=PermissionResources.PurchaseRfq,FieldKey=key,Name=key,IsSensitive=true};context.FieldDefinitions.Add(field);}
                context.RoleFieldAccesses.Add(new(){RoleId=role.Id,FieldDefinitionId=field.Id,TableVisible=true,FormVisible=true,IsReadOnly=true,CanViewUnmasked=false});
            }
            await context.SaveChangesAsync();var user=SupplierQualificationTestSupport.Principal(reader);var rfqs=sp.GetRequiredService<IPurchaseRfqService>();
            Assert.False(await PurchaseRfqAccess.CanAsync(context,new PermissionChecker(context),user,"VIEW"));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>rfqs.CompareAsync(rfq.Id,user));
            var denied=await rfqs.CreateOrderAsync(new(rfq.Id,rfq.Version,await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(context),
                (await SOPDB.Services.BusinessDateClock.CompanyTodayAsync(context)).AddDays(7),[new(sources[0].Id,1,sources[0].Version)],"masked-order"),user);
            Assert.False(denied.Succeeded);Assert.Empty(await context.PurchaseOrders.ToListAsync());
            foreach(var field in await context.RoleFieldAccesses.Where(x=>x.RoleId==role.Id).ToListAsync())field.CanViewUnmasked=true;
            await context.SaveChangesAsync();Assert.True(await PurchaseRfqAccess.CanAsync(context,new PermissionChecker(context),user,"VIEW"));
            Assert.False(await PurchaseRfqAccess.CanAsync(context,new PermissionChecker(context),user,"EDIT",editing:true));
            var comparison=await rfqs.CompareAsync(rfq.Id,user);Assert.Equal(2,comparison.Bids.Count);
            var mutation=await rfqs.RecordBidAsync(new(rfq.Id,Guid.NewGuid(),"FORGED",Guid.NewGuid(),comparison.ComparedOn,comparison.ComparedOn.AddDays(1),null,0,0,[],[],null,rfq.Version,"readonly-response"),user);
            Assert.False(mutation.Succeeded);Assert.Equal(2,await context.SupplierBids.CountAsync());
        });
    }
}
