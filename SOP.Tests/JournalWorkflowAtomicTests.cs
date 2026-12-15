using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Workflow;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

[Collection("ScratchRelational")]
public sealed partial class GeneralJournalServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Journal_cancellation_audit_failure_rolls_back_document_workflow_and_assignments()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var journal = await SubmitJournalWorkflowAsync(db, seed, scope.ServiceProvider);
        var instance = await db.WorkflowInstances.SingleAsync();
        var task = new WorkTask { Number = "QA-ATOMIC-WORK", Title = "Review", WorkflowInstanceId = instance.Id, CreatedBy = seed.User.Id };
        var assignment = new TaskAssignee { TaskId = task.Id, UserId = seed.User.Id, AssignedBy = seed.User.Id };
        db.AddRange(task, assignment);
        await db.SaveChangesAsync();
        var journalVersion = journal.Version;
        var auditCount = await db.AuditLogs.CountAsync();
        await using var failDb = SspRelationalTestDatabase.OpenExisting(db, new FailJournalCancelAudit());
        await using var failingProvider = JournalWorkflowServices(failDb);
        await using var failingScope = failingProvider.CreateAsyncScope();
        await Assert.ThrowsAsync<InvalidOperationException>(() => failingScope.ServiceProvider.GetRequiredService<IGeneralJournalService>()
            .CancelAsync(journal.Id, journalVersion, Principal(seed.User)));
        db.ChangeTracker.Clear();
        Assert.Equal("PendingApproval", (await db.JournalEntries.SingleAsync(x => x.Id == journal.Id)).Status);
        Assert.Equal(journalVersion, (await db.JournalEntries.SingleAsync(x => x.Id == journal.Id)).Version);
        Assert.Equal("Running", (await db.WorkflowInstances.SingleAsync()).Status);
        Assert.Equal(1, (await db.WorkflowInstances.SingleAsync()).Version);
        Assert.Equal("ToDo", (await db.WorkTasks.SingleAsync()).Status);
        Assert.Null((await db.TaskAssignees.SingleAsync()).DeactivatedAt);
        Assert.False(await db.ApprovalActions.AnyAsync(x => x.Action == "Cancelled"));
        Assert.Equal(auditCount, await db.AuditLogs.CountAsync());
        Assert.All(await db.Notifications.Where(x => x.EventCode == "APPROVAL_REQUESTED").ToListAsync(), n => Assert.Null(n.DismissedAt));
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Competing_journal_cancel_and_inbox_approval_commit_a_consistent_document_workflow_pair()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        var seed = await SeedAsync(db);
        await using var provider = JournalWorkflowServices(db);
        await using var scope = provider.CreateAsyncScope();
        var journal = await SubmitJournalWorkflowAsync(db, seed, scope.ServiceProvider);
        var instance = await db.WorkflowInstances.SingleAsync();
        var journalVersion = journal.Version;
        var instanceVersion = instance.Version;
        await using var cancelDb = SspRelationalTestDatabase.OpenExisting(db);
        await using var approveDb = SspRelationalTestDatabase.OpenExisting(db);
        await using var cancelProvider = JournalWorkflowServices(cancelDb);
        await using var approveProvider = JournalWorkflowServices(approveDb);
        await using var cancelScope = cancelProvider.CreateAsyncScope();
        await using var approveScope = approveProvider.CreateAsyncScope();
        var cancel = cancelScope.ServiceProvider.GetRequiredService<IGeneralJournalService>()
            .CancelAsync(journal.Id, journalVersion, Principal(seed.User));
        var approve = approveScope.ServiceProvider.GetRequiredService<IWorkflowRuntimeService>()
            .ActAsync(Principal(seed.User), new(instance.Id, "Approved", null, "competing-journal-approval", instanceVersion));
        await Task.WhenAll(cancel, approve);
        Assert.True(cancel.Result.Succeeded ^ approve.Result.Succeeded);
        db.ChangeTracker.Clear();
        var finalJournal = await db.JournalEntries.SingleAsync(x => x.Id == journal.Id);
        var finalWorkflow = await db.WorkflowInstances.SingleAsync();
        Assert.Contains(finalJournal.Status, new[] { "Cancelled", "Approved" });
        Assert.Equal(finalJournal.Status, finalWorkflow.Status);
        Assert.Null(finalWorkflow.CurrentStepId);
        Assert.NotNull(finalWorkflow.CompletedAt);
        Assert.Equal(1, await db.ApprovalActions.CountAsync(x => x.Action == "Approved" || x.Action == "Cancelled"));
        Assert.Equal(journalVersion + 1, finalJournal.Version);
        Assert.Null(finalJournal.PostedAt);
    }

    private sealed class FailJournalCancelAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added &&
                    x.Entity.Resource == "GENERAL_JOURNAL" && x.Entity.Action == "CANCEL"))
                throw new InvalidOperationException("Injected cancellation audit failure.");
            return ValueTask.FromResult(result);
        }
    }
}
