using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Printing;

namespace SOPDB.Printing;

public sealed partial class DocumentPrintService
{
    private async Task<PrintDocument?> PurchaseRequestAsync(Guid id, CancellationToken ct)
    {
        var h = await db.PurchaseRequests.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("purchase-request", id, "PURCHASE REQUEST", h.Number, h.Status, h.RequestDate, h.Note);
        await BranchAsync(d, h.BranchId, ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        Field(d, "Diperlukan tanggal", Date(h.RequiredDate));
        Field(d, "Pemohon", await db.Users.AsNoTracking().Where(x => x.Id == h.RequesterUserId).Select(x => x.FullName).SingleOrDefaultAsync(ct));
        Field(d, "Departemen", await db.Departments.AsNoTracking().Where(x => x.Id == h.DepartmentId).Select(x => x.Name).SingleOrDefaultAsync(ct));
        var lines = await db.PurchaseRequestLines.AsNoTracking().Where(x => x.PurchaseRequestId == id).OrderBy(x => x.LineNumber).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.LineNumber, x.ProductId, x.Note,
            Qty(x.RequestedQuantity), x.Uom, x.NeedType, Date(x.RequiredDate), Money(x.EstimatedUnitPrice), Money(x.EstimatedLineTotal))),
            [new("Qty", true), new("UOM"), new("Kebutuhan"), new("Diperlukan"), new("Est. harga", true), new("Est. jumlah", true)], ct);
        d.Totals.Add(new("Estimasi total " + d.Currency, Money(h.EstimatedTotal)));
        d.Signatures = ["Pemohon", "Kepala departemen", "Disetujui oleh"];
        return d;
    }

    private async Task<PrintDocument?> PurchaseOrderAsync(Guid id, CancellationToken ct)
    {
        var h = await db.PurchaseOrders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("purchase-order", id, "PURCHASE ORDER", h.Number, h.Status, h.OrderDate, h.Note);
        await BranchAsync(d, h.BranchId, ct);
        await PartnerAsync(d, h.SupplierId, "Supplier", ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        await TermAsync(d, h.PaymentTermId, ct);
        Field(d, "Diperlukan tanggal", Date(h.RequiredDate));
        Field(d, "Warehouse tujuan", await WarehouseAsync(h.WarehouseId, ct));
        Field(d, "Revisi", h.RevisionNo.ToString());
        var lines = await db.PurchaseOrderLines.AsNoTracking().Where(x => x.PurchaseOrderId == id).OrderBy(x => x.LineNumber).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.LineNumber, x.ProductId, x.Note,
            Qty(x.OrderedQuantity), x.Uom, Money(x.UnitPrice), Money(x.DiscountAmount), Money(x.TaxAmount), Money(x.LineTotal))), CommercialColumns, ct);
        Totals(d, h.SubtotalAmount + h.DiscountAmount, h.DiscountAmount, h.TaxAmount, h.FreightAmount, h.TotalAmount);
        d.Signatures = ["Purchasing", "Disetujui oleh", "Konfirmasi supplier"];
        return d;
    }

    private async Task<PrintDocument?> GoodsReceiptAsync(Guid id, CancellationToken ct)
    {
        var h = await db.PurchaseReceipts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("goods-receipt", id, "GOODS RECEIPT / PENERIMAAN BARANG", h.Number, h.Status, h.ReceiptDate, h.Note);
        await BranchAsync(d, h.BranchId, ct);
        await PartnerAsync(d, h.SupplierId, "Supplier", ct);
        Field(d, "Purchase Order", await db.PurchaseOrders.AsNoTracking().Where(x => x.Id == h.PurchaseOrderId).Select(x => x.Number).SingleOrDefaultAsync(ct));
        Field(d, "Warehouse", await WarehouseAsync(h.WarehouseId, ct));
        var lines = await db.PurchaseReceiptLines.AsNoTracking().Where(x => x.PurchaseReceiptId == id).OrderBy(x => x.LineNumber).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.LineNumber, x.ProductId, x.Note,
            Qty(x.ReceivedQuantity), Qty(x.AcceptedQuantity), Qty(x.RejectedQuantity), x.Uom, x.Shelf ?? "-")),
            [new("Diterima", true), new("Diterima baik", true), new("Ditolak", true), new("UOM"), new("Shelf")], ct);
        d.Signatures = ["Pengirim", "Petugas gudang", "Diperiksa oleh"];
        return d;
    }

    private async Task<PrintDocument?> SupplierInvoiceAsync(Guid id, CancellationToken ct)
    {
        var h = await db.SupplierInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("supplier-invoice", id, "SUPPLIER INVOICE", h.Number, h.Status, h.InvoiceDate, h.Note);
        await BranchAsync(d, h.BranchId, ct);
        await PartnerAsync(d, h.SupplierId, "Supplier", ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        Field(d, "Nomor invoice supplier", h.SupplierInvoiceNumber);
        Field(d, "Jatuh tempo", Date(h.DueDate));
        Field(d, "Purchase Order", await db.PurchaseOrders.AsNoTracking().Where(x => x.Id == h.PurchaseOrderId).Select(x => x.Number).SingleOrDefaultAsync(ct));
        var lines = await db.SupplierInvoiceLines.AsNoTracking().Where(x => x.SupplierInvoiceId == id).OrderBy(x => x.LineNumber).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.LineNumber, x.ProductId, x.Note,
            Qty(x.Quantity), x.Uom, Money(x.UnitPrice), Money(x.TaxAmount), Money(x.LineTotal))),
            [new("Qty", true), new("UOM"), new("Harga", true), new("Pajak", true), new("Jumlah", true)], ct);
        Totals(d, h.SubtotalAmount, 0, h.TaxAmount, h.FreightAmount, h.TotalAmount);
        return d;
    }
}
