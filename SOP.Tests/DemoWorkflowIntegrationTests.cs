using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Sales;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Sales;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed class DemoWorkflowIntegrationTests
{
    [Fact]
    public async Task Administrator_cannot_advance_an_intermediate_step_for_a_stale_source()
    {
        await using var fixture = await Fixture.CreateAsync(2);
        var admin = new ApplicationUser { UserName = "admin", FullName = "Admin", Status = UserStatuses.Active, IsBuiltinAdmin = true };
        fixture.Db.Users.Add(admin); await fixture.Db.SaveChangesAsync();
        Assert.True((await fixture.Services.GetRequiredService<IQuotationService>().SubmitAsync(
            new(fixture.Document.Id, fixture.Document.Version), fixture.User)).Succeeded);
        var instance = await fixture.Db.WorkflowInstances.SingleAsync();
        fixture.Document.Version++; await fixture.Db.SaveChangesAsync();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString())], "Test"));
        var result = await fixture.Services.GetRequiredService<IWorkflowRuntimeService>().ActAsync(user,
            new(instance.Id, WorkflowActions.Approved, null, "admin-stale-source", instance.Version));
        Assert.False(result.Succeeded); Assert.Contains("Source document changed", result.Error);
        Assert.Equal(1, instance.Version); Assert.Equal(WorkflowInstanceStatuses.Running, instance.Status);
        Assert.Equal(1, await fixture.Db.ApprovalActions.CountAsync());
    }

    [Fact]
    public async Task Submit_creates_inbox_assignment_and_final_approval_updates_source_once()
    {
        await using var fixture = await Fixture.CreateAsync(2);
        var service = fixture.Services.GetRequiredService<IQuotationService>();
        var submitted = await service.SubmitAsync(new(fixture.Document.Id, fixture.Document.Version), fixture.User);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        Assert.Equal("PendingApproval", fixture.Document.Status);
        var instance = await fixture.Db.WorkflowInstances.SingleAsync();
        Assert.Equal(1, await fixture.Db.ApprovalActions.CountAsync(x => x.Action == "Assigned"));
        var bypass = await service.ApproveAsync(new(fixture.Document.Id, fixture.Document.Version), fixture.User);
        Assert.False(bypass.Succeeded);
        Assert.Contains("Approval Inbox", string.Join("; ", bypass.Errors ?? []));

        var runtime = fixture.Services.GetRequiredService<IWorkflowRuntimeService>();
        var wrongActor = await runtime.ActAsync(fixture.User,
            new(instance.Id, "Approved", null, "wrong-actor-key", instance.Version));
        Assert.False(wrongActor.Succeeded);
        var first = await runtime.ActAsync(fixture.Manager,
            new(instance.Id, "Approved", null, "first-approval-key", instance.Version));
        Assert.True(first.Succeeded, first.Error);
        Assert.Equal("Running", instance.Status);
        Assert.Equal("PendingApproval", fixture.Document.Status);
        Assert.Equal(2, await fixture.Db.ApprovalActions.CountAsync(x => x.Action == "Assigned"));

        var secondStep = instance.CurrentStepId;
        var returned = await runtime.ActAsync(fixture.Manager,
            new(instance.Id, WorkflowActions.Returned, "Review first step again", "return-step-key", instance.Version));
        Assert.True(returned.Succeeded, returned.Error);
        Assert.Equal(WorkflowInstanceStatuses.Running, instance.Status);
        Assert.NotNull(instance.CurrentStepId);
        Assert.NotEqual(secondStep, instance.CurrentStepId);
        Assert.Equal("PendingApproval", fixture.Document.Status);
        Assert.Contains(await fixture.Db.ApprovalActions.ToListAsync(),
            action => action.Action == WorkflowActions.Returned && action.WorkflowStepId == secondStep);
        var inbox = new SOP.Pages.Workflow.InboxModel(
            fixture.Db, fixture.Services.GetRequiredService<IPermissionChecker>(), runtime,
            new UiPreferenceService(fixture.Db))
        {
            PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = fixture.Manager } }
        };
        Assert.IsType<PageResult>(await inbox.OnGetAsync(instance.Id));
        Assert.Single(inbox.Items);

        var reapplied = await runtime.ActAsync(fixture.Manager,
            new(instance.Id, WorkflowActions.Approved, null, "reapprove-first-step", instance.Version));
        Assert.True(reapplied.Succeeded, reapplied.Error);
        Assert.Equal(secondStep, instance.CurrentStepId);

        var final = await runtime.ActAsync(fixture.Manager,
            new(instance.Id, "Approved", null, "final-approval-key", instance.Version));
        Assert.True(final.Succeeded, final.Error);
        Assert.Equal("Approved", fixture.Document.Status);
        Assert.Equal("Approved", instance.Status);
        Assert.IsType<PageResult>(await inbox.OnGetAsync(instance.Id));
        Assert.Empty(inbox.Items);
        var documentVersion = fixture.Document.Version;
        var repeated = await runtime.ActAsync(fixture.Manager,
            new(instance.Id, "Approved", null, "final-approval-key", 1));
        Assert.True(repeated.Succeeded, repeated.Error);
        Assert.Equal(documentVersion, fixture.Document.Version);
        Assert.Equal(1, await fixture.Db.AuditLogs.CountAsync(x => x.Resource == "QUOTATION" && x.Action == "APPROVE"));
    }

    [Theory]
    [InlineData("RevisionRequested")]
    [InlineData("Rejected")]
    public async Task Revision_or_rejection_returns_editable_draft_and_new_submit_gets_new_revision(string action)
    {
        await using var fixture = await Fixture.CreateAsync(1);
        var service = fixture.Services.GetRequiredService<IQuotationService>();
        Assert.True((await service.SubmitAsync(new(fixture.Document.Id, fixture.Document.Version), fixture.User)).Succeeded);
        var instance = await fixture.Db.WorkflowInstances.SingleAsync();
        var runtime = fixture.Services.GetRequiredService<IWorkflowRuntimeService>();
        var revision = await runtime.ActAsync(fixture.Manager, new(instance.Id, action, "Correct the quantity", "revision-request-key", instance.Version));
        Assert.True(revision.Succeeded, revision.Error);
        Assert.Equal("Draft", fixture.Document.Status);
        Assert.Equal(2, fixture.Document.RevisionNumber);
        Assert.True((await service.SubmitAsync(new(fixture.Document.Id, fixture.Document.Version), fixture.User)).Succeeded);
        Assert.Equal(2, await fixture.Db.WorkflowInstances.CountAsync());
        Assert.Equal(2, await fixture.Db.WorkflowInstances.MaxAsync(x => x.DocumentRevisionNo));
    }

    [Fact]
    public async Task Unconfigured_source_keeps_existing_approval_behavior()
    {
        await using var fixture = await Fixture.CreateAsync(0);
        var result = await fixture.Services.GetRequiredService<IQuotationService>()
            .SubmitAsync(new(fixture.Document.Id, fixture.Document.Version), fixture.User);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal("Approved", fixture.Document.Status);
        Assert.Empty(await fixture.Db.WorkflowInstances.ToListAsync());
    }

    private sealed class Fixture(ServiceProvider provider, IServiceScope scope, ApplicationDbContext db,
        Quotation document, ClaimsPrincipal user, ClaimsPrincipal manager) : IAsyncDisposable
    {
        public IServiceProvider Services => scope.ServiceProvider;
        public ApplicationDbContext Db => db;
        public Quotation Document => document;
        public ClaimsPrincipal User => user;
        public ClaimsPrincipal Manager => manager;
        public static async Task<Fixture> CreateAsync(int steps)
        {
            var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
            var author = Person("author"); var manager = Person("manager");
            var document = new Quotation { Number = "QT-DEMO", OpportunityId = Guid.NewGuid(), CustomerId = Guid.NewGuid(), CurrencyId = Guid.NewGuid(),
                CreatedBy = author.Id, QuotationDate = DateTime.UtcNow.Date, ValidUntil = DateTime.UtcNow.Date.AddDays(30) };
            db.Users.AddRange(author, manager);
            db.Quotations.Add(document);
            db.QuotationLines.Add(new QuotationLine { QuotationId = document.Id, ProductId = Guid.NewGuid(), LineNumber = 1,
                Quantity = 1, BaseUnitPrice = 100m, UnitPrice = 100m, LineTotal = 100m, Description = "Sample" });
            if (steps > 0)
            {
                var definition = new WorkflowDefinition { Code = "WF-DEMO", Name = "Quote approval", Resource = "QUOTATION", EventCode = "SUBMIT", CreatedBy = author.Id, UpdatedBy = author.Id };
                var version = new WorkflowVersion { WorkflowDefinitionId = definition.Id, VersionNumber = 1, Status = "Published", CreatedBy = author.Id,
                    PublishedBy = author.Id, PublishedAt = DateTime.UtcNow, MatchConditionJson = "{}" };
                db.WorkflowDefinitions.Add(definition); db.WorkflowVersions.Add(version);
                for (var i = 1; i <= steps; i++) db.WorkflowSteps.Add(new WorkflowStep { WorkflowVersionId = version.Id, Sequence = i,
                    Code = "STEP" + i, Name = "Manager " + i, ApproverType = "User", ApproverReference = manager.Id.ToString(), DecisionMethod = "AnyOne", ConditionJson = "{}" });
            }
            await db.SaveChangesAsync();
            var services = new ServiceCollection();
            services.AddSingleton(db); services.AddSingleton<IPermissionChecker, AllowAll>();
            services.AddScoped<TransactionNumberService>(); services.AddScoped<AuditService>(); services.AddScoped<DocumentWorkflowBridge>();
            services.AddAtomicDomain<IQuotationService, QuotationService>(); services.AddAtomicDomain<IWorkflowRuntimeService, WorkflowRuntimeService>();
            var provider = services.BuildServiceProvider();
            return new Fixture(provider, provider.CreateScope(), db, document, Principal(author), Principal(manager));
        }
        private static ApplicationUser Person(string name) => new() { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = name + "@example.test",
            EmailCanonical = name + "@example.test", FullName = name, Status = "Active" };
        private static ClaimsPrincipal Principal(ApplicationUser person) => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, person.Id.ToString()), new Claim(ClaimTypes.Name, person.UserName!)], "Test"));
        public async ValueTask DisposeAsync() { scope.Dispose(); await provider.DisposeAsync(); }
    }
    private sealed class AllowAll : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) => Task.FromResult(true);
    }
}
