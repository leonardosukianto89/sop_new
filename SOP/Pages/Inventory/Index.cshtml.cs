using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using System.Security.Claims;

namespace SOP.Pages.Inventory;

public sealed class IndexModel(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    UiPreferenceService preferences) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Type { get; set; } = "stock";
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string? CreateLabel { get; private set; }
    public int PageSize { get; private set; }
    public IReadOnlyList<InventoryRow> Items { get; private set; } = [];
    public bool CanReconcile { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await permissionChecker.HasPermissionAsync(
                User, PermissionResources.Inventory, PermissionActions.View))
        {
            return Forbid();
        }
        Type = Normalize(Type);
        CanReconcile = Type == "reservation" && Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) &&
            await db.Users.AnyAsync(x => x.Id == userId && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active);
        PageSize = await preferences.GetListPageSizeAsync();
        (Title, Description, CreateLabel) = Definition(Type);
        Items = Type switch
        {
            "lot-serial" => await (
                from lot in db.StockLotSerials.AsNoTracking()
                join product in db.Products.AsNoTracking() on lot.ProductId equals product.Id
                join warehouse in db.Warehouses.AsNoTracking() on lot.WarehouseId equals warehouse.Id
                orderby lot.Number
                select new InventoryRow(
                    lot.Id, lot.Number, product.Code + " · " + product.Name,
                    lot.TrackingType, lot.Status,
                    warehouse.Code + " · Qty " + lot.Quantity))
                .ToListAsync(),
            "ledger" => await (
                from entry in db.StockLedgerEntries.AsNoTracking()
                join product in db.Products.AsNoTracking() on entry.ProductId equals product.Id
                join warehouse in db.Warehouses.AsNoTracking() on entry.WarehouseId equals warehouse.Id
                orderby entry.PostedAt descending
                select new InventoryRow(
                    entry.Id, entry.SourceNumber, product.Code + " · " + product.Name,
                    entry.MovementType, entry.Status,
                    warehouse.Code + " · Shelf " + (entry.Shelf ?? "-") +
                    " · Qty " + entry.Quantity))
                .ToListAsync(),
            "reservation" => await (
                from reservation in db.InventoryReservations.AsNoTracking()
                join product in db.Products.AsNoTracking() on reservation.ProductId equals product.Id
                join warehouse in db.Warehouses.AsNoTracking() on reservation.WarehouseId equals warehouse.Id
                orderby reservation.Number
                select new InventoryRow(
                    reservation.Id, reservation.Number, product.Code + " · " + product.Name,
                    reservation.SourceType, reservation.Status,
                    warehouse.Code + " · " + reservation.ReservedQuantity + "/" + reservation.RequestedQuantity))
                .ToListAsync(),
            "transfer" => await (
                from transfer in db.InventoryTransfers.AsNoTracking()
                join source in db.Warehouses.AsNoTracking() on transfer.SourceWarehouseId equals source.Id
                join destination in db.Warehouses.AsNoTracking() on transfer.DestinationWarehouseId equals destination.Id
                where transfer.Status != "Cancelled"
                orderby transfer.Number
                select new InventoryRow(
                    transfer.Id, transfer.Number, source.Code + " → " + destination.Code,
                    "Transfer", transfer.Status,
                    transfer.TransferDate.ToString()))
                .ToListAsync(),
            "adjustment" => await (
                from adjustment in db.InventoryAdjustments.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking() on adjustment.WarehouseId equals warehouse.Id
                join reason in db.InventoryAdjustmentReasons.AsNoTracking() on adjustment.ReasonId equals reason.Id
                where adjustment.Status != "Cancelled"
                orderby adjustment.Number
                select new InventoryRow(
                    adjustment.Id, adjustment.Number, warehouse.Code + " · " + reason.Name,
                    adjustment.AdjustmentType, adjustment.Status,
                    adjustment.AdjustmentDate.ToString()))
                .ToListAsync(),
            "adjustment-reason" => await db.InventoryAdjustmentReasons.AsNoTracking()
                .Where(x => x.IsActive).OrderBy(x => x.Code)
                .Select(x => new InventoryRow(
                    x.Id, x.Code, x.Name, x.AllowedType, "Aktif",
                    (x.RequiresApproval ? "Approval" : "Tanpa approval") +
                    (x.RequiresAttachment ? " · Lampiran wajib" : "")))
                .ToListAsync(),
            "stock-count" => await (
                from count in db.InventoryStockCounts.AsNoTracking()
                join warehouse in db.Warehouses.AsNoTracking() on count.WarehouseId equals warehouse.Id
                where count.Status != "Cancelled"
                orderby count.Number
                select new InventoryRow(
                    count.Id, count.Number, warehouse.Code + " · " + warehouse.Name,
                    count.CountType, count.Status,
                    count.FreezePolicy + (count.IsBlindCount ? " · Blind" : "")))
                .ToListAsync(),
            "reorder" => await (
                from policy in db.ReorderPolicies.AsNoTracking()
                join product in db.Products.AsNoTracking() on policy.ProductId equals product.Id
                join warehouse in db.Warehouses.AsNoTracking() on policy.WarehouseId equals warehouse.Id
                where policy.IsActive
                orderby product.Code, warehouse.Code
                select new InventoryRow(
                    policy.Id, product.Code + "/" + warehouse.Code,
                    product.Name, policy.Method, "Aktif",
                    "ROP " + policy.ReorderPoint + " · Min " + policy.MinimumQuantity + " · Max " + policy.MaximumQuantity))
                .ToListAsync(),
            _ => await (
                from balance in db.StockBalances.AsNoTracking()
                join product in db.Products.AsNoTracking() on balance.ProductId equals product.Id
                join warehouse in db.Warehouses.AsNoTracking() on balance.WarehouseId equals warehouse.Id
                orderby product.Code, warehouse.Code
                select new InventoryRow(
                    balance.Id, product.Code + "/" + warehouse.Code,
                    product.Name, warehouse.Name, "Aktif",
                    "Shelf " + (balance.Shelf ?? "-") +
                    " · On hand " + balance.OnHandQuantity +
                    " · Available " + (balance.OnHandQuantity - balance.ReservedQuantity -
                        balance.QuarantineQuantity - balance.BlockedQuantity)))
                .ToListAsync()
        };
        return Page();
    }

    public Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User, PermissionResources.Inventory, PermissionActions.Create);

    private static (string Title, string Description, string? CreateLabel) Definition(string type) => type switch
    {
        "lot-serial" => ("Lot & Serial", "Identitas lot, serial, IMEI, status, dan lokasi unit.", null),
        "ledger" => ("Stock Ledger", "Pergerakan stok append-only dan sumber dokumennya.", null),
        "reservation" => ("Reservation", "Alokasi stok untuk source document tanpa movement.", "Tambah Reservation"),
        "transfer" => ("Inventory Transfer", "Transfer antar-warehouse dengan line dan lifecycle.", "Tambah Transfer"),
        "adjustment" => ("Inventory Adjustment", "Koreksi quantity/status/value dengan reason.", "Tambah Adjustment"),
        "adjustment-reason" => ("Adjustment Reason", "Master alasan dan kebijakan adjustment.", "Tambah Adjustment Reason"),
        "stock-count" => ("Stock Count", "Full, cycle, atau spot count per warehouse.", "Tambah Stock Count"),
        "reorder" => ("Reorder Policy", "Kebijakan replenishment Product–Warehouse.", "Tambah Reorder Policy"),
        _ => ("Stock Balance", "Saldo on-hand, reserved, available, in-transit, quarantine, dan blocked.", null)
    };

    private static string Normalize(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "lot-serial" => "lot-serial", "ledger" => "ledger",
        "reservation" => "reservation", "transfer" => "transfer",
        "adjustment" => "adjustment", "adjustment-reason" => "adjustment-reason",
        "stock-count" => "stock-count", "reorder" => "reorder", _ => "stock"
    };

    public sealed record InventoryRow(
        Guid Id, string Code, string Name, string Category, string Status, string Summary);
}
