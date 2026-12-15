using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Configuration;

namespace SOP.Pages.CustomFields;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    ICustomFieldConfigurationService customFieldService) : PageModel
{
    public DefinitionView Definition { get; private set; } = null!;
    public VersionView SelectedVersion { get; private set; } = null!;
    public IReadOnlyList<VersionView> Versions { get; private set; } = [];
    public IReadOnlyList<IndexView> Indexes { get; private set; } = [];
    public IReadOnlyList<AccessView> AccessItems { get; private set; } = [];
    public IReadOnlyList<AuditView> AuditItems { get; private set; } = [];
    public bool CanEdit { get; private set; }
    public bool CanTest { get; private set; }
    public bool CanPublish { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? versionId)
    {
        if (!await LoadAsync(id, versionId)) return NotFound();
        return Page();
    }

    public Task<IActionResult> OnPostTestAsync(
        Guid id,
        Guid versionId,
        long expectedVersion) =>
        ExecuteAsync(
            customFieldService.TestAsync(
                User, versionId, expectedVersion),
            id,
            "Custom Field lolos Test.");

    public Task<IActionResult> OnPostPublishAsync(
        Guid id,
        Guid versionId,
        long expectedVersion) =>
        ExecuteAsync(
            customFieldService.PublishAsync(
                User, versionId, expectedVersion),
            id,
            "Custom Field berhasil dipublish.");

    public Task<IActionResult> OnPostCloneAsync(
        Guid id,
        Guid versionId) =>
        ExecuteAsync(
            customFieldService.CloneDraftAsync(User, versionId),
            id,
            "Version berhasil di-clone sebagai Draft.");

    public Task<IActionResult> OnPostInactivateAsync(
        Guid id,
        long expectedVersion) =>
        ExecuteAsync(
            customFieldService.InactivateAsync(
                User, id, expectedVersion),
            id,
            "Custom Field dinonaktifkan.");

    private async Task<IActionResult> ExecuteAsync(
        Task<CustomFieldCommandResult> operation,
        Guid definitionId,
        string success)
    {
        var result = await operation;
        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? success : result.Error;
        return RedirectToPage(
            "/CustomFields/Overview",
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
                PermissionResources.CustomField,
                PermissionActions.View))
        {
            return false;
        }
        var definition = await db.CustomFieldDefinitions.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new DefinitionView(
                x.Id,
                x.Resource,
                x.FieldKey,
                x.DataType,
                x.HasEverBeenPublished,
                x.IsActive,
                x.CreatedAt,
                x.UpdatedAt,
                x.Version))
            .SingleOrDefaultAsync();
        if (definition is null) return false;
        Versions = await db.CustomFieldVersions.AsNoTracking()
            .Where(x => x.CustomFieldDefinitionId == id)
            .OrderByDescending(x => x.VersionNumber)
            .Select(x => new VersionView(
                x.Id,
                x.VersionNumber,
                x.Status,
                x.Label,
                x.Description,
                x.DefaultKind,
                x.DefaultValueJson,
                x.OptionsJson,
                x.ReferenceResource,
                x.NumberPrecision,
                x.NumberScale,
                x.AllowMultiple,
                x.IsRequired,
                x.IsSortable,
                x.IsFilterable,
                x.IsSearchable,
                x.IsExportable,
                x.IsSensitive,
                x.IsUnique,
                x.IndexState,
                x.IndexedRecordCount,
                x.IndexError,
                x.CreatedAt,
                x.TestedAt,
                x.PublishedAt,
                x.InactivatedAt,
                x.Version))
            .ToListAsync();
        if (Versions.Count == 0) return false;
        SelectedVersion = versionId.HasValue
            ? Versions.SingleOrDefault(x => x.Id == versionId.Value)!
            : Versions[0];
        if (SelectedVersion is null) return false;

        Indexes = await db.CustomFieldIndexes.AsNoTracking()
            .Where(x => x.CustomFieldDefinitionId == id)
            .OrderByDescending(x => x.UpdatedAt)
            .Take(100)
            .Select(x => new IndexView(
                x.EntityId,
                x.TextValueNormalized,
                x.NumberValue,
                x.DateValue,
                x.DateTimeValue,
                x.BooleanValue,
                x.ReferenceValueId,
                x.IsRecordActive,
                x.UpdatedAt))
            .ToListAsync();
        AccessItems = await (
            from registry in db.FieldDefinitions.AsNoTracking()
            join access in db.RoleFieldAccesses.AsNoTracking()
                on registry.Id equals access.FieldDefinitionId
            join role in db.Roles.AsNoTracking()
                on access.RoleId equals role.Id
            where registry.CustomFieldDefinitionId == id
            orderby role.Name
            select new AccessView(
                role.Name!,
                access.TableVisible,
                access.FormVisible,
                access.IsReadOnly,
                access.CanViewUnmasked))
            .ToListAsync();
        AuditItems = await db.AuditLogs.AsNoTracking()
            .Where(x =>
                x.Resource == PermissionResources.CustomField &&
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
            PermissionResources.CustomField,
            PermissionActions.Edit);
        CanTest = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.CustomField,
            PermissionActions.Test);
        CanPublish = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.CustomField,
            PermissionActions.Publish);
        return true;
    }

    public sealed record DefinitionView(
        Guid Id,
        string Resource,
        string FieldKey,
        string DataType,
        bool HasEverBeenPublished,
        bool IsActive,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        long Version);

    public sealed record VersionView(
        Guid Id,
        int Number,
        string Status,
        string Label,
        string? Description,
        string DefaultKind,
        string? DefaultValueJson,
        string OptionsJson,
        string? ReferenceResource,
        int? NumberPrecision,
        int? NumberScale,
        bool AllowMultiple,
        bool IsRequired,
        bool IsSortable,
        bool IsFilterable,
        bool IsSearchable,
        bool IsExportable,
        bool IsSensitive,
        bool IsUnique,
        string IndexState,
        int IndexedRecordCount,
        string? IndexError,
        DateTime CreatedAt,
        DateTime? TestedAt,
        DateTime? PublishedAt,
        DateTime? InactivatedAt,
        long Version);

    public sealed record IndexView(
        Guid EntityId,
        string? Text,
        decimal? Number,
        DateTime? Date,
        DateTime? DateTime,
        bool? Boolean,
        Guid? ReferenceId,
        bool IsActive,
        DateTime UpdatedAt);

    public sealed record AccessView(
        string Role,
        bool TableVisible,
        bool FormVisible,
        bool ReadOnly,
        bool ViewUnmasked);

    public sealed record AuditView(
        string Actor,
        string Action,
        string Summary,
        DateTime At);
}
