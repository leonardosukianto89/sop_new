using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Configuration;

namespace SOP.Pages.CustomFields;

[Authorize]
public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    ICustomFieldConfigurationService customFieldService,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty] public List<Guid> SelectedIds { get; set; } = [];
    public int PageSize { get; private set; }
    public bool CanCreate { get; private set; }
    public bool CanDelete { get; private set; }
    public IReadOnlyList<CustomFieldRow> Items { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.CustomField,
                PermissionActions.View))
        {
            return Forbid();
        }
        PageSize = await preferences.GetListPageSizeAsync();
        CanCreate = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.CustomField,
            PermissionActions.Create);
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.CustomField,
            PermissionActions.Delete);
        Items = await db.CustomFieldDefinitions.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Resource)
            .ThenBy(x => x.FieldKey)
            .Select(x => new CustomFieldRow(
                x.Id,
                x.Resource,
                x.FieldKey,
                x.DataType,
                x.Version,
                x.IsActive,
                x.HasEverBeenPublished,
                db.CustomFieldVersions.Count(v =>
                    v.CustomFieldDefinitionId == x.Id),
                db.CustomFieldVersions
                    .Where(v => v.CustomFieldDefinitionId == x.Id)
                    .OrderByDescending(v => v.VersionNumber)
                    .Select(v => v.Label)
                    .FirstOrDefault()!,
                db.CustomFieldVersions
                    .Where(v => v.CustomFieldDefinitionId == x.Id)
                    .OrderByDescending(v => v.VersionNumber)
                    .Select(v => v.Status)
                    .FirstOrDefault()!,
                db.CustomFieldVersions
                    .Where(v =>
                        v.CustomFieldDefinitionId == x.Id &&
                        v.Status == CustomFieldVersionStatuses.Published)
                    .Select(v => v.IndexState)
                    .SingleOrDefault()))
            .ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        Guid id,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.CustomField,
                PermissionActions.Delete))
        {
            return Forbid();
        }
        var result = await customFieldService.InactivateAsync(
            User,
            id,
            expectedVersion,
            cancellationToken);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "Custom Field berhasil dihapus secara soft delete."
            : result.Error ?? "Custom Field gagal dihapus.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostBulkDeleteAsync(CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                User,
                PermissionResources.CustomField,
                PermissionActions.Delete))
        {
            return Forbid();
        }
        var selectedIds = SelectedIds.Where(x => x != Guid.Empty).Distinct().Take(201).ToList();
        if (selectedIds.Count == 0 || selectedIds.Count > 200)
        {
            TempData["Error"] = selectedIds.Count == 0
                ? "Pilih minimal satu Custom Field untuk dihapus."
                : "Maksimal 200 Custom Field dapat dihapus sekaligus.";
            return RedirectToPage();
        }

        var definitions = await db.CustomFieldDefinitions.AsNoTracking()
            .Where(x => selectedIds.Contains(x.Id) && x.IsActive)
            .Select(x => new { x.Id, x.Version })
            .ToListAsync(cancellationToken);
        var deleted = 0;
        var errors = new List<string>();
        foreach (var definition in definitions)
        {
            var result = await customFieldService.InactivateAsync(
                User,
                definition.Id,
                definition.Version,
                cancellationToken);
            if (result.Succeeded) deleted++;
            else errors.Add(result.Error ?? $"Custom Field {definition.Id} gagal dihapus.");
        }
        TempData["Success"] = $"{deleted} Custom Field berhasil dihapus secara soft delete.";
        var skipped = selectedIds.Count - definitions.Count;
        if (skipped > 0 || errors.Count > 0)
            TempData["Error"] = $"{skipped + errors.Count} Custom Field dilewati. {string.Join("; ", errors.Take(2))}".Trim();
        return RedirectToPage();
    }

    public sealed record CustomFieldRow(
        Guid Id,
        string Resource,
        string FieldKey,
        string DataType,
        long Version,
        bool IsActive,
        bool HasPublished,
        int VersionCount,
        string Label,
        string LatestStatus,
        string? IndexState);
}
