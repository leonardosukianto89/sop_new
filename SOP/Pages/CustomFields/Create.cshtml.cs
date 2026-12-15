using System.ComponentModel.DataAnnotations;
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
public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    ICustomFieldConfigurationService customFieldService) : PageModel
{
    [BindProperty] public CustomFieldInput Input { get; set; } = new();
    public IReadOnlyList<string> Resources => PermissionResources.All
        .Where(x => x != PermissionResources.Dashboard)
        .OrderBy(x => x)
        .ToList();
    public bool IsEdit => Input.VersionId.HasValue;

    public async Task<IActionResult> OnGetAsync(Guid? versionId)
    {
        if (versionId.HasValue)
        {
            if (!await CanAsync(PermissionActions.Edit)) return Forbid();
            var item = await (
                from version in db.CustomFieldVersions.AsNoTracking()
                join definition in db.CustomFieldDefinitions.AsNoTracking()
                    on version.CustomFieldDefinitionId equals definition.Id
                where version.Id == versionId &&
                      version.Status == CustomFieldVersionStatuses.Draft
                select new { definition, version })
                .SingleOrDefaultAsync();
            if (item is null) return NotFound();
            Input = CustomFieldInput.From(item.definition, item.version);
        }
        else if (!await CanAsync(PermissionActions.Create))
        {
            return Forbid();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Input.VersionId.HasValue)
        {
            if (!await CanAsync(PermissionActions.Edit)) return Forbid();
        }
        else if (!await CanAsync(PermissionActions.Create))
        {
            return Forbid();
        }
        if (!ModelState.IsValid) return Page();

        var metadata = Input.ToVersionCommand();
        var result = Input.VersionId.HasValue
            ? await customFieldService.UpdateDraftAsync(
                User,
                Input.VersionId.Value,
                Input.ExpectedVersion,
                metadata)
            : await customFieldService.CreateAsync(
                User,
                new CreateCustomFieldCommand(
                    Input.Resource,
                    Input.FieldKey,
                    Input.DataType,
                    metadata));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] = Input.VersionId.HasValue
            ? "Draft Custom Field berhasil diperbarui."
            : "Custom Field berhasil dibuat sebagai Draft.";
        return RedirectToPage(
            "/CustomFields/Overview",
            new
            {
                id = result.DefinitionId,
                versionId = result.VersionId
            });
    }

    private Task<bool> CanAsync(string action) =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.CustomField,
            action);

    public sealed class CustomFieldInput
    {
        public Guid? DefinitionId { get; set; }
        public Guid? VersionId { get; set; }
        public long ExpectedVersion { get; set; }

        [Required, MaxLength(50)]
        public string Resource { get; set; } = PermissionResources.Company;

        [Required, MaxLength(150)]
        public string FieldKey { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string DataType { get; set; } = CustomFieldDataTypes.Text;

        [Required, MaxLength(150)]
        public string Label { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }
        public int? NumberPrecision { get; set; }
        public int? NumberScale { get; set; }
        public string DefaultKind { get; set; } = CustomFieldDefaultKinds.None;
        public string? DefaultValueJson { get; set; }
        public string OptionsJson { get; set; } = "[]";
        public string? ReferenceResource { get; set; }
        public bool AllowMultiple { get; set; }
        public bool IsRequired { get; set; }
        public bool IsSortable { get; set; }
        public bool IsFilterable { get; set; }
        public bool IsSearchable { get; set; }
        public bool IsExportable { get; set; } = true;
        public bool IsSensitive { get; set; }
        public bool IsUnique { get; set; }

        public CustomFieldVersionCommand ToVersionCommand() =>
            new(
                Label,
                Description,
                NumberPrecision,
                NumberScale,
                DefaultKind,
                DefaultValueJson,
                OptionsJson,
                ReferenceResource,
                AllowMultiple,
                IsRequired,
                IsSortable,
                IsFilterable,
                IsSearchable,
                IsExportable,
                IsSensitive,
                IsUnique);

        public static CustomFieldInput From(
            CustomFieldDefinition definition,
            CustomFieldVersion version) =>
            new()
            {
                DefinitionId = definition.Id,
                VersionId = version.Id,
                ExpectedVersion = version.Version,
                Resource = definition.Resource,
                FieldKey = definition.FieldKey,
                DataType = definition.DataType,
                Label = version.Label,
                Description = version.Description,
                NumberPrecision = version.NumberPrecision,
                NumberScale = version.NumberScale,
                DefaultKind = version.DefaultKind,
                DefaultValueJson = version.DefaultValueJson,
                OptionsJson = version.OptionsJson,
                ReferenceResource = version.ReferenceResource,
                AllowMultiple = version.AllowMultiple,
                IsRequired = version.IsRequired,
                IsSortable = version.IsSortable,
                IsFilterable = version.IsFilterable,
                IsSearchable = version.IsSearchable,
                IsExportable = version.IsExportable,
                IsSensitive = version.IsSensitive,
                IsUnique = version.IsUnique
            };
    }
}
