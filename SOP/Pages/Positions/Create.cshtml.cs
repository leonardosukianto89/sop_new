using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.Pages.Positions;

[Authorize]
public sealed class CreateModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IPositionService positionService) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid? Id { get; set; }
    [BindProperty] public long ExpectedVersion { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public IReadOnlyList<Option> Companies { get; private set; } = [];
    public IReadOnlyList<DepartmentOption> Departments { get; private set; } = [];
    public bool IsEdit => Id.HasValue;
    public string Code { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanWriteAsync()) return Forbid();
        await LoadOptionsAsync();
        if (Id.HasValue)
        {
            var item = await db.Positions.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == Id.Value && !x.IsDeleted);
            if (item is null) return NotFound();
            Code = item.Code;
            ExpectedVersion = item.Version;
            Input = new InputModel
            {
                CompanyId = item.CompanyId,
                DepartmentId = item.DepartmentId,
                ReferenceCode = item.ReferenceCode,
                Name = item.Name,
                Description = item.Description,
                Level = item.Level,
                IsManagerial = item.IsManagerial,
                IsActive = item.IsActive,
                InternalNote = item.InternalNote
            };
        }
        else
        {
            Input.CompanyId = Companies.FirstOrDefault()?.Id ?? Guid.Empty;
            Input.IsActive = true;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanWriteAsync()) return Forbid();
        await LoadOptionsAsync();
        if (Id.HasValue)
        {
            var code = await db.Positions.AsNoTracking()
                .Where(x => x.Id == Id.Value && !x.IsDeleted)
                .Select(x => x.Code)
                .SingleOrDefaultAsync();
            if (code is null) return NotFound();
            Code = code;
        }
        if (!ModelState.IsValid) return Page();
        var result = Id.HasValue
            ? await positionService.UpdateAsync(
                User,
                new UpdatePositionCommand(
                    Id.Value, ExpectedVersion, Input.CompanyId, Input.DepartmentId,
                    Input.ReferenceCode, Input.Name, Input.Description, Input.Level,
                    Input.IsManagerial, Input.InternalNote, Input.IsActive))
            : await positionService.CreateAsync(
                User,
                new CreatePositionCommand(
                    Input.CompanyId, Input.DepartmentId, Input.ReferenceCode,
                    Input.Name, Input.Description, Input.Level,
                    Input.IsManagerial, Input.InternalNote, Input.IsActive));
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] = Id.HasValue
            ? "Position berhasil diperbarui."
            : "Position berhasil dibuat.";
        return RedirectToPage("/Positions/Overview", new { id = result.PositionId });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Position,
            PermissionActions.Create);

    private Task<bool> CanWriteAsync() => Id.HasValue
        ? permissionChecker.HasPermissionAsync(
            User, PermissionResources.Position, PermissionActions.Edit)
        : CanCreateAsync();

    private async Task LoadOptionsAsync()
    {
        Companies = await db.Companies.AsNoTracking()
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code + " - " + x.DisplayName))
            .ToListAsync();
        Departments = await db.Departments.AsNoTracking()
            .OrderBy(x => x.Code)
            .Select(x => new DepartmentOption(
                x.Id, x.CompanyId, x.Code + " - " + x.Name))
            .ToListAsync();
    }

    public sealed class InputModel
    {
        [Required] public Guid CompanyId { get; set; }
        public Guid? DepartmentId { get; set; }
        [MaxLength(100)] public string? ReferenceCode { get; set; }
        [Required, MaxLength(150)] public string Name { get; set; } = string.Empty;
        [MaxLength(1000)] public string? Description { get; set; }
        [Range(0, 999)] public int? Level { get; set; }
        public bool IsManagerial { get; set; }
        public bool IsActive { get; set; } = true;
        [MaxLength(1000)] public string? InternalNote { get; set; }
    }

    public sealed record Option(Guid Id, string Label);
    public sealed record DepartmentOption(Guid Id, Guid CompanyId, string Label);
}
