using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Inventory;

namespace SOP.Pages.MasterData;

[Authorize]
public sealed class AssignWarehouseProductModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    AuditService audit) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? ParentType { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ParentId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? ProductId { get; set; }
    [BindProperty] public AssignmentInput Input { get; set; } = new();

    public IReadOnlyList<OptionItem> Warehouses { get; private set; } = [];
    public IReadOnlyList<OptionItem> Products { get; private set; } = [];
    public string Heading { get; private set; } = "Atur Product & Shelf";
    public string? FixedWarehouseLabel { get; private set; }
    public string? FixedProductLabel { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanAssignAsync()) return Forbid();
        ParentType = ParentType?.Trim().ToLowerInvariant();

        if (ParentType == "warehouse" && ParentId.HasValue)
        {
            var warehouse = await db.Warehouses.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == ParentId && x.IsActive);
            if (warehouse is null) return NotFound();
            Heading = SOP.Localization.UiText.Get("Configure Product & Shelf {0}", warehouse.Code);
            FixedWarehouseLabel = $"{warehouse.Code} · {warehouse.Name}";
            Input.WarehouseId = warehouse.Id;
            Input.ReturnType = "warehouse";
            Input.ReturnId = warehouse.Id;
        }
        else if (ParentType == "product" && ParentId.HasValue)
        {
            var product = await db.Products.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == ParentId && x.IsActive && x.IsInventoryItem);
            if (product is null) return NotFound();
            Heading = SOP.Localization.UiText.Get("Configure Warehouse & Shelf {0}", product.Code);
            FixedProductLabel = $"{product.Code} · {product.Name}";
            Input.ProductId = product.Id;
            Input.ReturnType = "product";
            Input.ReturnId = product.Id;
        }
        else
        {
            return NotFound();
        }

        await LoadOptionsAsync();
        if (ParentType == "warehouse" && ProductId.HasValue)
        {
            if (!Products.Any(x => x.Id == ProductId.Value)) return NotFound();
            Input.ProductId = ProductId.Value;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await CanAssignAsync()) return Forbid();
        var warehouse = await db.Warehouses
            .SingleOrDefaultAsync(x =>
                x.Id == Input.WarehouseId && x.IsActive,
                cancellationToken);
        var product = await db.Products
            .SingleOrDefaultAsync(x =>
                x.Id == Input.ProductId && x.IsActive && x.IsInventoryItem,
                cancellationToken);
        if (warehouse is null)
            ModelState.AddModelError(nameof(Input.WarehouseId), "Warehouse aktif wajib dipilih.");
        if (product is null)
            ModelState.AddModelError(nameof(Input.ProductId), "Product inventory aktif wajib dipilih.");
        Input.Shelf = Input.Shelf?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(Input.Shelf))
            ModelState.AddModelError(nameof(Input.Shelf), "Shelf wajib diisi.");

        if (!ModelState.IsValid)
        {
            await RestoreLabelsAsync();
            await LoadOptionsAsync();
            return Page();
        }

        var location = await db.WarehouseProductLocations
            .SingleOrDefaultAsync(x =>
                x.WarehouseId == Input.WarehouseId &&
                x.ProductId == Input.ProductId,
                cancellationToken);
        var before = location is null
            ? null
            : new
            {
                location.WarehouseId,
                location.ProductId,
                location.Shelf,
                location.IsDefaultReceipt,
                location.IsDefaultIssue,
                location.IsActive,
                location.Version
            };
        var now = DateTime.UtcNow;
        var actorId = Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
                ? parsed
                : (Guid?)null;
        if (location is null)
        {
            location = new WarehouseProductLocation
            {
                WarehouseId = Input.WarehouseId,
                ProductId = Input.ProductId,
                Shelf = Input.Shelf,
                IsDefaultReceipt = Input.IsDefaultReceipt,
                IsDefaultIssue = Input.IsDefaultIssue,
                IsActive = Input.IsActive,
                CreatedAt = now,
                UpdatedAt = now,
                UpdatedBy = actorId
            };
            db.WarehouseProductLocations.Add(location);
        }
        else
        {
            location.Shelf = Input.Shelf;
            location.IsDefaultReceipt = Input.IsDefaultReceipt;
            location.IsDefaultIssue = Input.IsDefaultIssue;
            location.IsActive = Input.IsActive;
            location.UpdatedAt = now;
            location.UpdatedBy = actorId;
            location.Version++;
        }

        await db.SaveChangesAsync(cancellationToken);
        var after = new
        {
            location.Id,
            location.WarehouseId,
            location.ProductId,
            location.Shelf,
            location.IsDefaultReceipt,
            location.IsDefaultIssue,
            location.IsActive,
            location.Version
        };
        var summary = $"Lokasi {product!.Code} di {warehouse!.Code} diperbarui: shelf {location.Shelf}.";
        await audit.WriteAsync(
            User, before is null ? "CREATE" : "UPDATE",
            PermissionResources.Warehouse, warehouse.Id.ToString(), summary,
            before, after, cancellationToken: cancellationToken);
        await audit.WriteAsync(
            User, before is null ? "CREATE" : "UPDATE",
            PermissionResources.Product, product.Id.ToString(), summary,
            before, after, cancellationToken: cancellationToken);

        TempData["Success"] = summary;
        var returnType = Input.ReturnType is "product" ? "product" : "warehouse";
        var returnId = Input.ReturnId ??
            (returnType == "product" ? product.Id : warehouse.Id);
        return RedirectToPage(
            "/MasterData/Overview",
            null,
            new { type = returnType, id = returnId },
            "relation-product-location");
    }

    private async Task RestoreLabelsAsync()
    {
        if (Input.ReturnType == "warehouse")
        {
            var warehouse = await db.Warehouses.AsNoTracking()
                .Where(x => x.Id == Input.ReturnId)
                .Select(x => new { x.Code, x.Name })
                .SingleOrDefaultAsync();
            FixedWarehouseLabel = warehouse is null
                ? null
                : $"{warehouse.Code} · {warehouse.Name}";
        }
        else if (Input.ReturnType == "product")
        {
            var product = await db.Products.AsNoTracking()
                .Where(x => x.Id == Input.ReturnId)
                .Select(x => new { x.Code, x.Name })
                .SingleOrDefaultAsync();
            FixedProductLabel = product is null
                ? null
                : $"{product.Code} · {product.Name}";
        }
    }

    private async Task LoadOptionsAsync()
    {
        Warehouses = await db.Warehouses.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, x.Name))
            .ToListAsync();
        Products = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.IsInventoryItem)
            .OrderBy(x => x.Code)
            .Select(x => new OptionItem(x.Id, x.Code, x.Name))
            .ToListAsync();
    }

    private async Task<bool> CanAssignAsync() =>
        await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Warehouse, PermissionActions.Edit) &&
        await permissionChecker.HasPermissionAsync(
            User, PermissionResources.Product, PermissionActions.View);

    public sealed class AssignmentInput
    {
        [Required] public Guid WarehouseId { get; set; }
        [Required] public Guid ProductId { get; set; }

        [Required, MaxLength(100)]
        public string? Shelf { get; set; }

        public bool IsDefaultReceipt { get; set; } = true;
        public bool IsDefaultIssue { get; set; } = true;
        public bool IsActive { get; set; } = true;

        [MaxLength(20)] public string? ReturnType { get; set; }
        public Guid? ReturnId { get; set; }
    }

    public sealed record OptionItem(Guid Id, string Code, string Name);
}
