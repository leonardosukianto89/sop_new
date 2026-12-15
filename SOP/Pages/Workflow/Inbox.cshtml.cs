using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.Workflow;

[Authorize]
public sealed class InboxModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IWorkflowRuntimeService workflowService,
    UiPreferenceService preferences) : PageModel
{
    public int PageSize { get; private set; }
    public IReadOnlyList<PendingApproval> Items { get; private set; } = [];
    public IReadOnlyList<HistoryRow> History { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(Guid? instanceId)
    {
        var userId = UserId();
        if (!userId.HasValue) return Challenge();
        var administrator = await SOPDB.Workflow.WorkflowActorAccess.IsAdministratorAsync(db, User);
        PageSize = await preferences.GetListPageSizeAsync();

        var rows = await (
            from assignment in db.ApprovalActions.AsNoTracking()
            join instance in db.WorkflowInstances.AsNoTracking()
                on assignment.WorkflowInstanceId equals instance.Id
            join step in db.WorkflowSteps.AsNoTracking()
                on assignment.WorkflowStepId equals step.Id
            join assignedUser in db.Users.AsNoTracking()
                on assignment.AssignedUserId equals assignedUser.Id
            join version in db.WorkflowVersions.AsNoTracking()
                on instance.WorkflowVersionId equals version.Id
            join definition in db.WorkflowDefinitions.AsNoTracking()
                on version.WorkflowDefinitionId equals definition.Id
            join position in db.Positions.AsNoTracking()
                on assignment.AssignedPositionId equals position.Id into positions
            from position in positions.DefaultIfEmpty()
            where (assignment.AssignedUserId == userId || administrator) &&
                  assignment.Action == WorkflowActions.Assigned &&
                  instance.Status == WorkflowInstanceStatuses.Running &&
                  instance.CurrentStepId == assignment.WorkflowStepId &&
                  instance.CycleNumber == assignment.CycleNumber &&
                  (!instanceId.HasValue || instance.Id == instanceId) &&
                  !db.ApprovalActions.Any(action =>
                      action.WorkflowInstanceId == instance.Id &&
                      action.WorkflowStepId == step.Id &&
                      action.CycleNumber == instance.CycleNumber &&
                      action.AssignedUserId == assignment.AssignedUserId &&
                      action.Action != WorkflowActions.Assigned &&
                      action.Action != WorkflowActions.Viewed)
            orderby instance.StartedAt
            select new PendingProjection(
                instance.Id,
                definition.Code,
                definition.Name,
                version.VersionNumber,
                instance.Resource,
                instance.EntityId,
                instance.EventCode,
                instance.DocumentRevisionNo,
                instance.CycleNumber,
                instance.ContextSnapshotJson,
                instance.StartedAt,
                instance.Version,
                step.Code,
                step.Name,
                step.DecisionMethod,
                step.DueMinutes,
                assignment.AssignedPositionId,
                position == null ? null : position.Code + " - " + position.Name,
                assignment.AssignmentSource,
                assignedUser.FullName + " · " + assignedUser.UserName))
            .ToListAsync();

        var pending = new List<PendingApproval>(rows.Count);
        foreach (var row in rows)
        {
            var context = ContextSummary(row.ContextJson);
            pending.Add(new PendingApproval(
                row.InstanceId,
                row.WorkflowCode,
                row.WorkflowName,
                row.WorkflowVersion,
                row.Resource,
                row.EntityId,
                row.EventCode,
                row.Revision,
                row.Cycle,
                context.DocumentNumber,
                context.Requester,
                context.Summary,
                context.Amount,
                context.Reason,
                context.DueDate,
                row.StartedAt,
                row.DueMinutes.HasValue
                    ? row.StartedAt.AddMinutes(row.DueMinutes.Value)
                    : null,
                row.Version,
                row.StepCode,
                row.StepName,
                row.DecisionMethod,
                row.AssignedPositionId,
                row.AssignedPositionLabel,
                row.AssignmentSource,
                row.AssignedApprover,
                Guid.NewGuid().ToString("N"),
                await permissionChecker.HasPermissionAsync(
                    User, row.Resource, PermissionActions.Approve),
                await permissionChecker.HasPermissionAsync(
                    User, row.Resource, PermissionActions.Reject),
                await permissionChecker.HasPermissionAsync(
                    User, row.Resource, PermissionActions.RequestRevision),
                await permissionChecker.HasPermissionAsync(
                    User, row.Resource, PermissionActions.Return),
                await permissionChecker.HasPermissionAsync(
                    User, row.Resource, PermissionActions.Cancel)));
        }
        Items = pending;

        var visibleInstanceIds = db.ApprovalActions.AsNoTracking()
            .Where(x => x.AssignedUserId == userId || administrator)
            .Select(x => x.WorkflowInstanceId)
            .Distinct();
        History = await (
            from action in db.ApprovalActions.AsNoTracking()
            join instance in db.WorkflowInstances.AsNoTracking()
                on action.WorkflowInstanceId equals instance.Id
            join step in db.WorkflowSteps.AsNoTracking()
                on action.WorkflowStepId equals step.Id
            join user in db.Users.AsNoTracking()
                on action.ActedBy equals user.Id into actors
            from user in actors.DefaultIfEmpty()
            where visibleInstanceIds.Contains(action.WorkflowInstanceId) &&
                  action.Action != WorkflowActions.Assigned
            orderby action.ActedAt descending
            select new HistoryRow(
                action.Id,
                action.WorkflowInstanceId,
                instance.Resource,
                instance.EntityId,
                step.Code,
                step.Name,
                action.CycleNumber,
                action.Action,
                action.Comment,
                user == null ? "System" : user.FullName,
                action.ActedAt))
            .Take(200)
            .ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostActionAsync(
        Guid instanceId,
        string action,
        string? comment,
        string idempotencyKey,
        long expectedVersion,
        Guid? actingPositionId)
    {
        var result = await workflowService.ActAsync(
            User,
            new WorkflowActionCommand(
                instanceId,
                action,
                comment,
                idempotencyKey,
                expectedVersion,
                actingPositionId));
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded
                ? $"Action {action} berhasil diproses."
                : result.Error;
        return RedirectToPage("/Workflow/Inbox");
    }

    private Guid? UserId() =>
        Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static ContextView ContextSummary(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return ContextView.Empty;
            }
            var root = document.RootElement;
            return new ContextView(
                Value(root, "documentNumber") ??
                Value(root, "number") ??
                Value(root, "code"),
                Value(root, "requesterName") ??
                Value(root, "requester") ??
                Value(root, "documentOwnerName"),
                Value(root, "summary") ?? Value(root, "changeSummary"),
                Value(root, "amount") ??
                Value(root, "grandTotal") ??
                Value(root, "total"),
                Value(root, "reason"),
                Value(root, "dueDate"));
        }
        catch (JsonException)
        {
            return ContextView.Empty;
        }
    }

    private static string? Value(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) ||
            value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }
        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : value.ToString();
    }

    private sealed record PendingProjection(
        Guid InstanceId,
        string WorkflowCode,
        string WorkflowName,
        int WorkflowVersion,
        string Resource,
        Guid EntityId,
        string EventCode,
        int Revision,
        int Cycle,
        string ContextJson,
        DateTime StartedAt,
        long Version,
        string StepCode,
        string StepName,
        string DecisionMethod,
        int? DueMinutes,
        Guid? AssignedPositionId,
        string? AssignedPositionLabel,
        string AssignmentSource,
        string AssignedApprover);

    private sealed record ContextView(
        string? DocumentNumber,
        string? Requester,
        string? Summary,
        string? Amount,
        string? Reason,
        string? DueDate)
    {
        public static ContextView Empty { get; } =
            new(null, null, null, null, null, null);
    }

    public sealed record PendingApproval(
        Guid InstanceId,
        string WorkflowCode,
        string WorkflowName,
        int WorkflowVersion,
        string Resource,
        Guid EntityId,
        string EventCode,
        int Revision,
        int Cycle,
        string? DocumentNumber,
        string? Requester,
        string? Summary,
        string? Amount,
        string? Reason,
        string? DueDateText,
        DateTime StartedAt,
        DateTime? DueAt,
        long Version,
        string StepCode,
        string StepName,
        string DecisionMethod,
        Guid? AssignedPositionId,
        string? AssignedPositionLabel,
        string AssignmentSource,
        string AssignedApprover,
        string IdempotencyKey,
        bool CanApprove,
        bool CanReject,
        bool CanRequestRevision,
        bool CanReturn,
        bool CanCancel);

    public sealed record HistoryRow(
        Guid Id,
        Guid InstanceId,
        string Resource,
        Guid EntityId,
        string StepCode,
        string StepName,
        int Cycle,
        string Action,
        string? Comment,
        string Actor,
        DateTime ActedAt);
}
