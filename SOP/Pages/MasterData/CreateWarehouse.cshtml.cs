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
public sealed class CreateWarehouseModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty] public WarehouseInput Input { get; set; } = new();
    public IReadOnlyList<BranchOption> Branches { get; private set; } = [];
    public string? ParentCode { get; private set; }
    public string? ParentName { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadAsync(setDefault: true)) return NotFound();
        Input.Code = await codeService.PeekCodeAsync("WAREHOUSE", "WH", 4);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        if (!await LoadAsync(setDefault: false)) return NotFound();
        Input.Code = await codeService.PeekCodeAsync("WAREHOUSE", "WH", 4);
        if (Branches.All(x => x.Id != Input.BranchId))
        {
            ModelState.AddModelError("Input.BranchId", "Branch tidak valid.");
        }
        if (!ModelState.IsValid) return Page();

        Input.Code = await codeService.NextCodeAsync("WAREHOUSE", "WH", 4);
        var warehouse = new Warehouse
        {
            BranchId = Input.BranchId,
            Code = Input.Code,
            Name = Input.Name.Trim(),
            WarehouseType = Input.WarehouseType,
            Address = Input.Address.Trim(),
            AllowNegativeStock = Input.AllowNegativeStock,
            IsDefaultReceipt = Input.IsDefaultReceipt,
            IsDefaultIssue = Input.IsDefaultIssue,
            IsActive = Input.IsActive
        };
        db.Warehouses.Add(warehouse);
        await db.SaveChangesAsync();
        await audit.WriteAsync(
            User, "CREATE", PermissionResources.Warehouse, warehouse.Id.ToString(),
            $"membuat warehouse {warehouse.Code}.");
        TempData["Success"] = $"Warehouse {warehouse.Code} berhasil ditambahkan.";

        return ParentType == "branch" && ParentId == warehouse.BranchId
            ? RedirectToPage(
                "/MasterData/Overview",
                pageHandler: null,
                routeValues: new { type = "branch", id = ParentId },
                fragment: "relation-warehouse")
            : RedirectToPage("/MasterData/Index", new { type = "warehouse" });
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Warehouse, PermissionActions.Create);

    private async Task<bool> LoadAsync(bool setDefault)
    {
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new BranchOption(x.Id, x.Code, x.Name))
            .ToListAsync();
        if (ParentType != "branch" || !ParentId.HasValue) return true;
        var parent = Branches.SingleOrDefault(x => x.Id == ParentId.Value);
        if (parent is null) return false;
        ParentCode = parent.Code;
        ParentName = parent.Name;
        if (setDefault) Input.BranchId = parent.Id;
        return true;
    }

    public sealed class WarehouseInput
    {
        public Guid BranchId { get; set; }
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nama warehouse wajib diisi.")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string WarehouseType { get; set; } = "Physical";

        [Required(ErrorMessage = "Alamat warehouse wajib diisi.")]
        [MaxLength(500)]
        public string Address { get; set; } = string.Empty;

        public bool AllowNegativeStock { get; set; }
        public bool IsDefaultReceipt { get; set; }
        public bool IsDefaultIssue { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed record BranchOption(Guid Id, string Code, string Name);
}
