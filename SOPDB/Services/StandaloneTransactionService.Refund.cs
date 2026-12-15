using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Security;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Services;

public sealed partial class StandaloneTransactionService
{
    private async Task<DocumentFlowResult> RefundAsync(StandaloneTransactionCommand c, Guid actor, Guid branch,
        Guid? company, string hash, ClaimsPrincipal user, CancellationToken token)
    {
        if (!await RecordScopeGuard.AllowsAsync(db, user, PermissionResources.Purchasing, PermissionActions.Create, branch, token: token))
            return Fail("Cabang refund tidak diizinkan.");
        var ids = c.Lines.Select(x => x.InvoiceLineId ?? Guid.Empty).ToArray();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length) return Fail("Pilih baris invoice yang berbeda untuk setiap koreksi.");
        var sources = await (from line in db.SupplierInvoiceLines.AsNoTracking()
            join invoice in db.SupplierInvoices.AsNoTracking() on line.SupplierInvoiceId equals invoice.Id
            where ids.Contains(line.Id) && invoice.SupplierId == c.PartnerId && invoice.BranchId == branch &&
                invoice.CompanyId == company && invoice.CurrencyId == c.CurrencyId && invoice.InvoiceDate <= c.Date &&
                (invoice.Status == SupplierInvoiceStatuses.Approved || invoice.Status == SupplierInvoiceStatuses.Posted)
            select line).ToDictionaryAsync(x => x.Id, token);
        if (sources.Count != ids.Length) return Fail("Pilih invoice disetujui dengan supplier, cabang, dan mata uang yang sama serta tanggal yang sesuai.");
        var claims = await db.SupplierRefundLines.Where(x => ids.Contains(x.SupplierInvoiceLineId))
            .GroupBy(x => x.SupplierInvoiceLineId).Select(x => new { Id = x.Key, Quantity = x.Sum(y => y.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Quantity, token);
        var digits = Math.Clamp(await db.Currencies.Where(x => x.Id == c.CurrencyId).Select(x => x.MinorUnitDigits).SingleAsync(token), 0, 4);
        var rows = new List<SupplierRefundLine>();
        foreach (var row in c.Lines) {
            var source = sources[row.InvoiceLineId!.Value];
            if (source.ProductId != row.ProductId || row.Quantity + claims.GetValueOrDefault(source.Id) > source.Quantity || row.UnitPrice >= source.UnitPrice ||
                row.TaxAmount != 0 || row.RejectedQuantity != 0 || !string.IsNullOrWhiteSpace(row.SerialNumbers) || !string.IsNullOrWhiteSpace(row.LotNumber))
                return Fail("Koreksi harus sesuai produk invoice, harga baru lebih rendah, dan kuantitas belum pernah diklaim. Refund ini mengoreksi harga sebelum pajak.");
            // A receipt-based claim and an invoice-based claim must not claim the
            // same received units a second time.
            if (source.PurchaseReceiptLineId.HasValue && await db.SupplierRefunds.AnyAsync(x => x.PurchaseReceiptLineId == source.PurchaseReceiptLineId, token))
                return Fail("Penerimaan baris invoice ini sudah memiliki klaim refund. Gunakan klaim yang ada.");
            var amount = decimal.Round(row.Quantity * (source.UnitPrice - row.UnitPrice), digits, MidpointRounding.AwayFromZero);
            if (amount <= 0) return Fail("Nilai selisih harga harus positif setelah pembulatan.");
            rows.Add(new SupplierRefundLine { SupplierRefundId = c.RequestId, SupplierInvoiceLineId = source.Id, Quantity = row.Quantity,
                OriginalUnitPrice = source.UnitPrice, NewUnitPrice = row.UnitPrice, Amount = amount });
        }
        var refund = new SupplierRefund { Id = c.RequestId, CompanyId = company, BranchId = branch, SupplierId = c.PartnerId, CurrencyId = c.CurrencyId,
            Number = await numbers.NextAsync("SUPPLIER_REFUND", "SRF", 6), RefundDate = c.Date, TotalAmount = rows.Sum(x => x.Amount),
            Quantity = rows.Sum(x => x.Quantity), ReferenceNumber = c.Reference, Note = c.Note, CreatedBy = actor, StandaloneHash = hash };
        db.SupplierRefunds.Add(refund); db.SupplierRefundLines.AddRange(rows);
        return await FinishAsync(c, refund.Number, user, token);
    }
}
