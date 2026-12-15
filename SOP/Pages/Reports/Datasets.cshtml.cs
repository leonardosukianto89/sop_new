using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;

namespace SOP.Pages.Reports;

public sealed class DatasetsModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty] public string Name { get; set; } = "";
    [BindProperty] public string Relation { get; set; } = "";
    public List<CustomReportDatasets.Relation> Options { get; } = [];
    public IReadOnlyList<SOPMODEL.Entities.SystemSetting> Datasets { get; private set; } = [];

    private async Task<bool> LoadAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Reporting, PermissionActions.Create)) return false;
        foreach (var relation in CustomReportDatasets.Relations)
            if (await CustomReportDatasets.CanReadAsync(db, User, relation)) Options.Add(relation);
        var codes = Options.Select(x => x.Code).ToArray();
        Datasets = await db.SystemSettings.AsNoTracking().Where(x => x.Module == CustomReportDatasets.Module &&
            x.IsSystem && codes.Contains(x.Value)).OrderBy(x => x.Label).ToListAsync();
        return true;
    }

    public async Task<IActionResult> OnGetAsync() => await LoadAsync() ? Page() : Forbid();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync()) return Forbid();
        var name = Name.Trim();
        if (!Options.Any(x => x.Code == Relation) || name.Length is < 1 or > 150)
            ModelState.AddModelError("", "Isi nama dataset dan pilih relasi yang tersedia.");
        if (!ModelState.IsValid) return Page();

        var dataset = new SOPMODEL.Entities.SystemSetting
        {
            Module = CustomReportDatasets.Module, SettingKey = "DS-" + Guid.NewGuid().ToString("N"),
            Label = name, Value = Relation, IsSystem = true, IsCritical = true, Scope = "Global"
        };
        db.SystemSettings.Add(dataset);
        await db.SaveChangesAsync();
        return RedirectToPage("Create", new { dataset = dataset.SettingKey });
    }
}
