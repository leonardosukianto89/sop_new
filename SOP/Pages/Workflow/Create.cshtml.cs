using System.ComponentModel.DataAnnotations;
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
public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IWorkflowConfigurationService workflowService) : PageModel
{
    [BindProperty] public WorkflowInput Input { get; set; } = new();
    public IReadOnlyList<ReferenceOption> UserOptions { get; private set; } = [];
    public IReadOnlyList<ReferenceOption> RoleOptions { get; private set; } = [];
    public IReadOnlyList<ReferenceOption> PositionOptions { get; private set; } = [];
    public bool IsEdit => Input.VersionId.HasValue;

    public async Task<IActionResult> OnGetAsync(Guid? versionId)
    {
        if (versionId.HasValue)
        {
            if (!await CanEditAsync()) return Forbid();
            var draft = await (
                from version in db.WorkflowVersions.AsNoTracking()
                join definition in db.WorkflowDefinitions.AsNoTracking()
                    on version.WorkflowDefinitionId equals definition.Id
                where version.Id == versionId &&
                      version.Status == WorkflowVersionStatuses.Draft
                select new { definition, version })
                .SingleOrDefaultAsync();
            if (draft is null) return NotFound();
            var steps = await db.WorkflowSteps.AsNoTracking()
                .Where(x => x.WorkflowVersionId == draft.version.Id)
                .OrderBy(x => x.Sequence)
                .Select(x => new StepInput
                {
                    Name = x.Name,
                    ConditionJson = x.ConditionJson,
                    ApproverType = x.ApproverType,
                    ApproverReference = x.ApproverReference,
                    DecisionMethod = x.DecisionMethod,
                    MinimumCount = x.MinimumCount,
                    MinimumPercentage = x.MinimumPercentage,
                    DueMinutes = x.DueMinutes,
                    ReminderOffsetMinutes = x.ReminderOffsetMinutes,
                    ReminderRepeatMinutes = x.ReminderRepeatMinutes,
                    EscalationMinutes = x.EscalationMinutes,
                    AllowDelegation = x.AllowDelegation
                })
                .ToListAsync();
            Input = new WorkflowInput
            {
                DefinitionId = draft.definition.Id,
                VersionId = draft.version.Id,
                ExpectedVersion = draft.version.Version,
                Code = draft.definition.Code,
                Name = draft.definition.Name,
                Resource = draft.definition.Resource,
                EventCode = draft.definition.EventCode,
                Description = draft.definition.Description,
                MatchConditionJson = draft.version.MatchConditionJson,
                EffectiveFrom = draft.version.EffectiveFrom,
                EffectiveTo = draft.version.EffectiveTo,
                AllowDelegation = draft.version.AllowDelegation,
                Steps = steps
            };
        }
        else
        {
            if (!await CanCreateAsync()) return Forbid();
            Input.Steps = [new StepInput()];
        }
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Input.VersionId.HasValue)
        {
            if (!await CanEditAsync()) return Forbid();
        }
        else if (!await CanCreateAsync())
        {
            return Forbid();
        }
        await LoadOptionsAsync();
        Input.Steps = Input.Steps
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .ToList();
        if (Input.Steps.Count == 0)
        {
            ModelState.AddModelError(
                nameof(Input.Steps),
                "Minimal satu step wajib diisi.");
        }
        if (!ModelState.IsValid) return Page();

        var command = new CreateWorkflowDefinitionCommand(
            Input.Name,
            Input.Resource,
            Input.EventCode,
            Input.Description,
            Input.MatchConditionJson,
            Input.EffectiveFrom,
            Input.EffectiveTo,
            Input.AllowDelegation,
            Input.Steps.Select(x => new CreateWorkflowStepCommand(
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
                .ToList());
        var result = Input.VersionId.HasValue
            ? await workflowService.UpdateDraftAsync(
                User,
                Input.VersionId.Value,
                Input.ExpectedVersion,
                command)
            : await workflowService.CreateAsync(User, command);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] = Input.VersionId.HasValue
            ? "Workflow Draft berhasil diperbarui."
            : "Workflow Draft berhasil dibuat.";
        return RedirectToPage(
            "/Workflow/Overview",
            new { id = result.DefinitionId, versionId = result.VersionId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Workflow,
            PermissionActions.Create);

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Workflow,
            PermissionActions.Edit);

    private async Task LoadOptionsAsync()
    {
        UserOptions = await db.Users.AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == SOPMODEL.Entities.UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new ReferenceOption(x.Id, x.FullName))
            .ToListAsync();
        RoleOptions = await db.Roles.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new ReferenceOption(x.Id, x.Name!))
            .ToListAsync();
        PositionOptions = await db.Positions.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new ReferenceOption(x.Id, x.Code + " · " + x.Name))
            .ToListAsync();
    }

    public sealed class WorkflowInput
    {
        public Guid? DefinitionId { get; set; }
        public Guid? VersionId { get; set; }
        public long ExpectedVersion { get; set; }
        public string? Code { get; set; }
        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        [Required, MaxLength(50)]
        public string Resource { get; set; } = PermissionResources.Quotation;
        [Required, MaxLength(50)]
        public string EventCode { get; set; } = "SUBMIT";
        [MaxLength(1000)]
        public string? Description { get; set; }
        [Required]
        public string MatchConditionJson { get; set; } = "{}";
        public DateTime? EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public bool AllowDelegation { get; set; }
        public List<StepInput> Steps { get; set; } = [];
    }

    public sealed class StepInput
    {
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        public string ConditionJson { get; set; } = "{}";
        public string ApproverType { get; set; } = WorkflowApproverTypes.User;
        [MaxLength(150)]
        public string? ApproverReference { get; set; }
        public string DecisionMethod { get; set; } =
            WorkflowDecisionMethods.AnyOne;
        public int? MinimumCount { get; set; }
        public decimal? MinimumPercentage { get; set; }
        public int? DueMinutes { get; set; } = 1440;
        public int? ReminderOffsetMinutes { get; set; } = 0;
        public int? ReminderRepeatMinutes { get; set; }
        public int? EscalationMinutes { get; set; }
        public bool AllowDelegation { get; set; }
    }

    public sealed record ReferenceOption(Guid Id, string Label);
}
