using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Sales;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Workflow;
using SOPMODEL.Entities;

namespace SOPDB.Workflow;

/// <summary>Connects operational documents to the configurable approval inbox.</summary>
public sealed class DocumentWorkflowBridge(ApplicationDbContext db, IServiceProvider services)
{
    public bool ApplyingDecision { get; private set; }
    private const string EventCode = "SUBMIT";

    public Task<bool> HasConfigurationAsync(string resource, CancellationToken token) =>
        (from definition in db.WorkflowDefinitions join version in db.WorkflowVersions on definition.Id equals version.WorkflowDefinitionId
         where definition.IsActive && definition.Resource == resource && definition.EventCode == EventCode &&
             version.Status == WorkflowVersionStatuses.Published
         select definition.Id).AnyAsync(token);

    public async Task<string?> StartAsync(string resource, Guid id, string kind, long version, string number,
        decimal amount, Guid? owner, ClaimsPrincipal user, CancellationToken token)
    {
        if (!await HasConfigurationAsync(resource, token)) return null;
        var previous = await db.WorkflowInstances.Where(x => x.Resource == resource && x.EntityId == id && x.EventCode == EventCode)
            .OrderByDescending(x => x.DocumentRevisionNo).FirstOrDefaultAsync(token);
        if (previous?.Status == WorkflowInstanceStatuses.Running) return "An approval is already running for this document.";
        var withholdingAmount = kind == "payment" ? await db.Payments.Where(x => x.Id == id).Select(x => x.WithholdingAmount).SingleAsync(token) : 0m;
        var context = JsonSerializer.Serialize(new { documentBinding = true, documentKind = kind, documentVersion = version,
            documentNumber = number, documentOwnerUserId = owner, amount, withholdingAmount });
        var revision = (previous?.DocumentRevisionNo ?? 0) + 1;
        var result = await services.GetRequiredService<IWorkflowRuntimeService>().StartAsync(user,
            new StartWorkflowCommand(resource, id, EventCode, revision, context, $"document:{id:N}:{revision}"), token);
        return result.Succeeded ? null : result.Error ?? "Cannot start document approval.";
    }

    public async Task<bool> RequiresInboxAsync(string resource, Guid id, CancellationToken token) => !ApplyingDecision &&
        await db.WorkflowInstances.AnyAsync(x => x.Resource == resource && x.EntityId == id && x.EventCode == EventCode &&
            x.StartIdempotencyKey.StartsWith("document:") && x.Status == WorkflowInstanceStatuses.Running, token);

    public async Task<string?> ValidateDecisionSourceAsync(WorkflowInstance instance, string action, CancellationToken token)
    {
        if (!instance.StartIdempotencyKey.StartsWith("document:", StringComparison.Ordinal)) return null;
        using var context = JsonDocument.Parse(instance.ContextSnapshotJson);
        if (!context.RootElement.TryGetProperty("documentKind", out var kind) ||
            !context.RootElement.TryGetProperty("documentVersion", out var version)) return "Workflow document binding is missing.";
        using var scope = new RecordCommandScope(db, instance.Resource, action);
        var source = await LoadDocumentAsync(kind.GetString(), instance.EntityId, token);
        if (source is null) return "Source document is missing or outside your access scope.";
        var entry = db.Entry(source);
        return (string?)entry.Property("Status").CurrentValue == "PendingApproval" &&
            (long)entry.Property("Version").CurrentValue! == version.GetInt64()
            ? null : "Source document changed after submission. Request revision and submit it again.";
    }

    private async Task<object?> LoadDocumentAsync(string? kind, Guid id, CancellationToken token) => kind switch
    {
        "quotation" => await db.Quotations.SingleOrDefaultAsync(x => x.Id == id, token),
        "sales-order" => await db.SalesOrders.SingleOrDefaultAsync(x => x.Id == id, token),
        "payment" => await db.Payments.SingleOrDefaultAsync(x => x.Id == id, token),
        "journal" => await db.JournalEntries.SingleOrDefaultAsync(x => x.Id == id, token),
        "purchase-request" => await db.PurchaseRequests.SingleOrDefaultAsync(x => x.Id == id, token),
        "supplier-qualification" => await db.SupplierQualificationReviews.SingleOrDefaultAsync(x => x.Id == id, token),
        "purchase-rfq" => await db.PurchaseRfqs.SingleOrDefaultAsync(x => x.Id == id, token),
        _ => null
    };

    // Called only after the source domain command has checked permission, scope,
    // version and cancellability. Its caller owns the atomic command transaction.
    public async Task CancelForDocumentAsync(string resource, Guid id, ClaimsPrincipal user, CancellationToken token)
    {
        if (ApplyingDecision) return;
        var actor = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var instances = await db.WorkflowInstances.Where(x => x.Resource == resource && x.EntityId == id &&
            x.EventCode == EventCode && x.StartIdempotencyKey.StartsWith("document:") &&
            x.Status == WorkflowInstanceStatuses.Running).ToListAsync(token);
        foreach (var instance in instances)
        {
            var now = DateTime.UtcNow;
            var stepId = instance.CurrentStepId ?? await db.ApprovalActions.Where(x => x.WorkflowInstanceId == instance.Id)
                .OrderByDescending(x => x.ActedAt).Select(x => x.WorkflowStepId).FirstAsync(token);
            var before = new { instance.Id, instance.Status, instance.CurrentStepId, instance.CompletedAt, instance.Version };
            instance.Status = WorkflowInstanceStatuses.Cancelled;
            instance.CurrentStepId = null;
            instance.CompletedAt = now;
            instance.Version++;
            db.ApprovalActions.Add(new ApprovalAction
            {
                WorkflowInstanceId = instance.Id, WorkflowStepId = stepId, CycleNumber = instance.CycleNumber,
                AssignedUserId = actor, AssignmentSource = "SourceDocument", Action = WorkflowActions.Cancelled,
                Comment = "Source document cancelled.", ActedBy = actor, ActedAt = now,
                IdempotencyKey = $"source-cancel:{instance.Id:N}"
            });
            await CloseCancelledWorkAsync(instance, actor, now, token);
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = actor, ActorName = user.Identity?.Name ?? actor.ToString(),
                Action = "WORKFLOW_CANCELLED", Resource = resource, EntityId = id.ToString(),
                Summary = $"Cancelled approval {instance.Id} with its source document.",
                BeforeJson = JsonSerializer.Serialize(before),
                AfterJson = JsonSerializer.Serialize(new { instance.Id, instance.Status, instance.CurrentStepId, instance.CompletedAt, instance.Version })
            });
        }
    }

    public async Task CloseCancelledWorkAsync(WorkflowInstance instance, Guid actor, DateTime now, CancellationToken token)
    {
        var tasks = await db.WorkTasks.Where(x => x.WorkflowInstanceId == instance.Id &&
            x.Status != TaskStatuses.Done && x.Status != TaskStatuses.Cancelled).ToListAsync(token);
        foreach (var task in tasks)
        {
            task.Status = TaskStatuses.Cancelled;
            task.CompletedAt = now;
            task.CompletedBy = actor;
            task.Version++;
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = actor, ActorName = actor.ToString(), Resource = PermissionResources.Task,
                EntityId = task.Id.ToString(), Action = "CANCEL",
                Summary = $"Cancelled task {task.Number} with workflow {instance.Id}."
            });
        }
        var taskIds = await db.WorkTasks.Where(x => x.WorkflowInstanceId == instance.Id && x.Status != TaskStatuses.Done)
            .Select(x => x.Id).ToListAsync(token);
        foreach (var assignment in await db.TaskAssignees.Where(x => taskIds.Contains(x.TaskId) && x.DeactivatedAt == null).ToListAsync(token))
            assignment.DeactivatedAt = now;
        var assignmentPrefix = $"approval-assigned:{instance.Id}:";
        var reminderPrefix = $"approval-reminder:{instance.Id}:";
        var escalationPrefix = $"approval-escalation:{instance.Id}:";
        foreach (var notification in await db.Notifications.Where(x => x.DismissedAt == null &&
            (x.DeduplicationKey.StartsWith(assignmentPrefix) || x.DeduplicationKey.StartsWith(reminderPrefix) ||
             x.DeduplicationKey.StartsWith(escalationPrefix) || x.TaskId.HasValue && taskIds.Contains(x.TaskId.Value)))
            .ToListAsync(token)) notification.DismissedAt = now;
    }

    public async Task<string?> ApplyAsync(WorkflowInstance instance, ClaimsPrincipal user, string? comment, CancellationToken token)
    {
        if (!instance.StartIdempotencyKey.StartsWith("document:", StringComparison.Ordinal)) return null;
        using var context = JsonDocument.Parse(instance.ContextSnapshotJson);
        var root = context.RootElement;
        if (!root.TryGetProperty("documentBinding", out var binding) || binding.ValueKind != JsonValueKind.True)
            return "Workflow document binding is missing.";
        var kind = root.GetProperty("documentKind").GetString();
        var expectedVersion = root.GetProperty("documentVersion").GetInt64();
        var action = instance.Status == WorkflowInstanceStatuses.Approved ? PermissionActions.Approve :
            instance.Status == WorkflowInstanceStatuses.RevisionRequested ? PermissionActions.RequestRevision :
            instance.Status == WorkflowInstanceStatuses.Cancelled ? PermissionActions.Cancel : PermissionActions.Reject;
        using var commandScope = new RecordCommandScope(db, instance.Resource, action);
        var document = await LoadDocumentAsync(kind, instance.EntityId, token);
        if (document is null) return "Source document is missing or outside your access scope.";
        var entry = db.Entry(document);
        if ((string?)entry.Property("Status").CurrentValue != "PendingApproval" ||
            (long)entry.Property("Version").CurrentValue! != expectedVersion)
            return "Source document changed after submission. Request revision and submit it again.";

        ApplyingDecision = true;
        try
        {
            if (kind == "purchase-rfq")
                return await services.GetRequiredService<SOPDB.Purchasing.PurchaseRfqService>()
                    .ApplyWorkflowDecisionAsync(instance, user, comment, token);
            if (kind == "supplier-qualification")
                return await services.GetRequiredService<SOPDB.Purchasing.SupplierQualificationService>()
                    .ApplyWorkflowDecisionAsync(instance, user, comment, token);
            if (instance.Status == WorkflowInstanceStatuses.Cancelled && kind == "journal")
            {
                var cancelled = await services.GetRequiredService<IGeneralJournalService>()
                    .CancelAsync(instance.EntityId, expectedVersion, user, token);
                return cancelled.Succeeded ? null : string.Join("; ", cancelled.Errors ?? ["Document cancellation failed."]);
            }
            if (instance.Status == WorkflowInstanceStatuses.Approved)
            {
                // Use the existing domain command so reservation, credit and balance checks
                // cannot be skipped by approving from the inbox.
                object? outcome = kind switch
                {
                    "quotation" => await services.GetRequiredService<IQuotationService>().ApproveAsync(new ApproveQuotationCommand(instance.EntityId, expectedVersion), user, token),
                    "sales-order" => await services.GetRequiredService<ISalesOrderService>().ApproveAsync(new ApproveSalesOrderCommand(instance.EntityId, expectedVersion), user, token),
                    "payment" => await services.GetRequiredService<IPaymentService>().ApproveAsync(instance.EntityId, expectedVersion, user, token),
                    "journal" => await services.GetRequiredService<IGeneralJournalService>().ApproveAsync(instance.EntityId, expectedVersion, user, token),
                    "purchase-request" => await services.GetRequiredService<IPurchasingService>().ApprovePurchaseRequestAsync(instance.EntityId, expectedVersion, user, token),
                    _ => null
                };
                if (outcome?.GetType().GetProperty("Succeeded")?.GetValue(outcome) is not true)
                    return string.Join("; ", outcome?.GetType().GetProperty("Errors")?.GetValue(outcome) as IEnumerable<string> ?? ["Document approval failed."]);
            }
            else if (instance.Status is WorkflowInstanceStatuses.Rejected or WorkflowInstanceStatuses.RevisionRequested or WorkflowInstanceStatuses.Cancelled)
            {
                // A rejected document returns to its editable draft, retaining the decision
                // and its reason in the append-only workflow history.
                entry.Property("Status").CurrentValue = "Draft";
                entry.Property("Version").CurrentValue = expectedVersion + 1;
                if (entry.Metadata.FindProperty("UpdatedAt") is not null) entry.Property("UpdatedAt").CurrentValue = DateTime.UtcNow;
                if (entry.Metadata.FindProperty("UpdatedBy") is not null) entry.Property("UpdatedBy").CurrentValue = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
                if (kind == "quotation") entry.Property("RevisionNumber").CurrentValue = (int)entry.Property("RevisionNumber").CurrentValue! + 1;
            }
            return null;
        }
        finally { ApplyingDecision = false; }
    }
}
