using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Workflow;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Cancel_journal_closes_bound_workflow_tasks_and_reminders_and_blocks_late_decisions()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var journal = await SubmitJournalWorkflowAsync(db, seed, services);
        var instance = await db.WorkflowInstances.SingleAsync();
        var activeStep = instance.CurrentStepId;
        var task = new WorkTask { Number = "QA-WF-TASK", Title = "Follow up approval", WorkflowInstanceId = instance.Id,
            SourceType = TaskSourceTypes.Workflow, Resource = "GENERAL_JOURNAL", EntityId = journal.Id,
            DueAt = DateTime.UtcNow.AddHours(-1), CreatedBy = seed.User.Id };
        var completed = new WorkTask { Number = "QA-WF-DONE", Title = "Done", WorkflowInstanceId = instance.Id,
            Status = TaskStatuses.Done, CompletedAt = DateTime.UtcNow, CompletedBy = seed.User.Id, CreatedBy = seed.User.Id };
        var unrelated = new WorkTask { Number = "QA-UNRELATED", Title = "Unrelated", DueAt = DateTime.UtcNow.AddDays(10), CreatedBy = seed.User.Id };
        db.AddRange(task, completed, unrelated);
        var assignment = new TaskAssignee { TaskId = task.Id, UserId = seed.User.Id, AssignedBy = seed.User.Id };
        db.TaskAssignees.Add(assignment);
        db.Notifications.Add(new Notification { RecipientUserId = seed.User.Id, EventCode = "REMINDER", Title = "Due",
            DeduplicationKey = $"approval-reminder:{instance.Id}:1", Resource = "GENERAL_JOURNAL", EntityId = journal.Id });
        await db.SaveChangesAsync();
        var service = services.GetRequiredService<IGeneralJournalService>();
        var version = journal.Version;
        var cancelled = await service.CancelAsync(journal.Id, version, Principal(seed.User));
        Assert.True(cancelled.Succeeded, string.Join("; ", cancelled.Errors ?? []));
        Assert.Equal("Cancelled", journal.Status);
        Assert.Equal(version + 1, journal.Version);
        Assert.Equal("Cancelled", instance.Status);
        Assert.NotNull(instance.CompletedAt);
        Assert.Null(instance.CurrentStepId);
        Assert.Equal(2, instance.Version);
        Assert.Equal(TaskStatuses.Cancelled, task.Status);
        Assert.NotNull(task.CompletedAt);
        Assert.Equal(seed.User.Id, task.CompletedBy);
        Assert.NotNull(assignment.DeactivatedAt);
        Assert.Equal(TaskStatuses.Done, completed.Status);
        Assert.Equal(TaskStatuses.ToDo, unrelated.Status);
        Assert.All(await db.Notifications.Where(x => x.EventCode == "APPROVAL_REQUESTED" || x.EventCode == "REMINDER").ToListAsync(), n => Assert.NotNull(n.DismissedAt));
        Assert.Equal(1, await db.ApprovalActions.CountAsync(x => x.Action == "Assigned"));
        var cancellation = await db.ApprovalActions.SingleAsync(x => x.Action == "Cancelled");
        Assert.Equal(activeStep, cancellation.WorkflowStepId);
        Assert.Equal(seed.User.Id, cancellation.ActedBy);
        Assert.Equal("SourceDocument", cancellation.AssignmentSource);
        var late = await services.GetRequiredService<IWorkflowRuntimeService>().ActAsync(Principal(seed.User),
            new(instance.Id, "Approved", null, "late-cancelled-approval", instance.Version));
        Assert.False(late.Succeeded);
        Assert.Equal("Cancelled", journal.Status);
        var actions = await db.ApprovalActions.CountAsync();
        var auditCount = await db.AuditLogs.CountAsync();
        Assert.True((await service.CancelAsync(journal.Id, journal.Version, Principal(seed.User))).Succeeded);
        Assert.Equal(actions, await db.ApprovalActions.CountAsync());
        Assert.Equal(auditCount, await db.AuditLogs.CountAsync());
        var due = await services.GetRequiredService<IWorkflowMaintenanceService>().ProcessDueAsync(DateTime.UtcNow.AddDays(1));
        Assert.Equal(0, due.ReminderCount);
        Assert.Equal(0, due.EscalationCount);
        Assert.Equal(0, due.TaskOverdueCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stale_or_denied_cancellation_keeps_the_workflow_running(bool denied)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var journal = await SubmitJournalWorkflowAsync(db, seed, scope.ServiceProvider);
        var bridge = scope.ServiceProvider.GetRequiredService<DocumentWorkflowBridge>();
        var service = new GeneralJournalService(db, denied ? new DenyJournalCancel() : new AllowAllPermissionChecker(),
            new TransactionNumberService(db), new AuditService(db), bridge);
        var result = await service.CancelAsync(journal.Id, denied ? journal.Version : journal.Version - 1, Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Equal("PendingApproval", journal.Status);
        Assert.Equal("Running", (await db.WorkflowInstances.SingleAsync()).Status);
        Assert.False(await db.ApprovalActions.AnyAsync(x => x.Action == "Cancelled"));
    }

    [Fact]
    public async Task Inbox_cancellation_cancels_the_journal_instead_of_reopening_a_draft()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var journal = await SubmitJournalWorkflowAsync(db, seed, scope.ServiceProvider);
        var instance = await db.WorkflowInstances.SingleAsync();
        var runtime = scope.ServiceProvider.GetRequiredService<IWorkflowRuntimeService>();
        var result = await runtime.ActAsync(Principal(seed.User), new(instance.Id, "Cancelled", "No longer needed", "inbox-cancel-journal", instance.Version));
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("Cancelled", journal.Status);
        Assert.Equal("Cancelled", instance.Status);
        Assert.Single(await db.ApprovalActions.Where(x => x.Action == "Cancelled").ToListAsync());
        Assert.True((await runtime.ActAsync(Principal(seed.User), new(instance.Id, "Cancelled", "No longer needed", "inbox-cancel-journal", 1))).Succeeded);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "CANCEL" && x.Resource == "GENERAL_JOURNAL"));
    }

    [Fact]
    public async Task Repeated_cancel_reconciles_a_legacy_running_instance_without_rewriting_the_cancelled_journal()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var journal = await SubmitJournalWorkflowAsync(db, seed, scope.ServiceProvider);
        journal.Status = "Cancelled";
        journal.CancelledAt = DateTime.UtcNow.AddDays(-1);
        journal.CancelledBy = seed.User.Id;
        journal.Version++;
        await db.SaveChangesAsync();
        var version = journal.Version;
        var cancelledAt = journal.CancelledAt;
        var result = await scope.ServiceProvider.GetRequiredService<IGeneralJournalService>().CancelAsync(journal.Id, journal.Version, Principal(seed.User));
        Assert.True(result.Succeeded);
        Assert.Equal(version, journal.Version);
        Assert.Equal(cancelledAt, journal.CancelledAt);
        Assert.Equal("Cancelled", (await db.WorkflowInstances.SingleAsync()).Status);
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "WORKFLOW_CANCELLED"));
        Assert.Equal(0, await db.AuditLogs.CountAsync(x => x.Action == "CANCEL"));
    }

    [Fact]
    public async Task Journal_page_offers_the_inbox_while_approval_is_running_and_manual_approval_without_a_workflow()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var journal = await SubmitJournalWorkflowAsync(db, seed, scope.ServiceProvider);
        var context = new DefaultHttpContext { User = Principal(seed.User) };
        var page = new SOP.Pages.GeneralJournals.OverviewModel(db, new AllowAllPermissionChecker(),
            scope.ServiceProvider.GetRequiredService<IGeneralJournalService>(), new UiPreferenceService(db))
        { PageContext = new PageContext { HttpContext = context } };
        Assert.IsType<PageResult>(await page.OnGetAsync(journal.Id));
        Assert.False(page.CanApprove);
        var instance = await db.WorkflowInstances.SingleAsync();
        instance.Status = "Cancelled";
        instance.CurrentStepId = null;
        await db.SaveChangesAsync();
        Assert.IsType<PageResult>(await page.OnGetAsync(journal.Id));
        Assert.True(page.CanApprove);
    }

    private static ServiceProvider JournalWorkflowServices(ApplicationDbContext db)
    {
        var services = new ServiceCollection();
        services.AddSingleton(db);
        services.AddSingleton<IPermissionChecker, AllowAllPermissionChecker>();
        services.AddScoped<TransactionNumberService>();
        services.AddScoped<AuditService>();
        services.AddScoped<DocumentWorkflowBridge>();
        services.AddAtomicDomain<IGeneralJournalService, GeneralJournalService>();
        services.AddAtomicDomain<IWorkflowRuntimeService, WorkflowRuntimeService>();
        services.AddAtomicDomain<IWorkflowMaintenanceService, WorkflowMaintenanceService>();
        return services.BuildServiceProvider();
    }

    private static async Task<SOPMODEL.Entities.Finance.JournalEntry> SubmitJournalWorkflowAsync(ApplicationDbContext db, SeedState seed, IServiceProvider services)
    {
        var definition = new WorkflowDefinition { Code = "WF-JOURNAL-QA", Name = "Journal approval", Resource = "GENERAL_JOURNAL",
            EventCode = "SUBMIT", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var version = new WorkflowVersion { WorkflowDefinitionId = definition.Id, VersionNumber = 1, Status = "Published",
            CreatedBy = seed.User.Id, PublishedBy = seed.User.Id, PublishedAt = DateTime.UtcNow };
        db.AddRange(definition, version, new WorkflowStep { WorkflowVersionId = version.Id, Sequence = 1, Code = "APPROVE", Name = "Review",
            ApproverType = "User", ApproverReference = seed.User.Id.ToString(), DueMinutes = 1, ReminderOffsetMinutes = 1, EscalationMinutes = 2 });
        await db.SaveChangesAsync();
        var service = services.GetRequiredService<IGeneralJournalService>();
        var principal = Principal(seed.User);
        var created = await service.CreateAsync(Header(seed, "Workflow journal"), principal);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        foreach (var debit in new[] { true, false })
        {
            var line = await service.AddLineAsync(new(created.Id!.Value, debit ? seed.CashAccount.Id : seed.RevenueAccount.Id,
                null, null, null, seed.Currency.Id, debit ? 100 : 0, debit ? 0 : 100, 1, "Balanced"), principal);
            Assert.True(line.Succeeded, string.Join("; ", line.Errors ?? []));
        }
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id);
        var submitted = await service.SubmitAsync(journal.Id, journal.Version, principal);
        Assert.True(submitted.Succeeded, string.Join("; ", submitted.Errors ?? []));
        return journal;
    }

    private sealed class DenyJournalCancel : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(System.Security.Claims.ClaimsPrincipal principal, string resource, string action) => Task.FromResult(action != "CANCEL");
    }
}
