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
public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IFormConfigurationService formService) : PageModel
{
    [BindProperty] public FormInput Input { get; set; } = new();
    public IReadOnlyList<string> Resources => PermissionResources.All
        .Where(x =>
            x != PermissionResources.Dashboard &&
            x != PermissionResources.CustomField &&
            x != PermissionResources.FormConfiguration)
        .OrderBy(x => x)
        .ToList();
    public IReadOnlyList<FieldOption> Fields { get; private set; } = [];
    public bool IsEdit => Input.VersionId.HasValue;

    public async Task<IActionResult> OnGetAsync(Guid? versionId)
    {
        if (versionId.HasValue)
        {
            if (!await CanAsync(PermissionActions.Edit)) return Forbid();
            var item = await (
                from version in db.FormVersions.AsNoTracking()
                join definition in db.FormDefinitions.AsNoTracking()
                    on version.FormDefinitionId equals definition.Id
                where version.Id == versionId &&
                      version.Status == FormVersionStatuses.Draft
                select new { definition, version })
                .SingleOrDefaultAsync();
            if (item is null) return NotFound();
            Input = new FormInput
            {
                DefinitionId = item.definition.Id,
                VersionId = item.version.Id,
                ExpectedVersion = item.version.Version,
                Name = item.definition.Name,
                Resource = item.definition.Resource,
                Context = item.definition.Context,
                LayoutJson = item.version.LayoutJson
            };
        }
        else
        {
            if (!await CanAsync(PermissionActions.Create)) return Forbid();
            Input.LayoutJson =
                """{"components":[{"id":"overview","type":"Tab","title":"Overview","order":1,"widthDesktop":12,"widthTablet":12,"condition":{}}]}""";
        }
        await LoadFieldsAsync();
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
        await LoadFieldsAsync();
        if (!ModelState.IsValid) return Page();
        var result = Input.VersionId.HasValue
            ? await formService.UpdateDraftAsync(
                User,
                Input.VersionId.Value,
                Input.ExpectedVersion,
                Input.LayoutJson)
            : await formService.CreateAsync(
                User,
                new CreateFormDefinitionCommand(
                    Input.Name,
                    Input.Resource,
                    Input.Context,
                    Input.LayoutJson));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] = Input.VersionId.HasValue
            ? "Draft Form berhasil diperbarui."
            : "Form berhasil dibuat sebagai Draft.";
        return RedirectToPage(
            "/FormConfigurations/Overview",
            new
            {
                id = result.DefinitionId,
                versionId = result.VersionId
            });
    }

    private async Task LoadFieldsAsync()
    {
        Fields = await db.FieldDefinitions.AsNoTracking()
            .Where(x => x.IsActive && x.SupportsForm)
            .OrderBy(x => x.Resource)
            .ThenBy(x => x.DefaultFormOrder)
            .Select(x => new FieldOption(
                x.Resource,
                x.FieldKey,
                x.Name,
                x.DataType,
                x.IsRequiredSystem))
            .ToListAsync();
    }

    private Task<bool> CanAsync(string action) =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.FormConfiguration,
            action);

    public sealed class FormInput
    {
        public Guid? DefinitionId { get; set; }
        public Guid? VersionId { get; set; }
        public long ExpectedVersion { get; set; }
        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;
        [Required, MaxLength(50)]
        public string Resource { get; set; } = PermissionResources.Company;
        [Required, MaxLength(20)]
        public string Context { get; set; } = FormContexts.All;
        [Required]
        public string LayoutJson { get; set; } =
            """{"components":[]}""";
    }

    public sealed record FieldOption(
        string Resource,
        string Key,
        string Label,
        string DataType,
        bool Required);
}
