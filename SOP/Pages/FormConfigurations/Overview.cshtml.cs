using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Configuration;

namespace SOP.Pages.FormConfigurations;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IFormConfigurationService formService) : PageModel
{
    public DefinitionView Definition { get; private set; } = null!;
    public VersionView SelectedVersion { get; private set; } = null!;
    public IReadOnlyList<VersionView> Versions { get; private set; } = [];
    public IReadOnlyList<RoleOption> Roles { get; private set; } = [];
    public IReadOnlyList<AuditView> AuditItems { get; private set; } = [];
    [BindProperty] public PreviewInput Preview { get; set; } = new();
    public FormPreviewResult? PreviewResult { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanTest { get; private set; }
    public bool CanPublish { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? versionId)
    {
        if (!await LoadAsync(id, versionId)) return NotFound();
        Preview.VersionId = SelectedVersion.Id;
        Preview.Resource = Definition.Resource;
        Preview.Context = Definition.Context == FormContexts.All
            ? FormContexts.Create
            : Definition.Context;
        return Page();
    }

    public Task<IActionResult> OnPostMoveToTestAsync(
        Guid id,
        Guid versionId,
        long expectedVersion) =>
        ExecuteAsync(
            formService.MoveToTestAsync(
                User, versionId, expectedVersion),
            id,
            "Form dipindahkan ke Test.");

    public Task<IActionResult> OnPostPublishAsync(
        Guid id,
        Guid versionId,
        long expectedVersion) =>
        ExecuteAsync(
            formService.PublishAsync(
                User, versionId, expectedVersion),
            id,
            "Form berhasil dipublish.");

    public Task<IActionResult> OnPostCloneAsync(
        Guid id,
        Guid versionId) =>
        ExecuteAsync(
            formService.CloneDraftAsync(User, versionId),
            id,
            "Version berhasil di-clone sebagai Draft.");

    public async Task<IActionResult> OnPostPreviewAsync(Guid id)
    {
        if (!await LoadAsync(id, Preview.VersionId))
        {
            return NotFound();
        }
        Preview.Resource = Definition.Resource;
        PreviewResult = await formService.PreviewAsync(
            User,
            new FormPreviewRequest(
                Definition.Resource,
                Preview.Context,
                Preview.RoleId,
                Preview.Viewport,
                Preview.Language,
                Preview.SampleRecordJson,
                Preview.VersionId));
        return Page();
    }

    private async Task<IActionResult> ExecuteAsync(
        Task<FormCommandResult> operation,
        Guid definitionId,
        string success)
    {
        var result = await operation;
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? success : result.Error;
        return RedirectToPage(
            "/FormConfigurations/Overview",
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
                PermissionResources.FormConfiguration,
                PermissionActions.View))
        {
            return false;
        }
        var definition = await db.FormDefinitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new DefinitionView(
                x.Id,
                x.Code,
                x.Name,
                x.Resource,
                x.Context,
                x.IsActive,
                x.CreatedAt,
                x.UpdatedAt,
                x.Version))
            .SingleOrDefaultAsync();
        if (definition is null) return false;
        Versions = await db.FormVersions.AsNoTracking()
            .Where(x => x.FormDefinitionId == id)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => new VersionView(
                x.Id,
                x.VersionNumber,
                x.Status,
                x.LayoutJson,
                x.TestResultJson,
                x.CreatedAt,
                x.TestedAt,
                x.PublishedAt,
                x.RetiredAt,
                x.Version))
            .ToListAsync();
        if (Versions.Count == 0) return false;
        SelectedVersion = versionId.HasValue
            ? Versions.SingleOrDefault(x => x.Id == versionId.Value)!
            : Versions[0];
        if (SelectedVersion is null) return false;
        Roles = await db.Roles.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Name)
            .Select(x => new RoleOption(x.Id, x.Name!))
            .ToListAsync();
        AuditItems = await db.AuditLogs.AsNoTracking()
            .Where(x =>
                x.Resource == PermissionResources.FormConfiguration &&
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
            User,
            PermissionResources.FormConfiguration,
            PermissionActions.Edit);
        CanTest = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.FormConfiguration,
            PermissionActions.Test);
        CanPublish = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.FormConfiguration,
            PermissionActions.Publish);
        return true;
    }

    public sealed class PreviewInput
    {
        public Guid? VersionId { get; set; }
        public string Resource { get; set; } = string.Empty;
        public string Context { get; set; } = FormContexts.Create;
        public Guid? RoleId { get; set; }
        public string Viewport { get; set; } = "Desktop";
        [MaxLength(10)]
        public string Language { get; set; } = "id-ID";
        public string SampleRecordJson { get; set; } = "{}";
    }

    public sealed record DefinitionView(
        Guid Id,
        string Code,
        string Name,
        string Resource,
        string Context,
        bool IsActive,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        long Version);

    public sealed record VersionView(
        Guid Id,
        int Number,
        string Status,
        string LayoutJson,
        string? TestResultJson,
        DateTime CreatedAt,
        DateTime? TestedAt,
        DateTime? PublishedAt,
        DateTime? RetiredAt,
        long Version);

    public sealed record RoleOption(Guid Id, string Name);
    public sealed record AuditView(
        string Actor,
        string Action,
        string Summary,
        DateTime At);
}
