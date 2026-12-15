using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.Tasks;

[Authorize]
public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IWorkTaskService taskService) : PageModel
{
    [BindProperty] public TaskInput Input { get; set; } = new();
    public IReadOnlyList<UserOption> Users { get; private set; } = [];
    public IReadOnlyList<GroupOption> Groups { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        Input.Checklist =
        [
            new ChecklistInput(),
            new ChecklistInput(),
            new ChecklistInput()
        ];
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadOptionsAsync();
        if (Input.AssigneeUserIds.Count == 0 &&
            Input.AssignmentGroupIds.Count == 0)
        {
            ModelState.AddModelError(
                nameof(Input.AssigneeUserIds),
                "Pilih minimal satu assignee atau assignment group.");
        }
        if (!ModelState.IsValid) return Page();

        var result = await taskService.CreateAsync(
            User,
            new CreateTaskCommand(
                Input.Title,
                Input.Description,
                TaskSourceTypes.Manual,
                Input.Priority,
                Input.StartAt,
                Input.DueAt,
                Input.AssigneeUserIds,
                Input.AssignmentGroupIds,
                Input.Checklist
                    .Where(x => !string.IsNullOrWhiteSpace(x.Title))
                    .Select(x => new CreateChecklistItem(
                        x.Title!,
                        x.IsRequired,
                        x.AssignedUserId,
                        x.DueAt))
                    .ToList()));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }

        TempData["Success"] = "Task berhasil dibuat dan assignee telah diberi notifikasi.";
        return RedirectToPage("/Tasks/Overview", new { id = result.TaskId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User, PermissionResources.Task, PermissionActions.Create);

    private async Task LoadOptionsAsync()
    {
        Users = await db.Users.AsNoTracking()
            .Where(x => !x.IsDeleted && x.Status == SOPMODEL.Entities.UserStatuses.Active)
            .OrderBy(x => x.FullName)
            .Select(x => new UserOption(x.Id, x.FullName, x.UserName!))
            .ToListAsync();
        Groups = await db.AssignmentGroups.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new GroupOption(
                x.Id,
                x.Code,
                x.Name,
                db.AssignmentGroupMembers.Count(m =>
                    m.AssignmentGroupId == x.Id && m.RemovedAt == null)))
            .ToListAsync();
    }

    public sealed class TaskInput
    {
        [Required(ErrorMessage = "Judul task wajib diisi.")]
        [MaxLength(250)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(4000)]
        public string? Description { get; set; }

        [Required]
        public string Priority { get; set; } = TaskPriorities.Normal;

        public DateTime? StartAt { get; set; }
        public DateTime? DueAt { get; set; }
        public List<Guid> AssigneeUserIds { get; set; } = [];
        public List<Guid> AssignmentGroupIds { get; set; } = [];
        public List<ChecklistInput> Checklist { get; set; } = [];
    }

    public sealed class ChecklistInput
    {
        [MaxLength(500)]
        public string? Title { get; set; }
        public bool IsRequired { get; set; }
        public Guid? AssignedUserId { get; set; }
        public DateTime? DueAt { get; set; }
    }

    public sealed record UserOption(Guid Id, string Name, string UserName);
    public sealed record GroupOption(Guid Id, string Code, string Name, int Members);
}
