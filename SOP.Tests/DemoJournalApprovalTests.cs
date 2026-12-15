using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Workflow;
using SOPDB.Seeding;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Demo_journal_approval_versions_only_the_untouched_default_and_never_broadens_user_scope(bool editedScope)
    {
        await using var db=CreateDatabase();var seed=await BudgetSeedAsync(db);
        var old=new ApplicationUser {Id=Guid.NewGuid(),UserName="legacy.approver",NormalizedUserName="LEGACY.APPROVER",FullName="Legacy approver",Status=UserStatuses.Active};
        var role=new ApplicationRole {Id=Guid.NewGuid(),Code="LEGACY-GJ",Name="LEGACY-GJ",NormalizedName="LEGACY-GJ"};
        db.AddRange(old,role);db.UserRoles.Add(new IdentityUserRole<Guid> {UserId=old.Id,RoleId=role.Id});
        db.RolePermissions.Add(new RolePermission {RoleId=role.Id,Resource="GENERAL_JOURNAL",Action="APPROVE",IsAllowed=true});
        foreach(var dimension in ScopeDimensions.All)db.UserRoleScopePolicies.Add(new UserRoleScopePolicy {UserId=old.Id,RoleId=role.Id,DimensionType=dimension,ScopeMode=ScopeModes.None,
            Version=editedScope&&dimension==ScopeDimensions.Ownership?2:1});
        var definition=new WorkflowDefinition {Code="WF-DEMO-GENERAL_JOURNAL",Name="Journal approval",Resource="GENERAL_JOURNAL",EventCode="SUBMIT",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var version=new WorkflowVersion {WorkflowDefinitionId=definition.Id,VersionNumber=1,Status="Published",MatchConditionJson="{}",CreatedBy=seed.User.Id,PublishedBy=seed.User.Id,PublishedAt=DateTime.UtcNow};
        var step=new WorkflowStep {WorkflowVersionId=version.Id,Sequence=1,Code="APPROVAL",Name="Manager approval",ConditionJson="{}",ApproverType="User",ApproverReference=old.Id.ToString(),DecisionMethod="AnyOne"};
        db.AddRange(definition,version,step,new SystemSetting {Module="Setup",SettingKey="setup.mode",Label="Demo",Value="Demo"});await db.SaveChangesAsync();
        await DemoJournalApprovalSeedData.EnsureAsync(db);await DemoJournalApprovalSeedData.EnsureAsync(db);
        Assert.All(await db.UserRoleScopePolicies.ToArrayAsync(),p=>Assert.Equal(ScopeModes.None,p.ScopeMode));
        Assert.Equal(old.Id.ToString(),step.ApproverReference);
        Assert.Equal(editedScope?1:2,await db.WorkflowVersions.CountAsync());
        Assert.Equal(editedScope?"Published":"Retired",version.Status);
        Assert.Equal(editedScope?0:1,await db.AuditLogs.CountAsync(x=>x.Action=="DEMO_JOURNAL_APPROVAL"));
        if(!editedScope)Assert.Equal(seed.User.Id.ToString(),(await db.WorkflowSteps.SingleAsync(x=>x.WorkflowVersionId!=version.Id)).ApproverReference);
        Assert.Empty(await db.JournalEntries.ToArrayAsync());
    }

    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Journal_approval_with_an_inaccessible_source_returns_a_failure_and_rolls_back_the_entire_decision()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await SeedAsync(db);await using var provider=JournalWorkflowServices(db);await using var scope=provider.CreateAsyncScope();
            var journal=await SubmitJournalWorkflowAsync(db,seed,scope.ServiceProvider);var instance=await db.WorkflowInstances.SingleAsync();
            var journalId=journal.Id;var instanceId=instance.Id;var journalVersion=journal.Version;var auditCount=await db.AuditLogs.CountAsync();
            await db.ConfigureRecordScopeAsync(Principal(seed.User));Assert.Empty(await db.JournalEntries.ToArrayAsync());
            var result=await scope.ServiceProvider.GetRequiredService<IWorkflowRuntimeService>().ActAsync(Principal(seed.User),new(instanceId,"Approved","Source scope must be enforced","scope-denied-approval",instance.Version));
            Assert.False(result.Succeeded);Assert.Contains("scope",result.Error!,StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Running",(await db.WorkflowInstances.AsNoTracking().SingleAsync()).Status);
            var original=await db.JournalEntries.IgnoreQueryFilters().AsNoTracking().SingleAsync(x=>x.Id==journalId);
            Assert.Equal("PendingApproval",original.Status);Assert.Equal(journalVersion,original.Version);
            Assert.False(await db.ApprovalActions.AnyAsync(x=>x.Action=="Approved"));Assert.Equal(auditCount,await db.AuditLogs.CountAsync());
        }
        finally {await db.Database.EnsureDeletedAsync();}
    }
}
