using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Printing;

namespace SOPDB.Printing;

public sealed partial class DocumentPrintService
{
    private async Task<PrintDocument?> QuotationAsync(Guid id, CancellationToken ct)
    {
        var h = await db.Quotations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct);
        if (h is null) return null;
        var d = Doc("quotation", id, "QUOTATION", h.Number, h.Status, DateOnly.FromDateTime(h.QuotationDate));
        d.Terms = h.TermsAndConditions;
        await PartnerAsync(d, h.CustomerId, "Kepada", ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        await TermAsync(d, h.PaymentTermId, ct);
        Field(d, "Berlaku sampai", h.ValidUntil.ToString("dd/MM/yyyy"));
        Field(d, "Revisi", h.RevisionNumber.ToString());
        var lines = await (from l in db.QuotationLines.AsNoTracking()
            join u in db.UnitsOfMeasure.AsNoTracking() on l.UnitOfMeasureId equals u.Id into units
            from u in units.DefaultIfEmpty()
            where l.QuotationId == id orderby l.LineNumber
            select new { Line = l, Uom = u == null ? "-" : u.Code }).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId,
            Join(x.Line.Description, x.Line.IsAlternative ? "Alternatif" : null),
            Qty(x.Line.Quantity), x.Uom, Money(x.Line.UnitPrice), Money(x.Line.DiscountAmount),
            Money(x.Line.TaxAmount), Money(x.Line.LineTotal))), CommercialColumns, ct);
        Totals(d, h.Subtotal, h.HeaderDiscountAmount, h.TaxAmount, 0, h.GrandTotal, headerDiscount: true);
        d.Signatures = ["Disiapkan oleh", "Disetujui oleh", "Persetujuan customer"];
        return d;
    }

    private async Task<PrintDocument?> SalesOrderAsync(Guid id, CancellationToken ct)
    {
        var h = await db.SalesOrders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct);
        if (h is null) return null;
        var d = Doc("sales-order", id, "SALES ORDER", h.Number, h.Status, DateOnly.FromDateTime(h.OrderDate), h.Notes);
        await PartnerAsync(d, h.CustomerId, "Customer", ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        await TermAsync(d, h.PaymentTermId, ct);
        var quotations = await (from link in db.SalesOrderQuotations.AsNoTracking()
            join q in db.Quotations.AsNoTracking() on link.QuotationId equals q.Id
            where link.SalesOrderId == id orderby q.Number select q.Number).ToListAsync(ct);
        if (quotations.Count == 0)
        {
            var number = await db.Quotations.AsNoTracking().Where(x => x.Id == h.QuotationId).Select(x => x.Number).SingleOrDefaultAsync(ct);
            if (number is not null) quotations.Add(number);
        }
        Field(d, "Quotation", string.Join(", ", quotations));
        var lines = await (from l in db.SalesOrderLines.AsNoTracking()
            join u in db.UnitsOfMeasure.AsNoTracking() on l.UnitOfMeasureId equals u.Id into units
            from u in units.DefaultIfEmpty()
            where l.SalesOrderId == id orderby l.LineNumber
            select new { Line = l, Uom = u == null ? "-" : u.Code }).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId, x.Line.Description,
            Qty(x.Line.Quantity), x.Uom, Money(x.Line.UnitPrice), Money(x.Line.DiscountAmount),
            Money(x.Line.TaxAmount), Money(x.Line.LineTotal))), CommercialColumns, ct);
        Totals(d, h.Subtotal, h.HeaderDiscountAmount, h.TaxAmount, 0, h.GrandTotal, headerDiscount: true);
        return d;
    }

    private async Task<PrintDocument?> DeliveryAsync(Guid id, CancellationToken ct)
    {
        var h = await db.OrderDeliveries.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("delivery-order", id, "DELIVERY ORDER / SURAT JALAN", h.Number, h.Status, h.DeliveryDate, h.Note);
        await PartnerAsync(d, h.CustomerId, "Penerima / Alamat pengiriman", ct);
        var orders = await (from link in db.SalesOrderDeliveries.AsNoTracking()
            join order in db.SalesOrders.AsNoTracking() on link.SalesOrderId equals order.Id
            where link.OrderDeliveryId == id orderby order.Number select order.Number).ToListAsync(ct);
        Field(d, "Sales Order", string.Join(", ", orders));
        var lines = await (from l in db.OrderDeliveryLines.AsNoTracking()
            join source in db.SalesOrderLines.AsNoTracking() on l.SalesOrderLineId equals source.Id into sources
            from source in sources.DefaultIfEmpty()
            join order in db.SalesOrders.AsNoTracking() on source.SalesOrderId equals order.Id into ordersForLine
            from order in ordersForLine.DefaultIfEmpty()
            join u in db.UnitsOfMeasure.AsNoTracking() on source.UnitOfMeasureId equals u.Id into units
            from u in units.DefaultIfEmpty()
            where l.OrderDeliveryId == id orderby l.LineNumber
            select new { Line = l, Description = source == null ? null : source.Description, Number = order == null ? "" : order.Number, Uom = source == null ? l.StandaloneUom ?? "-" : u == null ? "-" : u.Code }).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId, x.Description,
            Qty(x.Line.Quantity), x.Uom, x.Number)), [new("Qty", true), new("UOM"), new("Sales Order")], ct);
        d.Signatures = ["Disiapkan oleh", "Pengirim / Pengemudi", "Penerima (nama & tanggal)"];
        return d;
    }

    private async Task<PrintDocument?> GoodsIssueAsync(Guid id, CancellationToken ct)
    {
        var h = await db.SalesGoodsIssues.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("goods-issue", id, "GOODS ISSUE / PENGELUARAN BARANG", h.Number, h.Status, h.IssueDate, h.Note);
        await PartnerAsync(d, h.CustomerId, "Customer", ct);
        Field(d, "Sales Order", await db.SalesOrders.AsNoTracking().Where(x => x.Id == h.SalesOrderId).Select(x => x.Number).SingleOrDefaultAsync(ct));
        var lines = await (from l in db.SalesGoodsIssueLines.AsNoTracking()
            join w in db.Warehouses.AsNoTracking() on l.WarehouseId equals w.Id
            where l.SalesGoodsIssueId == id orderby l.LineNumber
            select new { Line = l, Warehouse = w.Code + " - " + w.Name }).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId, null,
            Qty(x.Line.Quantity), x.Line.Uom, x.Warehouse, x.Line.Shelf)),
            [new("Qty", true), new("UOM"), new("Warehouse"), new("Shelf")], ct);
        d.Signatures = ["Petugas gudang", "Pengirim", "Penerima"];
        return d;
    }

    private async Task<PrintDocument?> SalesInvoiceAsync(Guid id, CancellationToken ct)
    {
        var h = await db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("sales-invoice", id, "SALES INVOICE", h.Number, h.Status, h.InvoiceDate, h.Note);
        await BranchAsync(d, h.BranchId, ct);
        await PartnerAsync(d, h.CustomerId, "Ditagihkan kepada", ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        await TermAsync(d, h.PaymentTermId, ct);
        Field(d, "Jatuh tempo", Date(h.DueDate));
        var lines = await (from l in db.SalesInvoiceLines.AsNoTracking()
            join u in db.UnitsOfMeasure.AsNoTracking() on l.UnitOfMeasureId equals u.Id into units
            from u in units.DefaultIfEmpty()
            join order in db.SalesOrders.AsNoTracking() on l.SalesOrderId equals order.Id into orders
            from order in orders.DefaultIfEmpty()
            where l.SalesInvoiceId == id orderby l.LineNumber
            select new { Line = l, Number = order == null ? "Direct sale" : order.Number, Uom = u == null ? "-" : u.Code }).ToListAsync(ct);
        Field(d, "Sales Order", string.Join(", ", lines.Select(x => x.Number).Distinct()));
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId, Join(x.Line.Description, x.Line.Note),
            Qty(x.Line.Quantity), x.Uom, Money(x.Line.UnitPrice), Money(x.Line.DiscountAmount),
            Money(x.Line.TaxAmount), Money(x.Line.LineTotal))), CommercialColumns, ct);
        Totals(d, h.SubtotalAmount, h.DiscountAmount, h.TaxAmount, h.FreightAmount, h.TotalAmount);
        return d;
    }
}
