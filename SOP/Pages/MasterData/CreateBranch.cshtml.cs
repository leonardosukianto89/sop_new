using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Core;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class CreateBranchModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string ParentType { get; set; } = "company";
    [BindProperty(SupportsGet = true)] public Guid ParentId { get; set; }
    [BindProperty] public BranchInput Input { get; set; } = new();
    public string CompanyCode { get; private set; } = string.Empty;
    public string CompanyName { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadCompanyAsync(ParentId)) return NotFound();
        Input.CompanyId = ParentId;
        Input.Code = await codeService.PeekCodeAsync("BRANCH", "BR", 4);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        ParentId = Input.CompanyId;
        if (!await LoadCompanyAsync(ParentId)) return NotFound();
        Input.Code = await codeService.PeekCodeAsync("BRANCH", "BR", 4);
        if (Input.IsActive && Input.IsHeadOffice &&
            await db.Branches.AnyAsync(x =>
                x.CompanyId == ParentId && x.IsHeadOffice && x.IsActive))
        {
            ModelState.AddModelError(
                "Input.IsHeadOffice",
                "Company sudah mempunyai head office aktif.");
        }
        if (!Branch.ValidCoordinates(Input.Latitude, Input.Longitude))
            ModelState.AddModelError("Input.Latitude", "Isi latitude dan longitude yang valid, atau kosongkan keduanya.");
        if (!ModelState.IsValid) return Page();

        Input.Code = await codeService.NextCodeAsync("BRANCH", "BR", 4);
        var branch = new Branch
        {
            CompanyId = ParentId,
            Code = Input.Code,
            Name = Input.Name.Trim(),
            Address = Input.Address.Trim(),
            Phone = Input.Phone?.Trim(),
            Email = Input.Email?.Trim(),
            Latitude = Input.Latitude,
            Longitude = Input.Longitude,
            IsHeadOffice = Input.IsHeadOffice,
            IsActive = Input.IsActive
        };
        db.Branches.Add(branch);
        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Branch, branch.Id.ToString(),
            $"membuat branch {branch.Code} untuk company {CompanyCode}.");
        TempData["Success"] = $"Branch {branch.Code} berhasil ditambahkan.";
        return RedirectToPage(
            "/MasterData/Overview",
            pageHandler: null,
            routeValues: new { type = "company", id = ParentId },
            fragment: "relation-branch");
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Branch, PermissionActions.Create);

    private async Task<bool> LoadCompanyAsync(Guid id)
    {
        var company = await db.Companies.AsNoTracking()
            .Where(x => x.Id == id && x.IsActive && !x.IsDeleted)
            .Select(x => new { x.Code, x.DisplayName })
            .SingleOrDefaultAsync();
        if (company is null) return false;
        CompanyCode = company.Code;
        CompanyName = company.DisplayName;
        return true;
    }

    public sealed class BranchInput
    {
        public Guid CompanyId { get; set; }
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama branch wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Alamat branch wajib diisi.")]
        [MaxLength(500)]
        public string Address { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Phone { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }

        [EmailAddress(ErrorMessage = "Format email tidak valid.")]
        [MaxLength(254)]
        public string? Email { get; set; }

        public bool IsHeadOffice { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
