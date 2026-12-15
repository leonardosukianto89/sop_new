using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.BusinessPartnerGroups;

[Authorize]
public sealed class EditModel(
    ApplicationDbContext db,
    IBusinessPartnerGroupService service,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public GroupInput Input { get; set; } = new();
    public IReadOnlyList<OptionItem> SalesPriceLists { get; private set; } = [];
    public IReadOnlyList<OptionItem> PurchasePriceLists { get; private set; } = [];
    public IReadOnlyList<OptionItem> PaymentTerms { get; private set; } = [];
    public bool CanDelete { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanEditAsync()) return Forbid();
        var group = await db.BusinessPartnerGroups.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
        if (group is null) return NotFound();
        await BindAsync(group);
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        CancellationToken cancellationToken)
    {
        var result = await service.SoftDeleteAsync(
            User,
            Input.Id,
            Input.Version,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { id = Input.Id });
        }

        TempData["Success"] =
            $"Business Partner Group {result.Code} berhasil diarsipkan.";
        return RedirectToPage(
            "/MasterData/Index",
            new { type = "business-partner-group" });
    }

    private Task<bool> CanEditAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.BusinessPartnerGroup,
            PermissionActions.Edit);

    private async Task BindAsync(BusinessPartnerGroup group)
    {
        Input = new GroupInput
        {
            Id = group.Id,
            Version = group.Version,
            Code = group.Code,
            GroupKind = group.GroupKind,
            ReferenceCode = group.ReferenceCode,
            Name = group.Name,
            SalesPriceListId = group.SalesPriceListId,
            PurchasePriceListId = group.PurchasePriceListId,
            PaymentTermId = group.PaymentTermId,
            IsActive = group.IsActive,
            InternalNote = group.InternalNote
        };
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.BusinessPartnerGroup,
            PermissionActions.Delete);
        await LoadOptionsAsync();
    }

    private async Task LoadOptionsAsync()
    {
        SalesPriceLists = await db.SalesPriceLists.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, x.Name))
            .ToListAsync();
        PurchasePriceLists = await db.PurchasePriceLists.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, x.Name))
            .ToListAsync();
        PaymentTerms = await db.PaymentTerms.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, $"{x.Name} · {x.AppliesTo}"))
            .ToListAsync();
    }

    public sealed class GroupInput
    {
        public Guid Id { get; set; }
        public long Version { get; set; }
        public string Code { get; set; } = string.Empty;
        public string GroupKind { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        public Guid? SalesPriceListId { get; set; }
        public Guid? PurchasePriceListId { get; set; }
        public Guid? PaymentTermId { get; set; }
        public bool IsActive { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }
    }

    public sealed record OptionItem(Guid Id, string Code, string Name);
}
