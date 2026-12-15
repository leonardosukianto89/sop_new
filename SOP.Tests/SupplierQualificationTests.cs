using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed class SupplierQualificationTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_purchase_order_commands_reject_blocked_and_suspended_suppliers_without_posting()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try{await PurchasingServiceTests.VerifyQualificationGuardAsync(db);}finally{await db.Database.EnsureDeletedAsync();}
    }
    [Fact]
    public async Task Qualification_uses_real_workflow_and_preserves_revisions_blocking_and_idempotent_history()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await VerifyLifecycleAsync(db);
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_qualification_approval_revision_and_eligibility_use_durable_history()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyLifecycleAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Native_competing_review_creates_preserve_one_current_revision_and_idempotent_requests()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var admin=SupplierQualificationTestSupport.Person("qualification.concurrent",true);
            var supplier=new BusinessPartner { Code="QUAL-CONCURRENT",Name="Concurrent QA supplier",PartnerType="Supplier" };
            db.AddRange(admin,supplier);await db.SaveChangesAsync();
            await using var provider=SupplierQualificationTestSupport.Services(db);using var scope=provider.CreateScope();var user=SupplierQualificationTestSupport.Principal(admin);
            var prepared=await scope.ServiceProvider.GetRequiredService<SupplierQualificationDemoPreparation>().PrepareAsync(user);Assert.True(prepared.Succeeded,string.Join("; ",prepared.Errors??[]));
            var today=await BusinessDateClock.CompanyTodayAsync(db);
            async Task<SupplierQualificationResult> Create(string key,long expected)
            {
                await using var connection=SspRelationalTestDatabase.OpenExisting(db);
                await using var services=SupplierQualificationTestSupport.Services(connection);using var request=services.CreateScope();
                return await request.ServiceProvider.GetRequiredService<ISupplierQualificationService>().CreateReviewAsync(new(supplier.Id,today,today.AddYears(1),expected,key),user);
            }
            var repeated=await Task.WhenAll(Create("same-request",0),Create("same-request",0));
            Assert.All(repeated,x=>Assert.True(x.Succeeded,string.Join("; ",x.Errors??[])));Assert.Equal(repeated[0].Id,repeated[1].Id);
            Assert.Equal(1,await db.SupplierQualificationReviews.CountAsync());Assert.Equal(1,await db.SupplierQualificationDecisions.CountAsync());
            var review=await db.SupplierQualificationReviews.SingleAsync();
            var cancelled=await scope.ServiceProvider.GetRequiredService<ISupplierQualificationService>().CancelReviewAsync(new(review.Id,review.Version,"Cancelled","End first QA revision","cancel-first"),user);
            Assert.True(cancelled.Succeeded,string.Join("; ",cancelled.Errors??[]));
            var version=(await db.SupplierQualifications.SingleAsync()).Version;
            var competing=await Task.WhenAll(Create("different-a",version),Create("different-b",version));
            Assert.Single(competing.Where(x=>x.Succeeded));Assert.Single(competing.Where(x=>!x.Succeeded));
            Assert.Equal(2,await db.SupplierQualificationReviews.CountAsync());
            var current=await db.SupplierQualifications.AsNoTracking().SingleAsync();Assert.Equal(2,current.LastRevisionNumber);
            Assert.Equal(1,await db.SupplierQualificationReviews.CountAsync(x=>x.Status=="Draft"&&x.Id==current.CurrentReviewId));
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [Fact]
    public void Required_criteria_cannot_be_removed_renamed_duplicated_or_passed_without_evidence()
    {
        var criteria=SupplierQualificationRules.InitialCriteria();
        Assert.NotNull(SupplierQualificationRules.SubmissionError(System.Text.Json.JsonSerializer.Serialize(criteria)));
        Assert.Throws<InvalidOperationException>(()=>SupplierQualificationRules.Criteria(criteria.Select(x=>x with { Required=false }).ToArray()));
        Assert.Throws<InvalidOperationException>(()=>SupplierQualificationRules.Criteria([criteria[0],criteria[0],criteria[2]]));
        Assert.Throws<InvalidOperationException>(()=>SupplierQualificationRules.Criteria(criteria.Select(x=>x with { Name="Renamed" }).ToArray()));
        Assert.Throws<InvalidOperationException>(()=>SupplierQualificationRules.Dates(new(2026,11,3),new(2026,11,2)));
    }

    private static async Task VerifyLifecycleAsync(ApplicationDbContext db)
    {
        var admin=SupplierQualificationTestSupport.Person("qualification.admin",true);
        var buyer=SupplierQualificationTestSupport.Person("qualification.buyer");var approver=SupplierQualificationTestSupport.Person("qualification.approver");
        var role=new ApplicationRole { Id=Guid.NewGuid(),Code="QUAL-BUYER",Name="Qualification buyer",NormalizedName="QUALIFICATION BUYER" };
        var approvalRole=new ApplicationRole { Id=Guid.NewGuid(),Code="QUAL-APPROVER",Name="Qualification approver",NormalizedName="QUALIFICATION APPROVER" };
        buyer.PrimaryRoleId=role.Id;approver.PrimaryRoleId=approvalRole.Id;
        var currency=new Currency { Code="QUAL-IDR",CurrencyCode="IDR",Name="Rupiah",Symbol="Rp" };
        var company=new Company { Code="QUAL-COMP",LegalName="Qualification demo",DisplayName="Qualification demo",BaseCurrencyId=currency.Id,Timezone="Asia/Jakarta" };
        var branch=new Branch { Code="QUAL-BR",Name="Qualification branch",CompanyId=company.Id };
        var supplier=new BusinessPartner { Code="QUAL-SUP",Name="QA supplier",PartnerType="Supplier",BranchId=branch.Id };
        var baseline=new BusinessPartner { Code="BP0002",Name="Default demo supplier",PartnerType="Supplier",BranchId=branch.Id };
        db.AddRange(admin,buyer,approver,role,approvalRole,currency,company,branch,supplier,baseline);
        foreach(var person in new[]{buyer,approver})
        {
            db.UserRoles.Add(new(){UserId=person.Id,RoleId=person.PrimaryRoleId!.Value});
            foreach(var dimension in new[]{"BRANCH","WAREHOUSE","DEPARTMENT","OWNERSHIP"})
                db.UserRoleScopePolicies.Add(new(){UserId=person.Id,RoleId=person.PrimaryRoleId.Value,DimensionType=dimension,ScopeMode="ALL"});
        }
        foreach(var action in new[]{"VIEW","CREATE","EDIT","SUBMIT","CANCEL"})db.RolePermissions.Add(new(){RoleId=role.Id,Resource="PURCHASING",Action=action,IsAllowed=true});
        foreach(var action in new[]{"VIEW","APPROVE","REJECT","REQUEST_REVISION","CANCEL"})db.RolePermissions.Add(new(){RoleId=approvalRole.Id,Resource="PURCHASING",Action=action,IsAllowed=true});
        foreach(var r in new[]{role,approvalRole})
            foreach(var resource in new[]{"BUSINESS_PARTNER","BRANCH"})db.RolePermissions.Add(new(){RoleId=r.Id,Resource=resource,Action="VIEW",IsAllowed=true});
        await db.SaveChangesAsync();
        await using var services=SupplierQualificationTestSupport.Services(db);using var scope=services.CreateScope();var sp=scope.ServiceProvider;
        var adminUser=SupplierQualificationTestSupport.Principal(admin);var buyerUser=SupplierQualificationTestSupport.Principal(buyer);var approverUser=SupplierQualificationTestSupport.Principal(approver);
        var preparation=sp.GetRequiredService<SupplierQualificationDemoPreparation>();
        Assert.False((await preparation.PrepareAsync(buyerUser)).Succeeded);
        var prepared=await preparation.PrepareAsync(adminUser);Assert.True(prepared.Succeeded,string.Join("; ",prepared.Errors??[]));Assert.Equal("1",prepared.Number);
        Assert.True((await new SupplierEligibilityService(db).CheckAsync(baseline.Id)).Eligible);
        var decisionCount=await db.SupplierQualificationDecisions.CountAsync();
        Assert.Equal("0",(await preparation.PrepareAsync(adminUser)).Number);Assert.Equal(decisionCount,await db.SupplierQualificationDecisions.CountAsync());
        Assert.False((await new SupplierEligibilityService(db).CheckAsync(supplier.Id)).Eligible);

        // Reconfigure through draft/test/publish; the operational approver has no EDIT grant.
        var config=sp.GetRequiredService<IWorkflowConfigurationService>();var published=await db.WorkflowVersions.SingleAsync(x=>x.Status=="Published");
        var cloned=await config.CloneDraftAsync(adminUser,published.Id);Assert.True(cloned.Succeeded,cloned.Error);
        var command=new CreateWorkflowDefinitionCommand("Demo supplier qualification approval","SUPPLIER_QUALIFICATION","SUBMIT",null,"{}",null,null,false,
            [new("Procurement approver","{}","User",approver.Id.ToString(),"AnyOne",null,null,null,null,null,null,false),
             new("Final procurement review","{}","User",approver.Id.ToString(),"AnyOne",null,null,null,null,null,null,false)]);
        var updated=await config.UpdateDraftAsync(adminUser,cloned.VersionId!.Value,cloned.Version!.Value,command);Assert.True(updated.Succeeded,updated.Error);
        var tested=await config.MoveToTestAsync(adminUser,updated.VersionId!.Value,updated.Version!.Value);Assert.True(tested.Succeeded,tested.Error);
        Assert.True((await config.PublishAsync(adminUser,tested.VersionId!.Value,tested.Version!.Value)).Succeeded);
        db.RolePermissions.RemoveRange(await db.RolePermissions.Where(x=>x.Resource=="BRANCH"&&(x.RoleId==role.Id||x.RoleId==approvalRole.Id)).ToListAsync());
        await db.SaveChangesAsync();
        var service=sp.GetRequiredService<ISupplierQualificationService>();var today=await BusinessDateClock.CompanyTodayAsync(db);
        async Task<SupplierQualificationReview> Start(string key)
        {
            await db.ConfigureRecordScopeAsync(buyerUser);
            var state=await db.SupplierQualifications.SingleOrDefaultAsync(x=>x.SupplierId==supplier.Id);
            var result=await service.CreateReviewAsync(new(supplier.Id,today.AddDays(-30),today.AddDays(30),state?.Version??0,key+":create"),buyerUser);
            Assert.True(result.Succeeded,string.Join("; ",result.Errors??[]));return await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==result.Id);
        }
        async Task Submit(SupplierQualificationReview review,string key)
        {
            await db.ConfigureRecordScopeAsync(buyerUser);
            review=await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==review.Id);
            var criteria=SupplierQualificationRules.InitialCriteria().Select(x=>x with {Result="Pass",Evidence="QA evidence "+x.Code}).ToArray();
            var saved=await service.UpdateReviewAsync(new(review.Id,review.Version,review.ValidFrom,review.ValidTo,criteria,"QA assessment",key+":save"),buyerUser);
            Assert.True(saved.Succeeded,string.Join("; ",saved.Errors??[]));
            var submitted=await service.SubmitAsync(new(review.Id,review.Version,key+":submit"),buyerUser);Assert.True(submitted.Succeeded,string.Join("; ",submitted.Errors??[]));
        }
        async Task Decide(SupplierQualificationReview review,string action,string key)
        {
            await db.ConfigureRecordScopeAsync(approverUser);
            review=await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==review.Id);
            var workflow=await db.WorkflowInstances.SingleAsync(x=>x.EntityId==review.Id&&x.Status=="Running");
            var workflowVersion=workflow.Version;
            var result=await service.DecideAsync(new(review.Id,review.Version,action,"QA procurement decision",key,workflowVersion),approverUser);
            Assert.True(result.Succeeded,string.Join("; ",result.Errors??[]));
            if(action=="Approved")
            {
                Assert.Equal("PendingApproval",review.Status);
                var stale=await service.DecideAsync(new(review.Id,review.Version,action,"QA procurement decision",key+":stale",workflowVersion),approverUser);
                Assert.False(stale.Succeeded);Assert.Contains(stale.Errors??[],x=>x.Contains("VERSION_CONFLICT"));
                workflow=await db.WorkflowInstances.SingleAsync(x=>x.EntityId==review.Id&&x.Status=="Running");
                review=await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==review.Id);
                result=await service.DecideAsync(new(review.Id,review.Version,action,"QA procurement decision",key+":final",workflow.Version),approverUser);
                Assert.True(result.Succeeded,string.Join("; ",result.Errors??[]));
            }
        }
        var first=await Start("first");var createdVersion=first.Version;
        Assert.False((await service.SubmitAsync(new(first.Id,first.Version,"incomplete"),buyerUser)).Succeeded);
        await Submit(first,"first");Assert.Equal("PendingApproval",(await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==first.Id)).Status);
        Assert.False((await service.DecideAsync(new(first.Id,first.Version,"Approved",null,"buyer-approve"),buyerUser)).Succeeded);
        await db.ConfigureRecordScopeAsync(approverUser);
        Assert.False(await sp.GetRequiredService<IPermissionChecker>().HasPermissionAsync(approverUser,"SUPPLIER_QUALIFICATION","EDIT"));
        var expected=(await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==first.Id)).Version;
        var firstWorkflowVersion=(await db.WorkflowInstances.SingleAsync(x=>x.EntityId==first.Id&&x.Status=="Running")).Version;
        await Decide(first,"Approved","first:approve");Assert.Equal("Approved",(await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==first.Id)).Status);
        Assert.True((await service.DecideAsync(new(first.Id,expected,"Approved","QA procurement decision","first:approve",firstWorkflowVersion),approverUser)).Succeeded);
        Assert.False((await service.DecideAsync(new(first.Id,expected,"Approved","Changed reason","first:approve",firstWorkflowVersion),approverUser)).Succeeded);
        await db.ConfigureRecordScopeAsync(buyerUser);
        Assert.False((await service.UpdateReviewAsync(new(first.Id,createdVersion,first.ValidFrom,first.ValidTo,SupplierQualificationRules.InitialCriteria(),null,"stale-save"),buyerUser)).Succeeded);
        var eligibility=new SupplierEligibilityService(db);Assert.True((await eligibility.CheckAsync(supplier.Id)).Eligible);
        Assert.Equal("Expired",(await eligibility.CheckAsync(supplier.Id,today.AddDays(31))).Status);
        Assert.Equal("NotYetValid",(await eligibility.CheckAsync(supplier.Id,today.AddDays(-31))).Status);
        var foreign=SupplierQualificationTestSupport.Person("qualification.foreign");foreign.PrimaryRoleId=role.Id;
        var otherBranch=new Branch{Code="QUAL-OTHER",Name="Other branch",CompanyId=company.Id};db.AddRange(foreign,otherBranch);db.UserRoles.Add(new(){UserId=foreign.Id,RoleId=role.Id});
        var foreignBranchPolicy=new UserRoleScopePolicy{UserId=foreign.Id,RoleId=role.Id,DimensionType="BRANCH",ScopeMode="SELECTED"};db.UserRoleScopePolicies.Add(foreignBranchPolicy);db.UserRoleScopeValues.Add(new(){ScopePolicyId=foreignBranchPolicy.Id,ScopeId=otherBranch.Id});
        foreach(var dimension in new[]{"WAREHOUSE","DEPARTMENT","OWNERSHIP"})db.UserRoleScopePolicies.Add(new(){UserId=foreign.Id,RoleId=role.Id,DimensionType=dimension,ScopeMode="ALL"});
        await db.SaveChangesAsync();var foreignUser=SupplierQualificationTestSupport.Principal(foreign);await db.ConfigureRecordScopeAsync(foreignUser);
        Assert.Equal("Unavailable",(await eligibility.CheckAsync(supplier.Id)).Status);
        Assert.False((await service.CreateReviewAsync(new(supplier.Id,today,today.AddDays(30),0,"foreign:create"),foreignUser)).Succeeded);
        await db.ConfigureRecordScopeAsync(buyerUser);
        supplier=await db.BusinessPartners.SingleAsync(x=>x.Id==supplier.Id);
        supplier.IsBlacklisted=true;supplier.BlacklistReason="QA hold";await db.SaveChangesAsync();Assert.Equal("Blocked",(await eligibility.CheckAsync(supplier.Id)).Status);
        supplier.IsBlacklisted=false;supplier.BlacklistReason=null;await db.SaveChangesAsync();Assert.True((await eligibility.CheckAsync(supplier.Id)).Eligible);
        var stateAfterApproval=await db.SupplierQualifications.SingleAsync(x=>x.SupplierId==supplier.Id);
        var suspended=await service.SuspendAsync(new(supplier.Id,stateAfterApproval.Version,"QA suspension","suspend"),buyerUser);Assert.True(suspended.Succeeded,string.Join("; ",suspended.Errors??[]));
        Assert.Equal("Suspended",(await eligibility.CheckAsync(supplier.Id)).Status);
        var second=await Start("second");Assert.Equal(first.Id,second.PreviousReviewId);await Submit(second,"second");await Decide(second,"Rejected","second:reject");
        var third=await Start("third");await Submit(third,"third");await Decide(third,"RevisionRequested","third:revision");
        var fourth=await Start("fourth");await Submit(fourth,"fourth");await db.ConfigureRecordScopeAsync(buyerUser);
        var fourthSnapshot=await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==fourth.Id);
        var cancel=await service.CancelReviewAsync(new(fourth.Id,fourthSnapshot.Version,"Cancelled","QA cancellation","fourth:cancel"),buyerUser);Assert.True(cancel.Succeeded,string.Join("; ",cancel.Errors??[]));
        Assert.Equal("Cancelled",(await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==fourth.Id)).Status);
        var fifth=await Start("fifth");await Submit(fifth,"fifth");await Decide(fifth,"Approved","fifth:approve");
        Assert.True((await eligibility.CheckAsync(supplier.Id)).Eligible);Assert.Equal(5,await db.SupplierQualificationReviews.CountAsync(x=>x.SupplierId==supplier.Id));
        Assert.Equal(first.Id,(await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==second.Id)).PreviousReviewId);
        Assert.Equal(4,await db.SupplierQualificationDecisions.CountAsync(x=>x.SupplierId==supplier.Id&&x.Action=="APPROVE"));
        Assert.Empty(await db.JournalEntries.IgnoreQueryFilters().ToListAsync());Assert.Empty(await db.StockLedgerEntries.IgnoreQueryFilters().ToListAsync());
        // A masked reviewer cannot edit or decide, even with forged commands.
        var evidence=await db.FieldDefinitions.SingleAsync(x=>x.Resource=="SUPPLIER_QUALIFICATION"&&x.FieldKey=="criteria");
        var access=await db.RoleFieldAccesses.SingleAsync(x=>x.RoleId==role.Id&&x.FieldDefinitionId==evidence.Id);access.CanViewUnmasked=false;await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(buyerUser);
        var denied=await service.CreateReviewAsync(new(supplier.Id,today,today.AddDays(20),stateAfterApproval.Version,"masked:create"),buyerUser);Assert.False(denied.Succeeded);
        var history=await db.SupplierQualificationDecisions.FirstAsync(x=>x.SupplierId==supplier.Id);history.Comment="tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
    }
}

internal static class SupplierQualificationTestSupport
{
    public static ApplicationUser Person(string name,bool admin=false)=>new(){UserName=name,NormalizedUserName=name.ToUpperInvariant(),Email=name+"@example.test",EmailCanonical=name+"@example.test",FullName=name,IsBuiltinAdmin=admin,Status="Active"};
    public static ClaimsPrincipal Principal(ApplicationUser user)=>new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user.Id.ToString()),new Claim(ClaimTypes.Name,user.UserName!)],"Test"));
    public static ServiceProvider Services(ApplicationDbContext db,IPermissionChecker? permissionOverride=null)
    {
        var services=new ServiceCollection();services.AddSingleton(db);services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["SupplierQualification:DemoPreparationEnabled"]="true"}).Build());
        if(permissionOverride is null)services.AddScoped<IPermissionChecker,PermissionChecker>();else services.AddSingleton(permissionOverride);
        services.AddScoped<AuditService>();services.AddScoped<MasterCodeService>();services.AddScoped<TransactionNumberService>();
        services.AddScoped<DocumentWorkflowBridge>();services.AddScoped<IWorkflowConfigurationService,WorkflowConfigurationService>();
        services.AddAtomicDomain<ISupplierQualificationService,SupplierQualificationService>();services.AddAtomicDomain<IWorkflowRuntimeService,WorkflowRuntimeService>();services.AddScoped<SupplierQualificationDemoPreparation>();
        return services.BuildServiceProvider();
    }
    public static async Task PrepareDefaultAsync(ApplicationDbContext db)
    {
        var admin=await db.Users.FirstOrDefaultAsync(x=>x.IsBuiltinAdmin&&!x.IsDeleted&&x.Status=="Active");
        if(admin is null){admin=Person("qualification.fixture.admin",true);db.Users.Add(admin);await db.SaveChangesAsync();}
        // Existing purchasing unit fixtures use their own permission stub and no HTTP request scope.
        // Keep that test boundary while creating real qualification and workflow history.
        await using var provider=Services(db,new PurchasingFixturePermissions());using var scope=provider.CreateScope();
        var result=await scope.ServiceProvider.GetRequiredService<SupplierQualificationDemoPreparation>().PrepareAsync(Principal(admin));
        Assert.True(result.Succeeded,string.Join("; ",result.Errors??[]));
    }
    private sealed class PurchasingFixturePermissions:IPermissionChecker
    { public Task<bool> HasPermissionAsync(ClaimsPrincipal user,string resource,string action)=>Task.FromResult(true); }
}
