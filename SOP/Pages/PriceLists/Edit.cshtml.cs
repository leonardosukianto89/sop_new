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
public sealed class EditModel(
    ApplicationDbContext db,
    IPriceListService priceListService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty] public PriceListInput Input { get; set; } = new();
    public string Code { get; private set; } = string.Empty;
    public bool CanDelete { get; private set; }
    public IReadOnlyList<SelectListItem> Currencies { get; private set; } = [];
    public IReadOnlyList<SelectListItem> Branches { get; private set; } = [];
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    public string Resource => Kind == PriceListKinds.Sales
        ? PermissionResources.SalesPriceList
        : PermissionResources.PurchasePriceList;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        if (!await CanEditAsync()) return Forbid();
        if (Kind == PriceListKinds.Sales)
        {
            var entity = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (entity is null) return NotFound();
            Bind(
                entity.Id,
                entity.Code,
                entity.Version,
                entity.ReferenceCode,
                entity.Name,
                entity.CurrencyId,
                entity.BranchId,
                entity.TaxInclusive,
                entity.IsActive,
                entity.InternalNote);
        }
        else
        {
            var entity = await db.PurchasePriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (entity is null) return NotFound();
            Bind(
                entity.Id,
                entity.Code,
                entity.Version,
                entity.ReferenceCode,
                entity.Name,
                entity.CurrencyId,
                entity.BranchId,
                entity.TaxInclusive,
                entity.IsActive,
                entity.InternalNote);
        }
        CanDelete = await permissionChecker.HasPermissionAsync(
            User,
            Resource,
            PermissionActions.Delete);
        await LoadOptionsAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(
        CancellationToken cancellationToken)
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        if (Kind.Length == 0) return NotFound();
        var result = await priceListService.SoftDeleteAsync(
            User,
            Kind,
            Input.Id,
            Input.Version,
            cancellationToken);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToPage(new { kind = Kind, id = Input.Id });
        }
        TempData["Success"] = SOP.Localization.UiText.Get("{0} {1} deleted.", SOP.Localization.UiText.Get(Title), result.Code);
        return RedirectToPage("/PriceLists/Index", new { kind = Kind });
    }

    private async Task<bool> CanEditAsync()
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        return Kind.Length > 0 &&
            await permissionChecker.HasPermissionAsync(
                User,
                Resource,
                PermissionActions.Edit);
    }

    private async Task LoadOptionsAsync()
    {
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x =>
                !x.IsDeleted &&
                (x.IsActive || x.Id == Input.CurrencyId) &&
                (Kind == PriceListKinds.Sales
                    ? x.IsSalesEnabled
                    : x.IsPurchaseEnabled))
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new SelectListItem(
                x.CurrencyCode + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive || x.Id == Input.BranchId)
            .OrderBy(x => x.Code)
            .Select(x => new SelectListItem(
                x.Code + " · " + x.Name,
                x.Id.ToString()))
            .ToListAsync();
    }

    private void Bind(
        Guid id,
        string code,
        long version,
        string? referenceCode,
        string name,
        Guid currencyId,
        Guid? branchId,
        bool taxInclusive,
        bool isActive,
        string? internalNote)
    {
        Code = code;
        Input = new PriceListInput
        {
            Id = id,
            Version = version,
            ReferenceCode = referenceCode,
            Name = name,
            CurrencyId = currencyId,
            BranchId = branchId,
            TaxInclusive = taxInclusive,
            IsActive = isActive,
            InternalNote = internalNote
        };
    }

    public sealed class PriceListInput
    {
        public Guid Id { get; set; }
        public long Version { get; set; }

        [MaxLength(100)]
        public string? ReferenceCode { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        public Guid CurrencyId { get; set; }
        public Guid? BranchId { get; set; }
        public bool TaxInclusive { get; set; }
        public bool IsActive { get; set; }

        [MaxLength(1000)]
        public string? InternalNote { get; set; }
    }
}
