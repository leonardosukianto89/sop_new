using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidateDistributionMutationsAsync(CancellationToken token)
    {
        if (ChangeTracker.Entries<StockUnitEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<OpenItemSettlementEvent>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Histori unit bersifat append-only.");
        if (ChangeTracker.Entries<StockSerialIdentifier>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Identitas serial/IMEI tidak dapat ditulis ulang; gunakan dokumen tukar unit.");
        if (ChangeTracker.Entries<SupplierRefund>().Any(x => x.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<SupplierRefundOffset>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Klaim refund supplier dan histori potongannya dikunci.");
        foreach (var entry in ChangeTracker.Entries<Payment>().Where(x => x.State is EntityState.Added or EntityState.Modified && x.Entity.Status == PaymentStatuses.Posted))
        {
            var payment = entry.Entity;
            if (payment.Status != PaymentStatuses.Posted) continue;
            var instruments = await PaymentInstruments.Where(x => x.PaymentId == payment.Id && x.InstrumentType == PaymentMethodTypes.ChequeGiro && x.Status != PaymentInstrumentStatuses.Cancelled).ToListAsync(token);
            if ((instruments.Count > 0 || await PaymentMethods.AnyAsync(x => x.Id == payment.PaymentMethodId && x.RequiresInstrument, token)) && (instruments.Sum(x => x.Amount) != payment.NetPaymentAmount || instruments.Any(x => x.Status != PaymentInstrumentStatuses.Cleared)))
                throw new InvalidOperationException("Seluruh giro harus cair dan totalnya harus sama dengan pembayaran bersih setelah pajak potong sebelum posting.");
        }
        foreach (var entry in ChangeTracker.Entries<StockLotSerial>().Where(x => x.State == EntityState.Modified && x.Entity.TrackingType == "Serial"))
            if (entry.Properties.Any(x => x.IsModified && x.Metadata.Name is "ProductId" or "Number" or "TrackingType" or "SupplierId" or "PurchaseReceiptLineId") && await StockUnitEvents.IgnoreQueryFilters().AnyAsync(x => x.StockLotSerialId == entry.Entity.Id, token))
                throw new InvalidOperationException("Identitas dan asal unit yang sudah memiliki histori dikunci.");
        foreach (var entry in ChangeTracker.Entries<TradeReturnLine>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            if (await TradeReturns.IgnoreQueryFilters().AnyAsync(x => x.Id == entry.Entity.TradeReturnId && x.Status == "Posted", token))
                throw new InvalidOperationException("Rincian retur Posted dikunci.");
        foreach (var entry in ChangeTracker.Entries<TradeReturnUnit>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
            if (await (from line in TradeReturnLines.IgnoreQueryFilters() join head in TradeReturns.IgnoreQueryFilters() on line.TradeReturnId equals head.Id where line.Id == entry.Entity.TradeReturnLineId && head.Status == "Posted" select line.Id).AnyAsync(token))
                throw new InvalidOperationException("Rincian unit retur Posted dikunci.");
        foreach (var entry in ChangeTracker.Entries<TradeReturn>().Where(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Retur tidak boleh dihapus fisik.");
            if (entry.OriginalValues.GetValue<string>(nameof(TradeReturn.Status)) == "Posted" && entry.Properties.Any(x => x.IsModified && x.Metadata.Name != "Version"))
                throw new InvalidOperationException("Retur Posted dikunci; buat dokumen koreksi.");
        }
        foreach (var entry in ChangeTracker.Entries<ReturnOffset>().Where(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted || entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not "Status" and not "CancelledAt" and not "CancelledBy" and not "Version"))
                throw new InvalidOperationException("Offset hanya dapat dibatalkan dengan histori.");
        }
        foreach (var entry in ChangeTracker.Entries<AdvanceApplication>().Where(x => x.State is EntityState.Modified or EntityState.Deleted))
            if (entry.State == EntityState.Deleted || entry.OriginalValues.GetValue<string>(nameof(AdvanceApplication.Status)) != "Posted" || entry.Entity.Status != "Cancelled" || string.IsNullOrWhiteSpace(entry.Entity.CancellationReason) || entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not "Status" and not "CancelledAt" and not "CancelledBy" and not "CancellationDate" and not "CancellationReason" and not "Version"))
                throw new InvalidOperationException("Pemakaian titipan hanya dapat dibatalkan dengan histori dan alasan.");
        foreach (var entry in ChangeTracker.Entries<Payment>().Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Entity.Direction is PaymentDirections.Advance or PaymentDirections.Refund && (entry.Entity.BalanceSide is not "Customer" and not "Supplier" || !entry.Entity.BusinessPartnerId.HasValue))
                throw new InvalidOperationException("Pihak Customer/Supplier wajib untuk titipan/refund.");
            if (entry.State == EntityState.Modified && entry.Property(nameof(Payment.BalanceSide)).IsModified && entry.OriginalValues.GetValue<string>(nameof(Payment.Status)) != PaymentStatuses.Draft)
                throw new InvalidOperationException("Pihak pembayaran dikunci setelah Draft.");
        }
    }
}
