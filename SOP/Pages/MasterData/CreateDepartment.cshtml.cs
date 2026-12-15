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
public sealed class CreateDepartmentModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty] public DepartmentInput Input { get; set; } = new();
    public IReadOnlyList<CompanyOption> Companies { get; private set; } = [];
    public IReadOnlyList<BranchOption> Branches { get; private set; } = [];
    public string? ParentCode { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadAsync(setDefault: true)) return NotFound();
        Input.Code = await codeService.PeekCodeAsync("DEPARTMENT", "DP", 4);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadAsync(setDefault: false)) return NotFound();
        Input.Code = await codeService.PeekCodeAsync("DEPARTMENT", "DP", 4);
        if (Companies.All(x => x.Id != Input.CompanyId))
        {
            ModelState.AddModelError("Input.CompanyId", "Company tidak valid.");
        }
        if (Input.BranchId.HasValue &&
            Branches.All(x =>
                x.Id != Input.BranchId.Value ||
                x.CompanyId != Input.CompanyId))
        {
            ModelState.AddModelError(
                "Input.BranchId",
                "Branch harus berada pada company yang dipilih.");
        }
        if (!ModelState.IsValid) return Page();

        Input.Code = await codeService.NextCodeAsync("DEPARTMENT", "DP", 4);
        var department = new Department
        {
            CompanyId = Input.CompanyId,
            BranchId = Input.BranchId,
            Code = Input.Code,
            Name = Input.Name.Trim(),
            InternalNote = Input.InternalNote?.Trim(),
            IsActive = Input.IsActive
        };
        db.Departments.Add(department);
        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Department, department.Id.ToString(),
            $"membuat department {department.Code}.");
        TempData["Success"] = $"Department {department.Code} berhasil ditambahkan.";

        if (ParentType == "company" && ParentId == department.CompanyId)
        {
            return RedirectToPage(
                "/MasterData/Overview",
                pageHandler: null,
                routeValues: new { type = "company", id = ParentId },
                fragment: "relation-department");
        }
        if (ParentType == "branch" && ParentId == department.BranchId)
        {
            return RedirectToPage(
                "/MasterData/Overview",
                pageHandler: null,
                routeValues: new { type = "branch", id = ParentId },
                fragment: "relation-department");
        }
        return RedirectToPage("/MasterData/Index", new { type = "department" });
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Department, PermissionActions.Create);

    private async Task<bool> LoadAsync(bool setDefault)
    {
        Companies = await db.Companies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new CompanyOption(x.Id, x.Code, x.DisplayName))
            .ToListAsync();
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new BranchOption(x.Id, x.CompanyId, x.Code, x.Name))
            .ToListAsync();

        if (!ParentId.HasValue)
        {
            if (setDefault && Companies.Count == 1) Input.CompanyId = Companies[0].Id;
            return true;
        }
        if (ParentType == "company")
        {
            var company = Companies.SingleOrDefault(x => x.Id == ParentId.Value);
            if (company is null) return false;
            ParentCode = company.Code;
            if (setDefault) Input.CompanyId = company.Id;
            return true;
        }
        if (ParentType == "branch")
        {
            var branch = Branches.SingleOrDefault(x => x.Id == ParentId.Value);
            if (branch is null) return false;
            ParentCode = branch.Code;
            if (setDefault)
            {
                Input.CompanyId = branch.CompanyId;
                Input.BranchId = branch.Id;
            }
            return true;
        }
        return true;
    }

    public sealed class DepartmentInput
    {
        public Guid CompanyId { get; set; }
        public Guid? BranchId { get; set; }
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama department wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? InternalNote { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed record CompanyOption(Guid Id, string Code, string Name);
    public sealed record BranchOption(Guid Id, Guid CompanyId, string Code, string Name);
}
