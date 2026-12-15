using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed partial class PaymentService
{
    private async Task CreateGeneratedAdvanceAsync(Payment payment, Guid actor, CancellationToken token)
    {
        if (payment.Direction is not PaymentDirections.Inbound and not PaymentDirections.Outbound and not PaymentDirections.Advance || !payment.BusinessPartnerId.HasValue) return;
        var cashApplied = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).SumAsync(x => x.Amount, token);
        var remainder = payment.Amount - cashApplied;
        if (remainder <= 0 || await db.OpenItems.IgnoreQueryFilters().AnyAsync(x => x.SourceType == "PaymentAdvance" && x.SourceId == payment.Id, token)) return;
        db.OpenItems.Add(new OpenItem
        {
            Number = await numberService.NextAsync("PARTNER_ADVANCE", "DEP", 6),
            BranchId = payment.BranchId, BusinessPartnerId = payment.BusinessPartnerId.Value, CurrencyId = payment.CurrencyId,
            ItemType = payment.IsCashInbound ? OpenItemTypes.CustomerAdvance : OpenItemTypes.SupplierAdvance,
            SourceType = "PaymentAdvance", SourceId = payment.Id, SourceNumber = payment.Number,
            DocumentDate = payment.TransactionDate, DueDate = payment.ValueDate, OriginalAmount = remainder,
            Note = payment.Note, CreatedBy = actor, UpdatedBy = actor
        });
    }

    private async Task<string?> CancelGeneratedAdvanceAsync(Payment payment, CancellationToken token, Guid? actor = null)
    {
        var item = await db.OpenItems.SingleOrDefaultAsync(x => x.SourceType == "PaymentAdvance" && x.SourceId == payment.Id && x.Status != OpenItemStatuses.Cancelled, token);
        if (item is null) return await db.OpenItems.IgnoreQueryFilters().AnyAsync(x => x.SourceType == "PaymentAdvance" && x.SourceId == payment.Id && x.Status != OpenItemStatuses.Cancelled, token)
            ? "Titipan terkait berada di luar scope akun. Minta akun yang berwenang melakukan koreksi." : null;
        if (item.SettledAmount != 0 || await (from allocation in db.PaymentAllocations.IgnoreQueryFilters() join other in db.Payments.IgnoreQueryFilters() on allocation.PaymentId equals other.Id
            where !allocation.IsDeleted && allocation.OpenItemId == item.Id && other.Status != PaymentStatuses.Cancelled && other.Status != PaymentStatuses.Reversed select allocation.Id).AnyAsync(token))
            return "Titipan sudah dipakai atau dialokasikan untuk refund. Batalkan pemakaian/refund terlebih dahulu.";
        item.Status = OpenItemStatuses.Cancelled; item.Version++; item.UpdatedAt = DateTime.UtcNow; item.UpdatedBy = actor ?? payment.UpdatedBy;
        return null;
    }
}
