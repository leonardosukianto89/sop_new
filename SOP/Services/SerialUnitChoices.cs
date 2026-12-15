using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using System.Security.Claims;

namespace SOP.Services;

public sealed record SerialChoiceSet(bool Required, IReadOnlyList<SelectListItem> Items);
public static class SerialUnitChoices
{
    public static async Task<SerialChoiceSet> ForPurchaseLineAsync(ApplicationDbContext db, Guid lineId)
    {
        var source = await (from line in db.PurchaseOrderLines.AsNoTracking() join order in db.PurchaseOrders.AsNoTracking() on line.PurchaseOrderId equals order.Id join product in db.Products.AsNoTracking() on line.ProductId equals product.Id where line.Id == lineId select new { line.ProductId, product.TrackingType }).SingleOrDefaultAsync();
        if (source?.TrackingType != "Serial") return new(false, []);
        var items = await (from unit in db.StockLotSerials.AsNoTracking() join received in db.PurchaseReceiptLines on unit.PurchaseReceiptLineId equals received.Id
            where received.PurchaseOrderLineId == lineId && unit.ProductId == source.ProductId && !db.StockUnitEvents.Any(e => e.StockLotSerialId == unit.Id && e.SourceType == "SupplierInvoice" && e.EventType == "Invoice" && db.SupplierInvoices.Any(i => i.Id == e.SourceId && i.Status != "Cancelled"))
            orderby unit.Number select new SelectListItem(unit.Number + " · " + unit.Condition, unit.Id.ToString())).ToListAsync();
        return new(true, items);
    }
    public static async Task<SerialChoiceSet> ForLineAsync(ApplicationDbContext db, Guid lineId, bool invoicing, ClaimsPrincipal? principal = null)
    {
        var source = await (from line in db.SalesOrderLines.AsNoTracking() join order in db.SalesOrders.AsNoTracking() on line.SalesOrderId equals order.Id
            join product in db.Products.AsNoTracking() on line.ProductId equals product.Id
            where line.Id == lineId select new { line.ProductId, line.WarehouseId, product.TrackingType, order.CreatedBy }).SingleOrDefaultAsync();
        if (source?.TrackingType != "Serial") return new(false, []);
        if (!invoicing && principal is not null)
        {
            var warehouse = await db.Warehouses.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == source.WarehouseId && x.IsActive);
            if (warehouse is null || !await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.SalesOrder,
                    PermissionActions.Edit, warehouse.BranchId, warehouse.Id, source.CreatedBy)) return new(true, []);
        }
        var stock = !invoicing && principal is not null ? db.StockLotSerials.IgnoreQueryFilters().AsNoTracking() : db.StockLotSerials.AsNoTracking();
        var items = invoicing
            ? await db.StockUnitSales.AsNoTracking().Where(x => x.SalesOrderLineId == lineId && x.SalesInvoiceLineId == null && !x.IsReturned)
                .Select(x => new SelectListItem(x.Number + " · " + x.Condition, x.StockLotSerialId.ToString())).ToListAsync()
            : await stock.Where(x => x.ProductId == source.ProductId && x.WarehouseId == source.WarehouseId && x.Quantity == 1 && x.Status == "Available")
                .OrderBy(x => x.Number).Select(x => new SelectListItem(x.Number + " · " + x.Condition, x.Id.ToString())).ToListAsync();
        return new(true, items);
    }
}
