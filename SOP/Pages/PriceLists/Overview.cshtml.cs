using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOP.Pages.PriceLists;

[Authorize]
public sealed class OverviewModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Kind { get; set; } =
        PriceListKinds.Sales;
    public Guid Id { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public bool CanEdit { get; private set; }
    public bool CanAddVersion { get; private set; }
    public int PageSize { get; private set; }
    public IReadOnlyList<Field> Fields { get; private set; } = [];
    public IReadOnlyList<VersionRow> Versions { get; private set; } = [];
    public IReadOnlyList<AuditRow> Audits { get; private set; } = [];
    public string Title => Kind == PriceListKinds.Sales
        ? "Sales Price List"
        : "Purchase Price List";
    public string Resource => Kind == PriceListKinds.Sales
        ? PermissionResources.SalesPriceList
        : PermissionResources.PurchasePriceList;

    public async Task<IActionResult> OnGetAsync(Guid id)
    {
        Kind = PriceListService.NormalizeKind(Kind) ?? string.Empty;
        if (Kind.Length == 0) return NotFound();
        if (!await permissionChecker.HasPermissionAsync(
                User,
                Resource,
                PermissionActions.View))
        {
            return Forbid();
        }
        Id = id;
        PageSize = await preferences.GetListPageSizeAsync();
        CanEdit = await permissionChecker.HasPermissionAsync(
            User,
            Resource,
            PermissionActions.Edit);
        CanAddVersion = CanEdit;

        if (Kind == PriceListKinds.Sales)
        {
            var data = await (
                from priceList in db.SalesPriceLists.AsNoTracking()
                join currency in db.Currencies.AsNoTracking()
                    on priceList.CurrencyId equals currency.Id
                join branchOptional in db.Branches.AsNoTracking()
                    on priceList.BranchId equals branchOptional.Id
                    into branchJoin
                from branch in branchJoin.DefaultIfEmpty()
                where priceList.Id == id && !priceList.IsDeleted
                select new
                {
                    PriceList = priceList,
                    Currency = currency,
                    Branch = branch
                })
                .SingleOrDefaultAsync();
            if (data is null) return NotFound();
            Code = data.PriceList.Code;
            Name = data.PriceList.Name;
            IsActive = data.PriceList.IsActive;
            Fields = HeaderFields(
                data.PriceList.ReferenceCode,
                data.Currency.Id,
                $"{data.Currency.Code} · {data.Currency.CurrencyCode} · {data.Currency.Name}",
                data.Branch?.Id,
                data.Branch is null
                    ? "Global · seluruh branch"
                    : $"{data.Branch.Code} · {data.Branch.Name}",
                data.PriceList.TaxInclusive,
                data.PriceList.IsActive,
                data.PriceList.InternalNote,
                data.PriceList.CreatedAt,
                data.PriceList.UpdatedAt,
                data.PriceList.Version);
            var versions = await db.SalesPriceListVersions.AsNoTracking()
                .Where(x => x.SalesPriceListId == id)
                .OrderByDescending(x => x.VersionNo)
                .ToListAsync();
            var itemCounts = await db.SalesPriceListItems.AsNoTracking()
                .Where(x => versions.Select(v => v.Id)
                    .Contains(x.SalesPriceListVersionId))
                .GroupBy(x => x.SalesPriceListVersionId)
                .Select(x => new { Id = x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.Id, x => x.Count);
            Versions = versions.Select(x => new VersionRow(
                x.Id,
                x.VersionNo,
                x.ValidFrom,
                x.ValidTo,
                x.Status,
                x.SupersedesVersionId,
                x.SupersedesVersionId.HasValue
                    ? versions.SingleOrDefault(v =>
                        v.Id == x.SupersedesVersionId)?.VersionNo
                    : null,
                itemCounts.GetValueOrDefault(x.Id),
                x.PublishedAt,
                x.Version))
                .ToList();
            await LoadAuditsAsync(
                versions.Select(x => x.Id),
                await db.SalesPriceListItems.AsNoTracking()
                    .Where(x => versions.Select(v => v.Id)
                        .Contains(x.SalesPriceListVersionId))
                    .Select(x => x.Id)
                    .ToListAsync());
        }
        else
        {
            var data = await (
                from priceList in db.PurchasePriceLists.AsNoTracking()
                join currency in db.Currencies.AsNoTracking()
                    on priceList.CurrencyId equals currency.Id
                join branchOptional in db.Branches.AsNoTracking()
                    on priceList.BranchId equals branchOptional.Id
                    into branchJoin
                from branch in branchJoin.DefaultIfEmpty()
                where priceList.Id == id && !priceList.IsDeleted
                select new
                {
                    PriceList = priceList,
                    Currency = currency,
                    Branch = branch
                })
                .SingleOrDefaultAsync();
            if (data is null) return NotFound();
            Code = data.PriceList.Code;
            Name = data.PriceList.Name;
            IsActive = data.PriceList.IsActive;
            Fields = HeaderFields(
                data.PriceList.ReferenceCode,
                data.Currency.Id,
                $"{data.Currency.Code} · {data.Currency.CurrencyCode} · {data.Currency.Name}",
                data.Branch?.Id,
                data.Branch is null
                    ? "Global · seluruh branch"
                    : $"{data.Branch.Code} · {data.Branch.Name}",
                data.PriceList.TaxInclusive,
                data.PriceList.IsActive,
                data.PriceList.InternalNote,
                data.PriceList.CreatedAt,
                data.PriceList.UpdatedAt,
                data.PriceList.Version);
            var versions = await db.PurchasePriceListVersions.AsNoTracking()
                .Where(x => x.PurchasePriceListId == id)
                .OrderByDescending(x => x.VersionNo)
                .ToListAsync();
            var itemCounts = await db.PurchasePriceListItems.AsNoTracking()
                .Where(x => versions.Select(v => v.Id)
                    .Contains(x.PurchasePriceListVersionId))
                .GroupBy(x => x.PurchasePriceListVersionId)
                .Select(x => new { Id = x.Key, Count = x.Count() })
                .ToDictionaryAsync(x => x.Id, x => x.Count);
            Versions = versions.Select(x => new VersionRow(
                x.Id,
                x.VersionNo,
                x.ValidFrom,
                x.ValidTo,
                x.Status,
                x.SupersedesVersionId,
                x.SupersedesVersionId.HasValue
                    ? versions.SingleOrDefault(v =>
                        v.Id == x.SupersedesVersionId)?.VersionNo
                    : null,
                itemCounts.GetValueOrDefault(x.Id),
                x.PublishedAt,
                x.Version))
                .ToList();
            await LoadAuditsAsync(
                versions.Select(x => x.Id),
                await db.PurchasePriceListItems.AsNoTracking()
                    .Where(x => versions.Select(v => v.Id)
                        .Contains(x.PurchasePriceListVersionId))
                    .Select(x => x.Id)
                    .ToListAsync());
        }
        return Page();
    }

    private IReadOnlyList<Field> HeaderFields(
        string? referenceCode,
        Guid currencyId,
        string currencyLabel,
        Guid? branchId,
        string branchLabel,
        bool taxInclusive,
        bool isActive,
        string? internalNote,
        DateTime createdAt,
        DateTime updatedAt,
        long version) =>
    [
        FieldValue("Kode referensi", referenceCode),
        new Field(
            "Currency",
            currencyLabel,
            "/MasterData/Overview",
            "currency",
            currencyId),
        new Field(
            "Scope",
            branchLabel,
            branchId.HasValue ? "/MasterData/Overview" : null,
            branchId.HasValue ? "branch" : null,
            branchId),
        FieldValue(
            "Tax mode",
            taxInclusive ? "Tax Inclusive" : "Tax Exclusive"),
        FieldValue("Status", isActive ? "Aktif" : "Nonaktif"),
        FieldValue("Catatan internal", internalNote),
        FieldValue(
            "Dibuat",
            createdAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss")),
        FieldValue(
            "Diperbarui",
            updatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss")),
        FieldValue("Concurrency version", version)
    ];

    private async Task LoadAuditsAsync(
        IEnumerable<Guid> versionIds,
        IEnumerable<Guid> itemIds)
    {
        var ids = versionIds.Append(Id)
            .Concat(itemIds)
            .Select(x => x.ToString())
            .ToArray();
        Audits = await db.AuditLogs.AsNoTracking()
            .Where(x => x.Resource == Resource &&
                x.EntityId != null &&
                ids.Contains(x.EntityId))
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .Select(x => new AuditRow(
                x.Action,
                x.Summary,
                x.ActorName,
                x.CreatedAt))
            .ToListAsync();
    }

    private static Field FieldValue(string label, object? value) =>
        new(label, value?.ToString() ?? "-");

    public sealed record Field(
        string Label,
        string Value,
        string? TargetPage = null,
        string? TargetType = null,
        Guid? TargetId = null);

    public sealed record VersionRow(
        Guid Id,
        int VersionNo,
        DateOnly ValidFrom,
        DateOnly ValidTo,
        string Status,
        Guid? SupersedesVersionId,
        int? SupersedesVersionNo,
        int ItemCount,
        DateTime? PublishedAt,
        long Version);

    public sealed record AuditRow(
        string Action,
        string Summary,
        string Actor,
        DateTime CreatedAt);
}
