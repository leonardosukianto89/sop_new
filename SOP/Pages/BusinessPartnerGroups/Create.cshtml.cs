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
public sealed class CreateModel(
    ApplicationDbContext db,
    IBusinessPartnerGroupService service,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public GroupInput Input { get; set; } = new();
    public IReadOnlyList<OptionItem> SalesPriceLists { get; private set; } = [];
    public IReadOnlyList<OptionItem> PurchasePriceLists { get; private set; } = [];
    public IReadOnlyList<OptionItem> PaymentTerms { get; private set; } = [];
    public IReadOnlyList<string> GroupKinds => BusinessPartnerGroupKinds.All;

    public async Task<IActionResult> OnGetAsync(string? kind)
    {
        if (!await CanCreateAsync()) return Forbid();
        Input.GroupKind = BusinessPartnerGroupKinds.IsValid(kind)
            ? kind!
            : BusinessPartnerGroupKinds.Customer;
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (Input.GroupKind == BusinessPartnerGroupKinds.Customer)
        {
            Input.PurchasePriceListId = null;
        }
        else if (Input.GroupKind == BusinessPartnerGroupKinds.Supplier)
        {
            Input.SalesPriceListId = null;
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync();
            return Page();
        }

        var result = await service.CreateAsync(
            User,
            new CreateBusinessPartnerGroupCommand(
                Input.GroupKind,
                Input.ReferenceCode,
                Input.Name,
                Input.SalesPriceListId,
                Input.PurchasePriceListId,
                Input.PaymentTermId,
                Input.InternalNote),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error ?? "Business Partner Group gagal dibuat.");
            await LoadOptionsAsync();
            return Page();
        }

        TempData["Success"] =
            $"Business Partner Group {result.Code} berhasil dibuat.";
        return RedirectToPage(
            "/MasterData/Overview",
            new
            {
                type = "business-partner-group",
                id = result.EntityId
            });
    }

    private Task<bool> CanCreateAsync() =>
        permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.BusinessPartnerGroup,
            PermissionActions.Create);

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
        [Required, MaxLength(20)]
        public string GroupKind { get; set; } = BusinessPartnerGroupKinds.Customer;

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        public Guid? SalesPriceListId { get; set; }
        public Guid? PurchasePriceListId { get; set; }
        public Guid? PaymentTermId { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }
    }

    public sealed record OptionItem(Guid Id, string Code, string Name);
}
