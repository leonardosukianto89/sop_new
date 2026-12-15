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
public sealed class CreateVersionModel(
    ApplicationDbContext db,
    IPriceListService priceListService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    [BindProperty(SupportsGet = true)] public Guid PriceListId { get; set; }
    [BindProperty] public VersionInput Input { get; set; } = new();
    public string PriceListCode { get; private set; } = string.Empty;
    public string PriceListName { get; private set; } = string.Empty;
    public IReadOnlyList<SelectListItem> SourceVersions { get; private set; } = [];
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    private string Resource => Kind == PriceListKinds.Sales
        ? PermissionResources.SalesPriceList
        : PermissionResources.PurchasePriceList;

    public async Task<IActionResult> OnGetAsync(Guid? sourceVersionId)
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadHeaderAndSourcesAsync()) return NotFound();
        Input.ValidFrom = DateOnly.FromDateTime(DateTime.Today);
        Input.ValidTo = DateOnly.MaxValue;
        Input.SourceVersionId = sourceVersionId;
        if (sourceVersionId.HasValue)
        {
            if (Kind == PriceListKinds.Sales)
            {
                var source = await db.SalesPriceListVersions.AsNoTracking()
                    .SingleOrDefaultAsync(x =>
                        x.Id == sourceVersionId.Value &&
                        x.SalesPriceListId == PriceListId &&
                        x.Status != PriceListVersionStatuses.Draft);
                if (source is null) return NotFound();
                Input.ValidFrom = source.ValidFrom;
                Input.ValidTo = source.ValidTo;
            }
            else
            {
                var source = await db.PurchasePriceListVersions.AsNoTracking()
                    .SingleOrDefaultAsync(x =>
                        x.Id == sourceVersionId.Value &&
                        x.PurchasePriceListId == PriceListId &&
                        x.Status != PriceListVersionStatuses.Draft);
                if (source is null) return NotFound();
                Input.ValidFrom = source.ValidFrom;
                Input.ValidTo = source.ValidTo;
            }
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        CancellationToken cancellationToken)
    {
        if (!await CanEditAsync()) return Forbid();
        if (!await LoadHeaderAndSourcesAsync()) return NotFound();
        if (Input.ValidFrom > Input.ValidTo)
        {
            ModelState.AddModelError(
                "Input.ValidTo",
                "Valid To tidak boleh sebelum Valid From.");
        }
        if (!ModelState.IsValid) return Page();

        var result = await priceListService.CreateVersionAsync(
            User,
            new CreatePriceListVersionCommand(
                Kind,
                PriceListId,
                Input.ValidFrom,
                Input.ValidTo,
                Input.SourceVersionId),
            cancellationToken);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return Page();
        }
        TempData["Success"] =
            $"Draft {PriceListCode} {result.Code} berhasil dibuat.";
        return RedirectToPage(
            "/PriceLists/Version",
            new { kind = Kind, id = result.EntityId });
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

    private async Task<bool> LoadHeaderAndSourcesAsync()
    {
        if (Kind == PriceListKinds.Sales)
        {
            var header = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == PriceListId &&
                    x.IsActive &&
                    !x.IsDeleted);
            if (header is null) return false;
            PriceListCode = header.Code;
            PriceListName = header.Name;
            SourceVersions = await db.SalesPriceListVersions.AsNoTracking()
                .Where(x =>
                    x.SalesPriceListId == PriceListId &&
                    x.Status != PriceListVersionStatuses.Draft)
                .OrderByDescending(x => x.VersionNo)
                .Select(x => new SelectListItem(
                    "V" + x.VersionNo + " · " + x.Status + " · " +
                    x.ValidFrom + " – " + x.ValidTo,
                    x.Id.ToString()))
                .ToListAsync();
        }
        else
        {
            var header = await db.PurchasePriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == PriceListId &&
                    x.IsActive &&
                    !x.IsDeleted);
            if (header is null) return false;
            PriceListCode = header.Code;
            PriceListName = header.Name;
            SourceVersions = await db.PurchasePriceListVersions.AsNoTracking()
                .Where(x =>
                    x.PurchasePriceListId == PriceListId &&
                    x.Status != PriceListVersionStatuses.Draft)
                .OrderByDescending(x => x.VersionNo)
                .Select(x => new SelectListItem(
                    "V" + x.VersionNo + " · " + x.Status + " · " +
                    x.ValidFrom + " – " + x.ValidTo,
                    x.Id.ToString()))
                .ToListAsync();
        }
        return true;
    }

    public sealed class VersionInput
    {
        [DataType(DataType.Date)]
        public DateOnly ValidFrom { get; set; }

        [DataType(DataType.Date)]
        public DateOnly ValidTo { get; set; } = DateOnly.MaxValue;

        public Guid? SourceVersionId { get; set; }
    }
}
