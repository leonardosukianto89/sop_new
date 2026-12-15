using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Distribution;

namespace SOP.Pages.Distribution;

[Authorize]
public sealed class ReferencesModel(ApplicationDbContext db, IPermissionChecker permissions, IDistributionMasterService service) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } = "Province";
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty] public DistributionReference Input { get; set; } = new();
    public IReadOnlyList<DistributionReference> Items { get; private set; } = [];
    public IReadOnlyList<Option> Parents { get; private set; } = [];
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Users { get; private set; } = [];
    public IReadOnlyList<Option> Brands { get; private set; } = [];
    public bool CanSave { get; private set; }
    public string Label => DistributionReferenceKinds.Label(Kind);
    public async Task<IActionResult> OnGetAsync() => await LoadAsync(true) ? Page() : Forbid();
    public async Task<IActionResult> OnPostAsync()
    {
        if (!await LoadAsync(false)) return Forbid();
        if (ModelState.IsValid)
        {
            var result = await service.SaveReferenceAsync(Id, Input.Version, Kind, Input.Code, Input.Name, Input.ParentId, Input.BranchId, Input.UserId, Input.BrandId, Input.CanSell, Input.CanTransfer, Input.IsActive, Input.Note, User);
            if (result.Succeeded) return RedirectToPage(new { kind = Kind });
            ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        }
        return Page();
    }
    private async Task<bool> LoadAsync(bool loadItem)
    {
        if (!DistributionReferenceKinds.All.Contains(Kind)) return false;
        var resource = DistributionMasterService.ReferenceResource(Kind);
        if (!await permissions.HasPermissionAsync(User, resource, PermissionActions.View)) return false;
        CanSave = await permissions.HasPermissionAsync(User, resource, Id.HasValue ? PermissionActions.Edit : PermissionActions.Create);
        Items = await db.DistributionReferences.AsNoTracking().Where(x => x.Kind == Kind).OrderBy(x => x.Code).ToListAsync();
        if (loadItem && Id.HasValue) Input = Items.SingleOrDefault(x => x.Id == Id) ?? new();
        var parentKind = Kind == "City" ? "Province" : Kind == "Area" ? "City" : Kind;
        Parents = await db.DistributionReferences.AsNoTracking().Where(x => x.Kind == parentKind && x.IsActive && x.Id != Id).OrderBy(x => x.Code).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToListAsync();
        Branches = await db.Branches.AsNoTracking().Where(x => x.IsActive).Select(x => new Option(x.Id, x.Code + " · " + x.Name)).ToListAsync();
        if (Kind == "Salesperson" && await permissions.HasPermissionAsync(User, PermissionResources.User, PermissionActions.View))
            Users = await db.Users.AsNoTracking().Where(x => !x.IsDeleted).Select(x => new Option(x.Id, x.UserName ?? x.FullName)).ToListAsync();
        Brands = await db.ProductBrands.AsNoTracking().Where(x => x.IsActive).Select(x => new Option(x.Id, x.Name)).ToListAsync();
        return true;
    }
    public sealed record Option(Guid Id, string Label);
}
