using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PriceLists;

[Authorize]
public sealed class CreateModel(
    ApplicationDbContext db,
    IPriceListService priceListService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty] public PriceListInput Input { get; set; } = new();
    public IReadOnlyList<SelectListItem> Currencies { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Branches { get; private set; } = [];
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        ApplyParentDefaults();
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanCreateAsync()) return Forbid();
        if (Input.CurrencyId == Guid.Empty)
        {
            ModelState.AddModelError(
                "Input.CurrencyId",
                "Currency wajib dipilih.");
        }
        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync();
            return Page();
        }
        var result = await priceListService.CreateAsync(
            User,
            new CreatePriceListCommand(
                Kind,
                Input.ReferenceCode,
                Input.Name,
                Input.CurrencyId,
                Input.BranchId,
                Input.TaxInclusive,
                Input.InternalNote),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadOptionsAsync();
            return Page();
        }
        TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} created.", SOP.Localization.UiText.Get(Title), result.Code);
        return RedirectToPage(
            "/PriceLists/Overview",
            new { kind = Kind, id = result.EntityId });
    }

    private async Task<bool> CanCreateAsync()
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        if (Kind.Length == 0) return false;
        return await permissionChecker.HasPermissionAsync(
            User,
            Resource(),
            PermissionActions.Create);
    }

    private async Task LoadOptionsAsync()
    {
        var currencies = await db.Currencies.AsNoTracking()
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                (Kind == PriceListKinds.Sales
                    ? x.IsSalesEnabled
                    : x.IsPurchaseEnabled))
            .OrderBy(x => x.CurrencyCode)
            .ToListAsync();
        Currencies = currencies.Select(x => new SelectListItem(
            $"{x.CurrencyCode} · {x.Name}",
            x.Id.ToString()))
            .ToList();
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
    }

    private void ApplyParentDefaults()
    {
        if (!ParentId.HasValue) return;
        var parentType = ParentType?.Trim().ToLowerInvariant();
        if (parentType == "currency")
        {
            Input.CurrencyId = ParentId.Value;
        }
        else if (parentType == "branch")
        {
            Input.BranchId = ParentId.Value;
        }
    }

    private string Resource() =>
        Kind == PriceListKinds.Sales
            ? PermissionResources.SalesPriceList
            : PermissionResources.PurchasePriceList;

    public sealed class PriceListInput
    {
        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        public Guid CurrencyId { get; set; }
        public Guid? BranchId { get; set; }
        public bool TaxInclusive { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }
    }
}
