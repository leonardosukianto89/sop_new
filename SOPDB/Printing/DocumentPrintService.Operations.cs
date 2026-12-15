using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Printing;
using SOPDB.Security;

namespace SOPDB.Printing;

public sealed partial class DocumentPrintService
{
    private async Task<PrintDocument?> PaymentAsync(ClaimsPrincipal user, Guid id, CancellationToken ct)
    {
        var h = await PaymentRecordAccess.FindAsync(db, user, id, token: ct);
        if (h is null) return null;
        var inbound = h.IsCashInbound;
        var d = Doc("payment", id, inbound ? "BUKTI PENERIMAAN PEMBAYARAN" : "BUKTI PEMBAYARAN", h.Number, h.Status, h.TransactionDate, h.Note);
        await BranchAsync(d, h.BranchId, ct);
        await PartnerAsync(d, h.BusinessPartnerId, inbound ? "Diterima dari" : "Dibayarkan kepada", ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        Field(d, "Tanggal efektif", Date(h.ValueDate));
        Field(d, "Referensi", h.ReferenceNumber);
        if (h.ReversalDate.HasValue) Field(d, "Tanggal reversal", Date(h.ReversalDate.Value));
        Field(d, "Alasan reversal", h.ReversalReason);
        Field(d, "Metode", await db.PaymentMethods.AsNoTracking().Where(x => x.Id == h.PaymentMethodId).Select(x => x.Name).SingleOrDefaultAsync(ct));
        var lines = await (from l in db.PaymentAllocations.AsNoTracking()
            join item in db.OpenItems.AsNoTracking() on l.OpenItemId equals item.Id
            where l.PaymentId == id orderby l.LineNumber
            select new { Line = l, item.Number, item.SourceNumber }).ToListAsync(ct);
        d.Columns.AddRange([new("No", true), new("Dokumen"), new("Alokasi", true), new("Diskon", true), new("Write-off", true)]);
        foreach (var x in lines)
            d.Rows.Add([x.Line.LineNumber.ToString(), Join(x.Number, x.SourceNumber), Money(x.Line.Amount), Money(x.Line.DiscountAmount), Money(x.Line.WriteOffAmount)]);
        d.Totals.Add(new("Jumlah pembayaran " + d.Currency, Money(h.Amount)));
        d.Totals.Add(new("Dialokasikan", Money(h.AppliedAmount)));
        d.Totals.Add(new("Belum dialokasikan", Money(h.UnappliedAmount)));
        d.Signatures = ["Disiapkan oleh", "Disetujui oleh", "Penerima"];
        return d;
    }

    private async Task<PrintDocument?> JournalAsync(Guid id, CancellationToken ct)
    {
        var h = await db.JournalEntries.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("general-journal", id, "BUKTI JURNAL", h.Number, h.Status, h.DocumentDate, h.Description);
        await BranchAsync(d, h.BranchId, ct);
        await CurrencyAsync(d, h.CurrencyId, ct);
        Field(d, "Tanggal posting", Date(h.PostingDate));
        Field(d, "Referensi", Join(h.SourceNumber, h.ReferenceNumber));
        var lines = await (from l in db.JournalEntryLines.AsNoTracking()
            join account in db.FinanceAccounts.AsNoTracking() on l.FinanceAccountId equals account.Id
            where l.JournalEntryId == id orderby l.LineNumber
            select new { Line = l, account.AccountNumber, account.Name }).ToListAsync(ct);
        var baseCurrency = await db.Companies.AsNoTracking().Where(x => !x.IsDeleted && x.IsActive)
            .Select(x => (Guid?)x.BaseCurrencyId).FirstOrDefaultAsync(ct);
        var currency = await db.Currencies.AsNoTracking().Where(x => x.Id == baseCurrency).Select(x => x.CurrencyCode).SingleOrDefaultAsync(ct);
        d.Columns.AddRange([new("No", true), new("Akun"), new("Deskripsi"), new("Debit (" + currency + ")", true), new("Kredit (" + currency + ")", true)]);
        foreach (var x in lines)
            d.Rows.Add([x.Line.LineNumber.ToString(), Join(x.AccountNumber, x.Name), x.Line.Description ?? "", Money(x.Line.BaseDebitAmount), Money(x.Line.BaseCreditAmount)]);
        d.Totals.Add(new("Total debit " + currency, Money(h.TotalDebit)));
        d.Totals.Add(new("Total kredit " + currency, Money(h.TotalCredit)));
        return d;
    }

    private async Task<PrintDocument?> TransferAsync(Guid id, CancellationToken ct)
    {
        var h = await db.InventoryTransfers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("transfer", id, "TRANSFER BARANG", h.Number, h.Status, h.TransferDate, h.Note);
        Field(d, "Warehouse asal", await WarehouseAsync(h.SourceWarehouseId, ct));
        Field(d, "Warehouse tujuan", await WarehouseAsync(h.DestinationWarehouseId, ct));
        var lines = await db.InventoryTransferLines.AsNoTracking().Where(x => x.InventoryTransferId == id).OrderBy(x => x.LineNumber).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.LineNumber, x.ProductId, null,
            Qty(x.RequestedQuantity), Qty(x.ShippedQuantity), Qty(x.ReceivedQuantity), x.Uom)),
            [new("Diminta", true), new("Dikirim", true), new("Diterima", true), new("UOM")], ct);
        d.Signatures = ["Gudang pengirim", "Pengangkut", "Gudang penerima"];
        return d;
    }

    private async Task<PrintDocument?> AdjustmentAsync(Guid id, CancellationToken ct)
    {
        var h = await db.InventoryAdjustments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("adjustment", id, "PENYESUAIAN STOK", h.Number, h.Status, h.AdjustmentDate, h.Note);
        Field(d, "Warehouse", await WarehouseAsync(h.WarehouseId, ct));
        Field(d, "Jenis", h.AdjustmentType);
        Field(d, "Alasan", await db.InventoryAdjustmentReasons.AsNoTracking().Where(x => x.Id == h.ReasonId).Select(x => x.Name).SingleOrDefaultAsync(ct));
        var lines = await (from l in db.InventoryAdjustmentLines.AsNoTracking()
            join lot in db.StockLotSerials.AsNoTracking() on l.StockLotSerialId equals lot.Id into lots
            from lot in lots.DefaultIfEmpty()
            where l.InventoryAdjustmentId == id orderby l.LineNumber
            select new { Line = l, Lot = lot == null ? "-" : lot.Number }).ToListAsync(ct);
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId, null,
            x.Lot, Qty(x.Line.SystemQuantity), Qty(x.Line.AdjustedQuantity), Qty(x.Line.VarianceQuantity))),
            [new("Lot / Serial"), new("Qty sistem", true), new("Qty disesuaikan", true), new("Selisih", true)], ct);
        return d;
    }

    private async Task<PrintDocument?> StockCountAsync(Guid id, CancellationToken ct)
    {
        var h = await db.InventoryStockCounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return null;
        var d = Doc("stock-count", id, "STOCK COUNT / STOCK OPNAME", h.Number, h.Status, h.CountDate);
        Field(d, "Warehouse", await WarehouseAsync(h.WarehouseId, ct));
        Field(d, "Jenis penghitungan", h.CountType);
        var lines = await (from l in db.InventoryStockCountLines.AsNoTracking()
            join lot in db.StockLotSerials.AsNoTracking() on l.StockLotSerialId equals lot.Id into lots
            from lot in lots.DefaultIfEmpty()
            where l.InventoryStockCountId == id orderby l.LineNumber
            select new { Line = l, Lot = lot == null ? "-" : lot.Number }).ToListAsync(ct);
        var blind = h.IsBlindCount && h.Status != "Posted";
        Field(d, "Metode", blind ? "Blind count" : "Standard count");
        await ItemsAsync(d, lines.Select(x => new ItemRow(x.Line.LineNumber, x.Line.ProductId, null,
            x.Lot, blind ? "" : Qty(x.Line.SystemQuantity), h.Status == "Draft" ? "" : Qty(x.Line.CountedQuantity),
            blind || h.Status == "Draft" ? "" : Qty(x.Line.VarianceQuantity))),
            [new("Lot / Serial"), new("Qty sistem", true), new("Qty dihitung", true), new("Selisih", true)], ct);
        d.Signatures = ["Petugas hitung", "Diperiksa oleh", "Disetujui oleh"];
        return d;
    }

    private async Task<PrintDocument?> WorkOrderAsync(ClaimsPrincipal user, Guid id, CancellationToken ct)
    {
        var h = await db.WorkOrders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct);
        if (h is null) return null;
        var d = Doc("work-order", id, "WORK ORDER / PERINTAH KERJA", h.Number, h.Status, DateOnly.FromDateTime(h.CreatedAt), Join(h.Description, h.CompletionNote));
        await BranchAsync(d, h.BranchId, ct);
        var serviceCase = await db.ServiceCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == h.ServiceCaseId && !x.IsDeleted, ct);
        if (serviceCase is not null) await PartnerAsync(d, serviceCase.BusinessPartnerId, "Customer", ct);
        Field(d, "Pekerjaan", h.Subject);
        Field(d, "Lokasi layanan", h.ServiceAddress);
        Field(d, "Jenis pekerjaan", h.WorkType);
        Field(d, "Prioritas", h.Priority);
        Field(d, "Mulai dijadwalkan", h.ScheduledStart?.ToString("dd/MM/yyyy HH:mm"));
        Field(d, "Selesai dijadwalkan", h.ScheduledEnd?.ToString("dd/MM/yyyy HH:mm"));
        Field(d, "Koordinator", await db.Users.AsNoTracking().Where(x => x.Id == h.OwnerUserId).Select(x => x.FullName).SingleOrDefaultAsync(ct));
        if (await permissionChecker.HasPermissionAsync(user, PermissionResources.WorkOrderLineItem, PermissionActions.View))
        {
            var lines = await db.WorkOrderLineItems.AsNoTracking().Where(x => x.WorkOrderId == id && !x.IsDeleted).OrderBy(x => x.LineNumber).ToListAsync(ct);
            await ItemsAsync(d, lines.Select(x => new ItemRow(x.LineNumber, x.ProductId, x.Description,
                x.ItemType, Qty(x.PlannedQuantity), Qty(x.ActualQuantity), x.Uom, x.OutcomeNote ?? "")),
                [new("Jenis"), new("Rencana qty", true), new("Aktual qty", true), new("UOM"), new("Hasil")], ct);
        }
        d.Signatures = ["Koordinator", "Pelaksana", "Customer"];
        return d;
    }
}
