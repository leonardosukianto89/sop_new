using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOP.Pages.Distribution;

// Global cross-module diagnostics are restricted to the built-in administrator.
public sealed class UtilityModel(ApplicationDbContext db, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public string Tab { get; set; } = "checks";
    [BindProperty(SupportsGet = true)] public string Preset { get; set; } = "all";
    [BindProperty(SupportsGet = true)] public DateOnly From { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30);
    [BindProperty(SupportsGet = true)] public DateOnly To { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [BindProperty(SupportsGet = true)] public Guid? ActorId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    public List<Finding> Findings { get; } = [];
    public IReadOnlyList<AuditLog> Audits { get; private set; } = [];
    public static readonly string[] Presets = ["all", "sales-cancel", "purchase-cancel", "adjustment-cancel", "receipt-cancel", "disbursement-cancel", "sales-change", "purchase-change", "receipt-input", "disbursement-input", "print", "transaction-input", "user-change"];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) || !await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted) || !await permissions.HasPermissionAsync(User, PermissionResources.Setting, PermissionActions.View)) return Forbid();
        if (From > To || !Presets.Contains(Preset) || Tab is not "checks" and not "audit") return BadRequest();
        if (Tab == "audit") await LoadAuditAsync(); else await CheckAsync();
        return Page();
    }
    private async Task LoadAuditAsync()
    {
        var start = From.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); var end = To.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var query = db.AuditLogs.AsNoTracking().Where(x => x.CreatedAt >= start && x.CreatedAt < end);
        if (ActorId.HasValue) query = query.Where(x => x.ActorUserId == ActorId);
        if (!string.IsNullOrWhiteSpace(Search)) query = query.Where(x => x.Summary.Contains(Search) || x.EntityId != null && x.EntityId.Contains(Search));
        query = Preset switch
        {
            "sales-cancel" => query.Where(x => x.Resource == "SALES_INVOICE" && x.Action.Contains("CANCEL")),
            "purchase-cancel" => query.Where(x => x.Resource == "PURCHASING" && x.Action.Contains("CANCEL")),
            "adjustment-cancel" => query.Where(x => x.Resource == "INVENTORY" && x.Action.Contains("CANCEL")),
            "receipt-cancel" or "disbursement-cancel" => query.Where(x => x.Resource == "PAYMENT" && x.Action.Contains("CANCEL")),
            "sales-change" => query.Where(x => x.Resource == "SALES_INVOICE" && x.Action == "UPDATE"),
            "purchase-change" => query.Where(x => x.Resource == "PURCHASING" && x.Action == "UPDATE"),
            "receipt-input" or "disbursement-input" => query.Where(x => x.Resource == "PAYMENT" && x.Action == "CREATE"),
            "print" => query.Where(x => x.Action == "PRINT_REQUEST"),
            "transaction-input" => query.Where(x => x.Action == "CREATE"),
            "user-change" => query.Where(x => x.Resource == "USER" && x.Action == "UPDATE"),
            _ => query
        };
        if (Preset is "receipt-input" or "receipt-cancel") query = query.Where(x => db.Payments.Any(p => p.Id.ToString() == x.EntityId && p.Direction == "Inbound"));
        if (Preset is "disbursement-input" or "disbursement-cancel") query = query.Where(x => db.Payments.Any(p => p.Id.ToString() == x.EntityId && p.Direction == "Outbound"));
        Audits = await query.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(1000).ToListAsync();
    }
    private async Task CheckAsync()
    {
        var units = await db.StockLotSerials.AsNoTracking().Where(x => x.TrackingType == "Serial").Take(50001).ToListAsync();
        if (units.Count > 50000) { Findings.Add(new("LIMIT", "Narrow the database scope before running more than 50,000 units.", "")); return; }
        var ids = units.Select(x => x.Id).ToArray();
        var identifiers = await db.StockSerialIdentifiers.AsNoTracking().Where(x => ids.Contains(x.StockLotSerialId)).ToListAsync();
        foreach (var identifier in identifiers.Where(x => x.IdentifierType == "IMEI" && (x.Value.Length != 15 || x.Value.Any(c => c is < '0' or > '9')))) Findings.Add(new("IMEI_LENGTH", "IMEI must contain 15 digits.", identifier.Value));
        foreach (var duplicate in identifiers.GroupBy(x => x.Value).Where(x => x.Count() > 1)) Findings.Add(new("IMEI_DUPLICATE", "Duplicate unit identifier.", duplicate.Key));
        foreach (var unit in units)
        {
            if (unit.Quantity is not 0 and not 1 || unit.Status is "Available" or "Service" && unit.Quantity != 1 || unit.Status is "Sold" or "ReturnedToSupplier" && unit.Quantity != 0) Findings.Add(new("UNIT_STATUS", "Unit status and quantity differ.", unit.Number));
            if (!identifiers.Any(x => x.StockLotSerialId == unit.Id)) Findings.Add(new("UNIT_IDENTIFIER", "Unit has no identifier.", unit.Number));
        }
        var stock = await db.StockBalances.AsNoTracking().ToListAsync();
        var serialProducts = await db.Products.Where(x => x.TrackingType == "Serial").Select(x => x.Id).ToListAsync();
        foreach (var balance in stock.Where(x => serialProducts.Contains(x.ProductId)))
        {
            if (units.Where(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId).Sum(x => x.Quantity) != balance.OnHandQuantity) Findings.Add(new("UNIT_COUNT", "Serial quantity differs from stock balance.", balance.ProductId + " / " + balance.WarehouseId));
            if (units.Count(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId && x.Status == "Service") > balance.QuarantineQuantity) Findings.Add(new("SERVICE_COUNT", "Service units exceed quarantined stock.", balance.ProductId + " / " + balance.WarehouseId));
        }
        var ledgers = await db.StockLedgerEntries.AsNoTracking().Where(x => x.Status == "Posted" &&
            !SOPDB.Inventory.InventoryReconciliationService.NonPhysicalMovements.Contains(x.MovementType))
            .GroupBy(x => new { x.ProductId, x.WarehouseId }).Select(x => new { x.Key.ProductId, x.Key.WarehouseId, Quantity = x.Sum(y => y.Quantity) }).ToListAsync();
        foreach (var balance in stock)
            if (balance.OnHandQuantity != ledgers.Where(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId).Sum(x => x.Quantity)) Findings.Add(new("STOCK_LEDGER", "Stock balance differs from posted ledger. Check opening balances.", balance.ProductId + " / " + balance.WarehouseId));
        var warehouses = await db.Warehouses.AsNoTracking().Select(x => new { x.Id, x.BranchId }).ToArrayAsync();
        var warehouseIds = warehouses.Select(x => x.Id).ToArray();
        var layers = await db.InventoryCostLayers.AsNoTracking().Where(x => warehouseIds.Contains(x.WarehouseId))
            .GroupBy(x => new { x.ProductId, x.WarehouseId }).Select(x => new { x.Key.ProductId, x.Key.WarehouseId,
                Quantity = x.Sum(y => y.RemainingQuantity), Value = x.Sum(y => y.RemainingQuantity * y.UnitCost),
                Anonymous = x.Sum(y => y.StockLotSerialId == null ? y.RemainingQuantity : 0) }).ToArrayAsync();
        var trackedProducts = await db.Products.Where(x => x.TrackingType == "Serial" || x.TrackingType == "Lot").Select(x => x.Id).ToArrayAsync();
        var lots = await db.StockLotSerials.AsNoTracking().Where(x => x.TrackingType == "Lot").GroupBy(x => new { x.ProductId, x.WarehouseId })
            .Select(x => new { x.Key.ProductId, x.Key.WarehouseId, Quantity = x.Sum(y => y.Quantity) }).ToArrayAsync();
        foreach (var balance in stock)
        {
            var layer = layers.SingleOrDefault(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId);
            if (balance.OnHandQuantity != (layer?.Quantity ?? 0)) Findings.Add(new("COST_QUANTITY", "Remaining valuation quantity differs from stock balance.", balance.ProductId + " / " + balance.WarehouseId));
            if (trackedProducts.Contains(balance.ProductId) && (layer?.Anonymous ?? 0) != 0) Findings.Add(new("UNALLOCATED_COST", "Tracked stock has valuation without a lot/serial allocation.", balance.ProductId + " / " + balance.WarehouseId));
            if (!serialProducts.Contains(balance.ProductId) && trackedProducts.Contains(balance.ProductId) && balance.OnHandQuantity != lots.Where(x => x.ProductId == balance.ProductId && x.WarehouseId == balance.WarehouseId).Sum(x => x.Quantity))
                Findings.Add(new("LOT_COUNT", "Lot quantity differs from stock balance.", balance.ProductId + " / " + balance.WarehouseId));
        }
        var inventoryAccount = await db.OperationalAccountMappings.Where(x => x.Role == "INVENTORY").Select(x => (Guid?)x.FinanceAccountId).SingleOrDefaultAsync();
        if (inventoryAccount.HasValue)
        {
            var branchIds = warehouses.Select(x => x.BranchId).Distinct().ToArray();
            var control = await (from line in db.JournalEntryLines.AsNoTracking() join journal in db.JournalEntries.AsNoTracking() on line.JournalEntryId equals journal.Id
                where line.FinanceAccountId == inventoryAccount && branchIds.Contains(journal.BranchId) && (journal.Status == "Posted" || journal.Status == "Reversed")
                group line by journal.BranchId into entries select new { BranchId = entries.Key, Balance = entries.Sum(x => x.BaseDebitAmount - x.BaseCreditAmount) }).ToArrayAsync();
            foreach (var branch in branchIds)
            {
                var branchWarehouses = warehouses.Where(x => x.BranchId == branch).Select(x => x.Id).ToHashSet();
                var value = decimal.Round(layers.Where(x => branchWarehouses.Contains(x.WarehouseId)).Sum(x => x.Value), 2);
                if (value != control.Where(x => x.BranchId == branch).Sum(x => x.Balance)) Findings.Add(new("INVENTORY_CONTROL", "Inventory carrying value differs from its posted GL control account.", branch.ToString()));
            }
        }
        else Findings.Add(new("INVENTORY_MAPPING", "Inventory posting account mapping is missing.", ""));
        var sales = await db.SalesInvoices.AsNoTracking().Where(x => x.Status == "Approved" || x.Status == "Posted").ToListAsync();
        foreach (var invoice in sales)
            if (!invoice.OpenItemId.HasValue || !await db.OpenItems.AnyAsync(x => x.Id == invoice.OpenItemId && x.SourceId == invoice.Id)) Findings.Add(new("SALES_OPEN_ITEM", "Approved invoice has no matching receivable.", invoice.Number));
        var purchases = await db.SupplierInvoices.AsNoTracking().Where(x => x.Status == "Approved" || x.Status == "Posted").ToListAsync();
        foreach (var invoice in purchases)
            if (!invoice.OpenItemId.HasValue || !await db.OpenItems.AnyAsync(x => x.Id == invoice.OpenItemId && x.SourceId == invoice.Id)) Findings.Add(new("PURCHASE_OPEN_ITEM", "Approved invoice has no matching payable.", invoice.Number));
        var sold = await db.StockUnitSales.AsNoTracking().Where(x => !x.IsReturned).ToListAsync();
        foreach (var sale in sold)
            if (!units.Any(x => x.Id == sale.StockLotSerialId && x.Status == "Sold" && x.Quantity == 0)) Findings.Add(new("SALE_UNIT", "Active unit sale has inconsistent unit status.", sale.Number));
        if (Findings.Count == 0) Findings.Add(new("OK", "No discrepancy found in the checked records.", ""));
    }
    public sealed record Finding(string Code, string Message, string Reference);
}
