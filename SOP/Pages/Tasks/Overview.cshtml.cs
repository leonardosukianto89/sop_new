using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Attachments;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Workflow;

namespace SOP.Pages.Tasks;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IWorkTaskService taskService,
    ITaskReferenceResolver taskReferenceResolver,
    IAttachmentService attachmentService) : PageModel
{
    public TaskView TaskItem { get; private set; } = null!;
    public IReadOnlyList<AssigneeView> Assignees { get; private set; } = [];
    public IReadOnlyList<ChecklistView> Checklist { get; private set; } = [];
    public IReadOnlyList<CommentView> Comments { get; private set; } = [];
    public IReadOnlyList<AttachmentView> Attachments { get; private set; } = [];
    public TaskRecordReference? Reference { get; private set; }
    public bool CanAct { get; private set; }
    public bool CanCancel { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanRescanAttachments { get; private set; }
    [BindProperty] public string EditTitle { get; set; } = string.Empty;
    [BindProperty] public string? EditDescription { get; set; }
    [BindProperty] public string EditPriority { get; set; } = TaskPriorities.Normal;
    [BindProperty] public DateTime? EditStartAt { get; set; }
    [BindProperty] public DateTime? EditDueAt { get; set; }
    [BindProperty] public CommentInput Comment { get; set; } = new();
    [BindProperty] public IFormFile? Upload { get; set; }

    public string CompanyTimezone { get; private set; } = "Asia/Jakarta";
    public string FormatTime(DateTime? instant, string empty = "—") =>
        SOP.Services.CompanyTimeDisplay.Format(instant, CompanyTimezone, "dd/MM/yyyy HH:mm", SOP.Localization.UiText.Get(empty));

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanViewAsync()) return Forbid();
        return await LoadAsync(id) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostStartAsync(Guid id, long version)
    {
        var result = await taskService.StartAsync(User, id, version);
        return ActionResult(result, id, "Task dimulai.");
    }

    public async Task<IActionResult> OnPostCompleteAsync(Guid id, long version)
    {
        var result = await taskService.CompleteAsync(User, id, version);
        return ActionResult(result, id, "Task selesai.");
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid id, long version)
    {
        var result = await taskService.CancelAsync(User, id, version);
        return ActionResult(result, id, "Task dibatalkan.");
    }

    public async Task<IActionResult> OnPostChecklistAsync(
        Guid id,
        Guid checklistId,
        bool completed,
        long version)
    {
        var result = await taskService.SetChecklistAsync(
            User, id, checklistId, completed, version);
        return ActionResult(result, id, "Checklist diperbarui.");
    }

    public async Task<IActionResult> OnPostCommentAsync(Guid id, long version)
    {
        // Comment submission must not validate fields belonging to the header editor.
        foreach (var key in ModelState.Keys.Where(x => x.StartsWith("Edit", StringComparison.Ordinal)).ToArray())
            ModelState.Remove(key);
        if (!ModelState.IsValid)
        {
            if (!await LoadAsync(id)) return NotFound();
            return Page();
        }
        var result = await taskService.AddCommentAsync(
            User, id, Comment.Body, version);
        return ActionResult(result, id, "Komentar ditambahkan.");
    }

    public async Task<IActionResult> OnPostUploadAsync(Guid id)
    {
        if (!await LoadAsync(id)) return NotFound();
        if ((!CanAct && !CanCancel) ||
            TaskItem.Status is SOPMODEL.Entities.Workflow.TaskStatuses.Done or
                SOPMODEL.Entities.Workflow.TaskStatuses.Cancelled)
        {
            return Forbid();
        }
        if (Upload is null || Upload.Length == 0)
        {
            TempData["Error"] = "Pilih file yang akan diunggah.";
            return AttachmentRedirect(id);
        }

        await using var stream = Upload.OpenReadStream();
        var result = await attachmentService.UploadAsync(
            User,
            new AttachmentUploadRequest(
                stream,
                Upload.FileName,
                Upload.ContentType,
                PermissionResources.Task,
                id,
                Category: "Task"));
        if (result.Succeeded)
        {
            TempData["Success"] = "Attachment berhasil diunggah dan lolos malware scan.";
        }
        else
        {
            TempData["Error"] = result.Error;
        }
        return AttachmentRedirect(id);
    }

    public async Task<IActionResult> OnGetDownloadAsync(
        Guid id,
        Guid attachmentId)
    {
        if (!await LoadAsync(id)) return NotFound();
        var linked = await db.AttachmentLinks.AsNoTracking().AnyAsync(x =>
            x.AttachmentId == attachmentId &&
            x.Resource == PermissionResources.Task &&
            x.EntityId == id);
        if (!linked) return NotFound();
        var download = await attachmentService.OpenReadAsync(User, attachmentId);
        return download is null
            ? NotFound()
            : File(download.Content, download.ContentType, download.FileName);
    }

    public async Task<IActionResult> OnPostDeleteAttachmentAsync(
        Guid id,
        Guid attachmentId,
        long attachmentVersion)
    {
        if (!await LoadAsync(id)) return NotFound();
        var linked = await db.AttachmentLinks.AsNoTracking().AnyAsync(x =>
            x.AttachmentId == attachmentId &&
            x.Resource == PermissionResources.Task &&
            x.EntityId == id);
        if (!linked) return NotFound();
        var deleted = await attachmentService.SoftDeleteAsync(
            User, attachmentId, attachmentVersion);
        TempData[deleted ? "Success" : "Error"] = deleted
            ? "Attachment dihapus."
            : "Attachment tidak dapat dihapus atau version sudah berubah.";
        return AttachmentRedirect(id);
    }

    public async Task<IActionResult> OnPostRescanAttachmentAsync(Guid id, Guid attachmentId, long attachmentVersion)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (!CanRescanAttachments) return Forbid();
        if (!await db.AttachmentLinks.AsNoTracking().AnyAsync(x => x.AttachmentId == attachmentId &&
                x.Resource == PermissionResources.Task && x.EntityId == id)) return NotFound();
        var result = await attachmentService.RescanAsync(User, attachmentId, attachmentVersion);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Pemindaian selesai: file bersih dan dapat diunduh."
            : result.Error;
        return AttachmentRedirect(id);
    }

    private IActionResult ActionResult(
        TaskCommandResult result,
        Guid id,
        string success)
    {
        if (result.Succeeded) TempData["Success"] = success;
        else TempData["Error"] = result.Error;
        return RedirectToPage("/Tasks/Overview", new { id });
    }

    private IActionResult AttachmentRedirect(Guid id) =>
        RedirectToPage(
            "/Tasks/Overview",
            pageHandler: null,
            routeValues: new { id },
            fragment: "attachment");

    private Task<bool> CanViewAsync() =>
        permissionChecker.HasPermissionAsync(
            User, PermissionResources.Task, PermissionActions.View);

    private async Task<bool> LoadAsync(Guid id)
    {
        var userId = Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var parsed)
            ? parsed
            : Guid.Empty;
        var isAdministrator = await db.Users.AsNoTracking()
            .AnyAsync(x => x.Id == userId && x.IsBuiltinAdmin);
        var task = await db.WorkTasks.AsNoTracking()
            .Where(x =>
                x.Id == id &&
                (isAdministrator ||
                 x.CreatedBy == userId ||
                 db.TaskAssignees.Any(a =>
                     a.TaskId == x.Id &&
                     a.UserId == userId &&
                     a.DeactivatedAt == null)))
            .Select(x => new TaskView(
                x.Id, x.Number, x.Title, x.Description, x.SourceType,
                x.Resource, x.EntityId, x.Priority, x.Status, x.StartAt,
                x.DueAt, x.CompletedAt, x.CompletedBy, x.CreatedAt,
                x.CreatedBy, x.Version))
            .SingleOrDefaultAsync();
        if (task is null) return false;
        CompanyTimezone = await BusinessDateClock.CompanyTimezoneAsync(db);
        TaskItem = task;
        Reference = await taskReferenceResolver.ResolveAsync(
            task.Resource, task.EntityId);
        CanAct = await permissionChecker.HasPermissionAsync(
                     User, PermissionResources.Task, PermissionActions.Edit) &&
                 await db.TaskAssignees.AnyAsync(x =>
                     x.TaskId == id &&
                     x.UserId == userId &&
                     x.DeactivatedAt == null);
        CanCancel = await permissionChecker.HasPermissionAsync(
                        User,
                        PermissionResources.Task,
                        PermissionActions.Edit) &&
                    (task.CreatedBy == userId || isAdministrator);
        CanEdit = CanCancel && task.Status is not TaskStatuses.Done and
            not TaskStatuses.Cancelled;
        CanRescanAttachments = isAdministrator && await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Task, PermissionActions.Edit);
        EditTitle = task.Title;
        EditDescription = task.Description;
        EditPriority = task.Priority;
        EditStartAt = task.StartAt;
        EditDueAt = task.DueAt;

        Assignees = await (
            from assignee in db.TaskAssignees.AsNoTracking()
            join user in db.Users.AsNoTracking() on assignee.UserId equals user.Id
            where assignee.TaskId == id && assignee.DeactivatedAt == null
            orderby user.FullName
            select new AssigneeView(
                user.Id,
                user.FullName,
                user.UserName!,
                assignee.ReadAt,
                assignee.StartedAt))
            .ToListAsync();
        Checklist = await (
            from item in db.TaskChecklists.AsNoTracking()
            join user in db.Users.AsNoTracking()
                on item.AssignedUserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            where item.TaskId == id
            orderby item.SortOrder
            select new ChecklistView(
                item.Id, item.Title, item.IsRequired,
                item.AssignedUserId, user == null ? null : user.FullName,
                item.DueAt, item.CompletedAt, item.CompletedBy))
            .ToListAsync();
        Comments = await (
            from comment in db.TaskComments.AsNoTracking()
            join user in db.Users.AsNoTracking() on comment.CreatedBy equals user.Id
            where comment.TaskId == id
            orderby comment.CreatedAt descending
            select new CommentView(
                comment.Id, user.FullName, user.UserName!,
                comment.Body, comment.CreatedAt))
            .ToListAsync();
        Attachments = await (
            from link in db.AttachmentLinks.AsNoTracking()
            join attachment in db.Attachments.AsNoTracking()
                on link.AttachmentId equals attachment.Id
            join attachmentObject in db.AttachmentObjects.AsNoTracking()
                on attachment.AttachmentObjectId equals attachmentObject.Id
            join user in db.Users.AsNoTracking()
                on attachment.UploadedBy equals user.Id
            where link.Resource == PermissionResources.Task &&
                  link.EntityId == id &&
                  !attachment.IsDeleted
            orderby attachment.UploadedAt descending
            select new AttachmentView(
                attachment.Id,
                attachment.OriginalFileName,
                attachmentObject.DetectedMimeType,
                attachmentObject.SizeBytes,
                attachmentObject.MalwareScanStatus,
                user.FullName,
                attachment.UploadedAt,
                attachment.Version))
            .ToListAsync();
        return true;
    }

    public sealed class CommentInput
    {
        [Required(ErrorMessage = "Komentar wajib diisi.")]
        [MaxLength(4000)]
        public string Body { get; set; } = string.Empty;
    }

    public sealed record TaskView(
        Guid Id, string Number, string Title, string? Description,
        string SourceType, string? Resource, Guid? EntityId, string Priority,
        string Status, DateTime? StartAt, DateTime? DueAt,
        DateTime? CompletedAt, Guid? CompletedBy, DateTime CreatedAt,
        Guid CreatedBy, long Version);
    public sealed record AssigneeView(
        Guid Id, string Name, string UserName, DateTime? ReadAt, DateTime? StartedAt);
    public sealed record ChecklistView(
        Guid Id, string Title, bool Required, Guid? AssignedUserId,
        string? AssignedUserName, DateTime? DueAt, DateTime? CompletedAt,
        Guid? CompletedBy);
    public sealed record CommentView(
        Guid Id, string UserName, string LoginName, string Body, DateTime CreatedAt);
    public sealed record AttachmentView(
        Guid Id,
        string FileName,
        string ContentType,
        long SizeBytes,
        string ScanStatus,
        string UploadedBy,
        DateTime UploadedAt,
        long Version);
}
