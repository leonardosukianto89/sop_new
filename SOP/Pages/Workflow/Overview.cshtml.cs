using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.Workflow;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IWorkflowConfigurationService workflowService) : PageModel
{
    public DefinitionView Definition { get; private set; } = null!;
    public VersionView SelectedVersion { get; private set; } = null!;
    public IReadOnlyList<VersionView> Versions { get; private set; } = [];
    public IReadOnlyList<StepView> Steps { get; private set; } = [];
    public IReadOnlyList<InstanceView> Instances { get; private set; } = [];
    public IReadOnlyList<AuditView> AuditItems { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanTest { get; private set; }
    public bool CanPublish { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? versionId)
    {
        if (!await LoadAsync(id, versionId)) return NotFound();
        return Page();
    }

    public async Task<IActionResult> OnPostMoveToTestAsync(
        Guid id,
        Guid versionId,
        long expectedVersion)
    {
        var result = await workflowService.MoveToTestAsync(
            User, versionId, expectedVersion);
        return CommandResult(result, id, "Workflow dipindahkan ke Test.");
    }

    public async Task<IActionResult> OnPostPublishAsync(
        Guid id,
        Guid versionId,
        long expectedVersion)
    {
        var result = await workflowService.PublishAsync(
            User, versionId, expectedVersion);
        return CommandResult(result, id, "Workflow berhasil dipublish.");
    }

    public async Task<IActionResult> OnPostCloneAsync(
        Guid id,
        Guid versionId)
    {
        var result = await workflowService.CloneDraftAsync(User, versionId);
        return CommandResult(result, id, "Version berhasil di-clone sebagai Draft.");
    }

    public async Task<IActionResult> OnPostRollbackAsync(
        Guid id,
        Guid versionId)
    {
        var result = await workflowService.RollbackAsync(User, versionId);
        return CommandResult(
            result,
            id,
            "Rollback selesai sebagai Published version baru.");
    }

    private IActionResult CommandResult(
        WorkflowCommandResult result,
        Guid definitionId,
        string success)
    {
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? success : result.Error;
        return RedirectToPage(
            "/Workflow/Overview",
            new
            {
                id = result.DefinitionId ?? definitionId,
                versionId = result.VersionId
            });
    }

    private async Task<bool> LoadAsync(Guid id, Guid? versionId)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.Workflow,
                PermissionActions.View))
        {
            return false;
        }
        var definition = await db.WorkflowDefinitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new DefinitionView(
                x.Id,
                x.Code,
                x.Name,
                x.Resource,
                x.EventCode,
                x.Description,
                x.IsActive,
                x.CreatedAt,
                x.UpdatedAt,
                x.Version))
            .SingleOrDefaultAsync();
        if (definition is null) return false;

        Versions = await db.WorkflowVersions.AsNoTracking()
            .Where(x => x.WorkflowDefinitionId == id)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => new VersionView(
                x.Id,
                x.VersionNumber,
                x.Status,
                x.MatchConditionJson,
                x.MaterialFieldsJson,
                x.EffectiveFrom,
                x.EffectiveTo,
                x.AllowDelegation,
                x.RollbackSourceVersionId,
                x.CreatedAt,
                x.TestedAt,
                x.PublishedAt,
                x.RetiredAt,
                x.Version,
                db.WorkflowSteps.Count(s => s.WorkflowVersionId == x.Id),
                db.WorkflowInstances.Count(i => i.WorkflowVersionId == x.Id)))
            .ToListAsync();
        if (Versions.Count == 0) return false;
        SelectedVersion = versionId.HasValue
            ? Versions.SingleOrDefault(x => x.Id == versionId.Value)!
            : Versions[0];
        if (SelectedVersion is null) return false;

        Steps = await db.WorkflowSteps.AsNoTracking()
            .Where(x => x.WorkflowVersionId == SelectedVersion.Id)
            .OrderBy(x => x.Sequence)
            .Select(x => new StepView(
                x.Id,
                x.Sequence,
                x.Code,
                x.Name,
                x.ConditionJson,
                x.ApproverType,
                x.ApproverReference,
                x.DecisionMethod,
                x.MinimumCount,
                x.MinimumPercentage,
                x.DueMinutes,
                x.ReminderOffsetMinutes,
                x.ReminderRepeatMinutes,
                x.EscalationMinutes,
                x.AllowDelegation))
            .ToListAsync();
        Instances = await db.WorkflowInstances.AsNoTracking()
            .Where(x => x.WorkflowVersionId == SelectedVersion.Id)
            .OrderByDescending(x => x.StartedAt)
            .Take(100)
            .Select(x => new InstanceView(
                x.Id,
                x.Resource,
                x.EntityId,
                x.EventCode,
                x.DocumentRevisionNo,
                x.CycleNumber,
                x.Status,
                x.StartedAt,
                x.CompletedAt,
                x.Version))
            .ToListAsync();
        AuditItems = await db.AuditLogs.AsNoTracking()
            .Where(x =>
                x.Resource == PermissionResources.Workflow &&
                x.EntityId == id.ToString())
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .Select(x => new AuditView(
                x.ActorName,
                x.Action,
                x.Summary,
                x.CreatedAt))
            .ToListAsync();
        Definition = definition;
        CanEdit = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Workflow, PermissionActions.Edit);
        CanTest = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Workflow, PermissionActions.Test);
        CanPublish = await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Workflow, PermissionActions.Publish);
        return true;
    }

    public sealed record DefinitionView(
        Guid Id,
        string Code,
        string Name,
        string Resource,
        string EventCode,
        string? Description,
        bool IsActive,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        long Version);

    public sealed record VersionView(
        Guid Id,
        int Number,
        string Status,
        string MatchConditionJson,
        string MaterialFieldsJson,
        DateTime? EffectiveFrom,
        DateTime? EffectiveTo,
        bool AllowDelegation,
        Guid? RollbackSourceVersionId,
        DateTime CreatedAt,
        DateTime? TestedAt,
        DateTime? PublishedAt,
        DateTime? RetiredAt,
        long Version,
        int StepCount,
        int InstanceCount);

    public sealed record StepView(
        Guid Id,
        int Sequence,
        string Code,
        string Name,
        string ConditionJson,
        string ApproverType,
        string? ApproverReference,
        string DecisionMethod,
        int? MinimumCount,
        decimal? MinimumPercentage,
        int? DueMinutes,
        int? ReminderOffsetMinutes,
        int? ReminderRepeatMinutes,
        int? EscalationMinutes,
        bool AllowDelegation);

    public sealed record InstanceView(
        Guid Id,
        string Resource,
        Guid EntityId,
        string EventCode,
        int Revision,
        int Cycle,
        string Status,
        DateTime StartedAt,
        DateTime? CompletedAt,
        long Version);

    public sealed record AuditView(
        string ActorName,
        string Action,
        string Summary,
        DateTime CreatedAt);
}
