using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed class WorkflowServiceTests
{
    [Fact]
    public async Task Api_client_does_not_inherit_audit_administrators_approval_override()
    {
        await using var db = CreateDatabase(); var creator = User("creator"); var approver = User("approver"); var admin = User("admin");
        admin.IsBuiltinAdmin = true; db.Users.AddRange(creator, approver, admin); await db.SaveChangesAsync();
        await CreatePublishedAsync(db, creator, approver.Id, "API audit actor");
        var runtime = RuntimeService(db); var started = await runtime.StartAsync(Principal(creator), new StartWorkflowCommand(
            PermissionResources.Quotation, Guid.NewGuid(), "SUBMIT", 1, "{}", "api-override-start"));
        var user = Principal(admin); ((ClaimsIdentity)user.Identity!).AddClaim(new Claim(SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId, Guid.NewGuid().ToString()));
        var denied = await runtime.ActAsync(user, new WorkflowActionCommand(started.InstanceId!.Value,
            WorkflowActions.Approved, null, "api-override-denied", started.Version!.Value));
        Assert.False(denied.Succeeded); Assert.Equal(WorkflowInstanceStatuses.Running, (await db.WorkflowInstances.SingleAsync()).Status);
        Assert.Empty(await db.ApprovalActions.Where(x => x.Action == WorkflowActions.Approved).ToListAsync());
    }

    [Theory]
    [InlineData(WorkflowActions.Approved)]
    [InlineData(WorkflowActions.Rejected)]
    [InlineData(WorkflowActions.RevisionRequested)]
    public async Task Administrator_can_decide_for_assigned_approver_without_impersonation(string action)
    {
        await using var db = CreateDatabase();
        var creator = User("creator"); var approver = User("assigned.approver"); var admin = User("admin");
        admin.IsBuiltinAdmin = true; db.Users.AddRange(creator, approver, admin); await db.SaveChangesAsync();
        await CreatePublishedAsync(db, creator, approver.Id, "Admin decision");
        var runtime = RuntimeService(db);
        var started = await runtime.StartAsync(Principal(creator), new StartWorkflowCommand(PermissionResources.Quotation,
            Guid.NewGuid(), "SUBMIT", 1, "{}", "admin-test-start"));
        var command = new WorkflowActionCommand(started.InstanceId!.Value, action, "Testing as admin",
            "admin-test-action", started.Version!.Value);
        Assert.False((await runtime.ActAsync(Principal(creator), command)).Succeeded);
        var result = await runtime.ActAsync(Principal(admin), command);
        Assert.True(result.Succeeded, result.Error);
        var decision = await db.ApprovalActions.SingleAsync(x => x.Action == action);
        Assert.Equal(approver.Id, decision.AssignedUserId); Assert.Equal(admin.Id, decision.ActedBy);
        Assert.Contains("on behalf of assigned.approver", decision.Comment);
        Assert.True((await runtime.ActAsync(Principal(admin), command)).Succeeded);
        Assert.Single(await db.ApprovalActions.Where(x => x.Action == action).ToListAsync());
        Assert.False((await runtime.ActAsync(Principal(approver), command)).Succeeded);
    }

    [Fact]
    public async Task Administrator_all_approvers_decision_counts_assignments_and_preserves_each_actor()
    {
        await using var db = CreateDatabase(); var creator = User("creator"); var first = User("first");
        var second = User("second"); var admin = User("admin"); admin.IsBuiltinAdmin = true;
        db.Users.AddRange(creator, first, second, admin); await db.SaveChangesAsync();
        var configuration = ConfigurationService(db);
        var definition = DefinitionCommand(first.Id, "Two approvers");
        definition = definition with { Steps = [definition.Steps.First() with {
            ApproverType = WorkflowApproverTypes.ReferenceField, ApproverReference = "approvers", DecisionMethod = WorkflowDecisionMethods.AllApprovers }] };
        var draft = await configuration.CreateAsync(Principal(creator), definition);
        var tested = await configuration.MoveToTestAsync(Principal(creator), draft.VersionId!.Value, draft.Version!.Value);
        Assert.True((await configuration.PublishAsync(Principal(creator), tested.VersionId!.Value, tested.Version!.Value)).Succeeded);
        var runtime = RuntimeService(db);
        var started = await runtime.StartAsync(Principal(creator), new StartWorkflowCommand(PermissionResources.Quotation,
            Guid.NewGuid(), "SUBMIT", 1, System.Text.Json.JsonSerializer.Serialize(new { approvers = new[] { first.Id, second.Id } }), "multi-start-admin"));
        var one = await runtime.ActAsync(Principal(admin), new WorkflowActionCommand(started.InstanceId!.Value,
            WorkflowActions.Approved, null, "multi-admin-first", started.Version!.Value));
        Assert.True(one.Succeeded, one.Error); Assert.Equal(WorkflowInstanceStatuses.Running, one.Status);
        var decidedFor = (await db.ApprovalActions.SingleAsync(x => x.Action == WorkflowActions.Approved)).AssignedUserId;
        var normal = decidedFor == first.Id ? first : second;
        Assert.False((await runtime.ActAsync(Principal(normal), new WorkflowActionCommand(started.InstanceId.Value,
            WorkflowActions.Approved, null, "multi-duplicate-normal", one.Version!.Value))).Succeeded);
        var two = await runtime.ActAsync(Principal(admin), new WorkflowActionCommand(started.InstanceId.Value,
            WorkflowActions.Approved, null, "multi-admin-second", one.Version!.Value));
        Assert.True(two.Succeeded, two.Error); Assert.Equal(WorkflowInstanceStatuses.Approved, two.Status);
        Assert.Equal(2, await db.ApprovalActions.Where(x => x.Action == WorkflowActions.Approved).Select(x => x.AssignedUserId).Distinct().CountAsync());
    }

    [Fact]
    public void Safe_condition_supports_nested_logic_without_executable_code()
    {
        const string condition = """
            {
              "all": [
                { "field": "amount", "operator": "GreaterThanOrEqual", "value": 1000 },
                {
                  "any": [
                    { "field": "branch.code", "operator": "Equals", "value": "JKT" },
                    { "field": "priority", "operator": "In", "value": ["High", "Urgent"] }
                  ]
                }
              ]
            }
            """;

        var result = SafeConditionEvaluator.Evaluate(
            condition,
            """{"amount":1500,"branch":{"code":"JKT"},"priority":"Normal"}""");

        Assert.True(result.Succeeded);
        Assert.True(result.IsMatch);
        Assert.False(SafeConditionEvaluator.Validate(
            """{"field":"amount;System.IO.File","operator":"Equals","value":1}""")
            .IsValid);
    }

    [Fact]
    public async Task Draft_test_publish_clone_and_rollback_are_versioned()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var approver = User("approver");
        db.Users.AddRange(creator, approver);
        await db.SaveChangesAsync();
        var service = ConfigurationService(db);

        var created = await service.CreateAsync(
            Principal(creator),
            DefinitionCommand(approver.Id, "Main approval"));
        Assert.True(created.Succeeded);

        var tested = await service.MoveToTestAsync(
            Principal(creator),
            created.VersionId!.Value,
            created.Version!.Value);
        Assert.True(tested.Succeeded);
        var published = await service.PublishAsync(
            Principal(creator),
            tested.VersionId!.Value,
            tested.Version!.Value);
        Assert.True(published.Succeeded);
        Assert.Equal(
            WorkflowVersionStatuses.Published,
            (await db.WorkflowVersions.SingleAsync()).Status);

        var cloned = await service.CloneDraftAsync(
            Principal(creator),
            published.VersionId!.Value);
        Assert.True(cloned.Succeeded);
        Assert.Equal(2, cloned.VersionNumber);
        Assert.Equal(
            WorkflowVersionStatuses.Draft,
            (await db.WorkflowVersions.SingleAsync(x =>
                x.Id == cloned.VersionId)).Status);
        var clonedTest = await service.MoveToTestAsync(
            Principal(creator),
            cloned.VersionId!.Value,
            cloned.Version!.Value);
        Assert.True(clonedTest.Succeeded);
        var clonedPublish = await service.PublishAsync(
            Principal(creator),
            clonedTest.VersionId!.Value,
            clonedTest.Version!.Value);
        Assert.True(clonedPublish.Succeeded);

        var rollback = await service.RollbackAsync(
            Principal(creator),
            published.VersionId.Value);
        Assert.True(rollback.Succeeded);
        Assert.Equal(3, rollback.VersionNumber);
        Assert.Equal(
            published.VersionId,
            (await db.WorkflowVersions.SingleAsync(x =>
                x.Id == rollback.VersionId)).RollbackSourceVersionId);
        Assert.Equal(
            WorkflowVersionStatuses.Retired,
            (await db.WorkflowVersions.SingleAsync(x =>
                x.Id == published.VersionId)).Status);
    }

    [Fact]
    public async Task Published_workflow_and_approval_actions_are_immutable()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var approver = User("approver");
        db.Users.AddRange(creator, approver);
        await db.SaveChangesAsync();
        var published = await CreatePublishedAsync(
            db, creator, approver.Id, "Immutable workflow");

        var version = await db.WorkflowVersions.SingleAsync(
            x => x.Id == published.VersionId);
        version.MatchConditionJson =
            """{"field":"amount","operator":"Equals","value":1}""";
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        db.Entry(version).State = EntityState.Unchanged;

        var instance = new WorkflowInstance
        {
            WorkflowVersionId = version.Id,
            Resource = PermissionResources.Quotation,
            EntityId = Guid.NewGuid(),
            EventCode = "SUBMIT",
            StartIdempotencyKey = "immutable-start",
            StartedBy = creator.Id
        };
        var step = await db.WorkflowSteps.SingleAsync(
            x => x.WorkflowVersionId == version.Id);
        var action = new ApprovalAction
        {
            WorkflowInstanceId = instance.Id,
            WorkflowStepId = step.Id,
            AssignedUserId = approver.Id,
            AssignmentSource = $"User:{approver.Id}",
            IdempotencyKey = "immutable-action"
        };
        db.WorkflowInstances.Add(instance);
        db.ApprovalActions.Add(action);
        await db.SaveChangesAsync();
        action.Comment = "mutation";

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Runtime_snapshots_approver_and_approval_is_idempotent()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var approver = User("approver");
        db.Users.AddRange(creator, approver);
        await db.SaveChangesAsync();
        await CreatePublishedAsync(
            db, creator, approver.Id, "Runtime workflow");
        var runtime = RuntimeService(db);
        var entityId = Guid.NewGuid();

        var started = await runtime.StartAsync(
            Principal(creator),
            new StartWorkflowCommand(
                PermissionResources.Quotation,
                entityId,
                "SUBMIT",
                1,
                """{"amount":2500}""",
                "start-runtime-0001"));
        Assert.True(started.Succeeded);
        Assert.Equal(WorkflowInstanceStatuses.Running, started.Status);
        Assert.Single(await db.ApprovalActions.Where(x =>
            x.Action == WorkflowActions.Assigned).ToListAsync());

        var acted = await runtime.ActAsync(
            Principal(approver),
            new WorkflowActionCommand(
                started.InstanceId!.Value,
                WorkflowActions.Approved,
                "Approved",
                "approve-runtime-0001",
                started.Version!.Value));
        Assert.True(acted.Succeeded);
        Assert.Equal(WorkflowInstanceStatuses.Approved, acted.Status);

        var repeated = await runtime.ActAsync(
            Principal(approver),
            new WorkflowActionCommand(
                started.InstanceId.Value,
                WorkflowActions.Approved,
                "Approved",
                "approve-runtime-0001",
                started.Version.Value));
        Assert.True(repeated.Succeeded);
        Assert.Equal(
            1,
            await db.ApprovalActions.CountAsync(x =>
                x.Action == WorkflowActions.Approved));
    }

    [Fact]
    public async Task Ambiguous_match_blocks_submit_and_creates_admin_task()
    {
        await using var db = CreateDatabase();
        var administrator = User("administrator");
        administrator.IsBuiltinAdmin = true;
        var approver = User("approver");
        db.Users.AddRange(administrator, approver);
        await db.SaveChangesAsync();
        await CreatePublishedAsync(
            db, administrator, approver.Id, "First workflow");
        await CreatePublishedAsync(
            db, administrator, approver.Id, "Second workflow");

        var result = await RuntimeService(db).StartAsync(
            Principal(administrator),
            new StartWorkflowCommand(
                PermissionResources.Quotation,
                Guid.NewGuid(),
                "SUBMIT",
                1,
                "{}",
                "ambiguous-start-0001"));

        Assert.False(result.Succeeded);
        Assert.Contains("Lebih dari satu", result.Error);
        Assert.Single(db.WorkTasks);
        Assert.Single(db.TaskAssignees);
        Assert.Contains(db.Notifications, x => x.EventCode == "SYSTEM_ERROR");
    }

    [Fact]
    public async Task Missing_dynamic_approver_fails_without_skipping_step()
    {
        await using var db = CreateDatabase();
        var administrator = User("administrator");
        administrator.IsBuiltinAdmin = true;
        db.Users.Add(administrator);
        await db.SaveChangesAsync();
        var service = ConfigurationService(db);
        var command = new CreateWorkflowDefinitionCommand(
            "Reference approval",
            PermissionResources.Quotation,
            "SUBMIT",
            null,
            "{}",
            null,
            null,
            false,
            [
                new CreateWorkflowStepCommand(
                    "Reference approver",
                    "{}",
                    WorkflowApproverTypes.ReferenceField,
                    "approverUserId",
                    WorkflowDecisionMethods.AnyOne,
                    null,
                    null,
                    60,
                    null,
                    null,
                    null,
                    false)
            ]);
        var created = await service.CreateAsync(
            Principal(administrator), command);
        var tested = await service.MoveToTestAsync(
            Principal(administrator),
            created.VersionId!.Value,
            created.Version!.Value);
        await service.PublishAsync(
            Principal(administrator),
            tested.VersionId!.Value,
            tested.Version!.Value);

        var started = await RuntimeService(db).StartAsync(
            Principal(administrator),
            new StartWorkflowCommand(
                PermissionResources.Quotation,
                Guid.NewGuid(),
                "SUBMIT",
                1,
                $$"""{"approverUserId":"{{Guid.NewGuid()}}"}""",
                "missing-approver-0001"));

        Assert.False(started.Succeeded);
        Assert.Equal(WorkflowInstanceStatuses.Failed, started.Status);
        Assert.Single(db.WorkTasks);
    }

    [Fact]
    public async Task Draft_can_be_updated_but_stale_version_is_rejected()
    {
        await using var db = CreateDatabase();
        var creator = User("creator");
        var approver = User("approver");
        db.Users.AddRange(creator, approver);
        await db.SaveChangesAsync();
        var service = ConfigurationService(db);
        var created = await service.CreateAsync(
            Principal(creator),
            DefinitionCommand(approver.Id, "Original"));

        var updatedCommand = DefinitionCommand(
            approver.Id,
            "Updated workflow");
        var updated = await service.UpdateDraftAsync(
            Principal(creator),
            created.VersionId!.Value,
            created.Version!.Value,
            updatedCommand);

        Assert.True(updated.Succeeded, updated.Error);
        Assert.Equal(
            "Updated workflow",
            (await db.WorkflowDefinitions.SingleAsync()).Name);
        Assert.Single(await db.WorkflowSteps.ToListAsync());
        Assert.Equal(2, updated.Version);

        var stale = await service.UpdateDraftAsync(
            Principal(creator),
            created.VersionId.Value,
            created.Version.Value,
            updatedCommand);
        Assert.False(stale.Succeeded);
        Assert.StartsWith("VERSION_CONFLICT:", stale.Error);
    }

    [Fact]
    public async Task Maintenance_creates_deduplicated_reminder_and_escalation()
    {
        await using var db = CreateDatabase();
        var administrator = User("administrator");
        administrator.IsBuiltinAdmin = true;
        var approver = User("approver");
        db.Users.AddRange(administrator, approver);
        await db.SaveChangesAsync();
        await CreatePublishedAsync(
            db,
            administrator,
            approver.Id,
            "Reminder workflow");
        var started = await RuntimeService(db).StartAsync(
            Principal(administrator),
            new StartWorkflowCommand(
                PermissionResources.Quotation,
                Guid.NewGuid(),
                "SUBMIT",
                1,
                """{"amount":2500}""",
                "maintenance-start-0001"));
        Assert.True(started.Succeeded, started.Error);

        var service = new WorkflowMaintenanceService(db);
        var future = DateTime.UtcNow.AddMinutes(300);
        var first = await service.ProcessDueAsync(future);
        var second = await service.ProcessDueAsync(future);

        Assert.Equal(1, first.ReminderCount);
        Assert.Equal(1, first.EscalationCount);
        Assert.Equal(0, second.ReminderCount);
        Assert.Equal(0, second.EscalationCount);
        Assert.Contains(
            db.ApprovalActions,
            x => x.Action == WorkflowActions.Escalated);
        Assert.Contains(
            db.Notifications,
            x => x.EventCode == "REMINDER");
        Assert.Contains(
            db.Notifications,
            x => x.EventCode == "APPROVAL_ESCALATED");
    }

    private static async Task<WorkflowCommandResult> CreatePublishedAsync(
        ApplicationDbContext db,
        ApplicationUser creator,
        Guid approverId,
        string name)
    {
        var service = ConfigurationService(db);
        var created = await service.CreateAsync(
            Principal(creator),
            DefinitionCommand(approverId, name));
        Assert.True(created.Succeeded, created.Error);
        var tested = await service.MoveToTestAsync(
            Principal(creator),
            created.VersionId!.Value,
            created.Version!.Value);
        Assert.True(tested.Succeeded, tested.Error);
        var published = await service.PublishAsync(
            Principal(creator),
            tested.VersionId!.Value,
            tested.Version!.Value);
        Assert.True(published.Succeeded, published.Error);
        return published;
    }

    private static CreateWorkflowDefinitionCommand DefinitionCommand(
        Guid approverId,
        string name) => new(
        name,
        PermissionResources.Quotation,
        "SUBMIT",
        null,
        "{}",
        null,
        null,
        false,
        [
            new CreateWorkflowStepCommand(
                "Manager approval",
                "{}",
                WorkflowApproverTypes.User,
                approverId.ToString(),
                WorkflowDecisionMethods.AnyOne,
                null,
                null,
                120,
                0,
                null,
                240,
                false)
        ]);

    private static WorkflowConfigurationService ConfigurationService(
        ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new MasterCodeService(db));

    private static WorkflowRuntimeService RuntimeService(
        ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        NormalizedUserName = name.ToUpperInvariant(),
        Email = $"{name}@example.test",
        NormalizedEmail = $"{name}@example.test".ToUpperInvariant(),
        EmailCanonical = $"{name}@example.test",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }
}
