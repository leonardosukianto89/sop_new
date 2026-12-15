using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed partial class PaymentService : IPaymentOperationsService
{
    public async Task<PaymentResult> EditAllocationAsync(EditPaymentAllocationCommand command, ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!await CanAsync(principal, PermissionResources.Payment, PermissionActions.Edit)) return PaymentResult.Failure("Akses edit tidak diberikan.");
        var line = await db.PaymentAllocations.SingleOrDefaultAsync(x => x.Id == command.AllocationId, token);
        if (line is null) return PaymentResult.Failure("Rincian pembayaran tidak ditemukan.");
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == line.PaymentId, token);
        if (payment is null || payment.Status != PaymentStatuses.Draft || payment.Version != command.PaymentVersion) return PaymentResult.Failure("Payment harus Draft dengan versi terbaru.");
        if (line.WithholdingAmount != 0) return PaymentResult.Failure("Cancel the Draft withholding assessment before changing its source allocation.");
        var item = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == line.OpenItemId, token);
        if (item is null) return PaymentResult.Failure("Tagihan tidak ditemukan.");
        NormalizedAllocation normalized;
        try { normalized = NormalizeAllocation(payment, item, new(payment.Id, item.Id, command.Amount, command.DiscountAmount, command.WriteOffAmount, line.RealizedFxGainLoss, line.ExchangeRateSnapshot, command.Note)); }
        catch (InvalidOperationException ex) { return PaymentResult.Failure(ex.Message); }
        var otherLines = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id && x.Id != line.Id).ToListAsync(token);
        var applied = otherLines.Sum(x => x.Amount) + normalized.Amount;
        var fees = otherLines.Sum(x => x.FeeAmount) + command.FeeAmount;
        var feeError = ValidateFee(payment, command.FeeAmount, fees);
        if (feeError is not null) return PaymentResult.Failure(feeError);
        if (applied > payment.Amount) return PaymentResult.Failure("Alokasi melebihi jumlah pembayaran.");
        var reserved = await (from allocation in db.PaymentAllocations.IgnoreQueryFilters()
            join other in db.Payments.IgnoreQueryFilters() on allocation.PaymentId equals other.Id
            where !allocation.IsDeleted && allocation.OpenItemId == item.Id && other.Id != payment.Id && (other.Status == PaymentStatuses.Draft || other.Status == PaymentStatuses.PendingApproval || other.Status == PaymentStatuses.Approved && (db.OpenItemSettlementEvents.Where(e => e.SourceType == "Payment" && e.SourceId == other.Id).Sum(e => (decimal?)e.Amount) ?? 0m) == 0m)
            select allocation.Amount + allocation.DiscountAmount + allocation.WriteOffAmount).SumAsync(token);
        if (normalized.TotalSettlementAmount + reserved > item.OutstandingAmount) return PaymentResult.Failure("Alokasi melebihi sisa tagihan.");
        var before = Snapshot(line);
        line.Amount = normalized.Amount; line.DiscountAmount = normalized.DiscountAmount; line.WriteOffAmount = normalized.WriteOffAmount;
        line.FeeAmount = command.FeeAmount; line.Note = normalized.Note; line.SequenceReference = Clean(command.SequenceReference, 80);
        line.MethodReference = Clean(command.MethodReference, 80); line.ReferenceNumber = Clean(command.ReferenceNumber, 100); line.Version++;
        payment.AppliedAmount = applied; payment.FeeAmount = fees; TouchPayment(payment, principal);
        await audit.WriteAsync(principal, "UPDATE", PermissionResources.Payment, payment.Id.ToString(), "mengubah rincian Payment " + payment.Number, before, Snapshot(line), cancellationToken: token);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    public async Task<PaymentResult> RemoveAllocationAsync(Guid allocationId, long paymentVersion, ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!await CanAsync(principal, PermissionResources.Payment, PermissionActions.Edit)) return PaymentResult.Failure("Akses edit tidak diberikan.");
        var line = await db.PaymentAllocations.SingleOrDefaultAsync(x => x.Id == allocationId, token);
        if (line is null) return PaymentResult.Failure("Rincian pembayaran tidak ditemukan.");
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == line.PaymentId, token);
        if (payment is null || payment.Status != PaymentStatuses.Draft || payment.Version != paymentVersion) return PaymentResult.Failure("Payment harus Draft dengan versi terbaru.");
        if (line.WithholdingAmount != 0) return PaymentResult.Failure("Cancel the Draft withholding assessment before removing its source allocation.");
        var remaining = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id && x.Id != line.Id).ToListAsync(token);
        var before = Snapshot(line);
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(token) : null;
        line.IsDeleted = true;
        line.DeletedAt = DateTime.UtcNow;
        line.DeletedBy = ActorId(principal);
        line.ArchiveKey = line.Id;
        line.Version++;
        payment.AppliedAmount = remaining.Sum(x => x.Amount);
        payment.FeeAmount = remaining.Sum(x => x.FeeAmount); TouchPayment(payment, principal);
        await audit.WriteAsync(principal, "DELETE_ALLOCATION", PermissionResources.Payment, payment.Id.ToString(), "mengarsipkan rincian Draft Payment " + payment.Number, before, new { line.Id, line.IsDeleted, line.DeletedAt, line.DeletedBy, line.ArchiveKey, line.Version }, cancellationToken: token);
        if (transaction is not null) await transaction.CommitAsync(token);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    public async Task<PaymentResult> CreateInstrumentAsync(CreatePaymentInstrumentCommand command, ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!await CanAsync(principal, PermissionResources.Payment, PermissionActions.Edit)) return PaymentResult.Failure("Akses edit tidak diberikan.");
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == command.PaymentId, token);
        if (payment is null || payment.Status != PaymentStatuses.Draft || payment.Version != command.PaymentVersion) return PaymentResult.Failure("Payment harus Draft dengan versi terbaru.");
        if (string.IsNullOrWhiteSpace(command.Number) || command.Number.Trim().Length > 100 || command.Amount <= 0 || command.DueDate < command.IssueDate) return PaymentResult.Failure("Nomor, nominal atau tanggal giro tidak valid.");
        if (command.BankId.HasValue && !await db.Banks.AnyAsync(x => x.Id == command.BankId && x.IsActive && !x.IsDeleted, token)) return PaymentResult.Failure("Bank tidak valid.");
        if (await db.PaymentInstruments.AnyAsync(x => x.InstrumentNumber == command.Number.Trim() && x.BankId == command.BankId && x.Status != PaymentInstrumentStatuses.Cancelled, token)) return PaymentResult.Failure("Nomor giro/bank sudah digunakan.");
        var total = await db.PaymentInstruments.Where(x => x.PaymentId == payment.Id && x.Status != PaymentInstrumentStatuses.Cancelled).SumAsync(x => x.Amount, token);
        if (total + command.Amount > payment.NetPaymentAmount) return PaymentResult.Failure("Total giro melebihi pembayaran bersih setelah pajak potong.");
        var instrument = new PaymentInstrument { PaymentId = payment.Id, InstrumentNumber = command.Number.Trim(), BankId = command.BankId, IssueDate = command.IssueDate, DueDate = command.DueDate, Amount = command.Amount, Note = Clean(command.Note, 500), CreatedBy = ActorId(principal) };
        db.PaymentInstruments.Add(instrument); TouchPayment(payment, principal);
        await audit.WriteAsync(principal, "CREATE_INSTRUMENT", PermissionResources.Payment, payment.Id.ToString(), "menambah giro " + instrument.InstrumentNumber, after: new { instrument.Id, instrument.InstrumentNumber, instrument.Amount, instrument.DueDate }, cancellationToken: token);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    public async Task<PaymentResult> ChangeInstrumentStatusAsync(Guid instrumentId, long paymentVersion, string status, DateOnly date, string? reason, ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!await CanAsync(principal, PermissionResources.Payment, PermissionActions.Edit)) return PaymentResult.Failure("Akses edit tidak diberikan.");
        var item = await db.PaymentInstruments.SingleOrDefaultAsync(x => x.Id == instrumentId, token);
        if (item is null) return PaymentResult.Failure("Giro tidak ditemukan.");
        var payment = await db.Payments.SingleOrDefaultAsync(x => x.Id == item.PaymentId, token);
        if (payment is null || payment.Version != paymentVersion || payment.Status is PaymentStatuses.Posted or PaymentStatuses.Cancelled or PaymentStatuses.Reversed) return PaymentResult.Failure("Payment tidak dapat diubah atau versi sudah berubah.");
        var valid = (item.Status, status) switch
        {
            (PaymentInstrumentStatuses.Received, PaymentInstrumentStatuses.Deposited or PaymentInstrumentStatuses.Cancelled) => true,
            (PaymentInstrumentStatuses.Deposited, PaymentInstrumentStatuses.Cleared or PaymentInstrumentStatuses.Bounced or PaymentInstrumentStatuses.Cancelled) => true,
            (PaymentInstrumentStatuses.Bounced, PaymentInstrumentStatuses.Cancelled) => true,
            _ => false
        };
        if (!valid || date < item.IssueDate || item.DepositedDate.HasValue && date < item.DepositedDate) return PaymentResult.Failure("Urutan status/tanggal giro tidak valid.");
        if (status is PaymentInstrumentStatuses.Bounced or PaymentInstrumentStatuses.Cancelled && string.IsNullOrWhiteSpace(reason)) return PaymentResult.Failure("Alasan wajib diisi.");
        var before = new { item.Status, item.DepositedDate, item.ClearedDate, item.BouncedDate };
        item.Status = status;
        if (status == PaymentInstrumentStatuses.Deposited) item.DepositedDate = date;
        if (status == PaymentInstrumentStatuses.Cleared) item.ClearedDate = date;
        if (status == PaymentInstrumentStatuses.Bounced) item.BouncedDate = date;
        item.Note = Clean(reason, 500) ?? item.Note; item.Version++; TouchPayment(payment, principal);
        await audit.WriteAsync(principal, "INSTRUMENT_STATUS", PermissionResources.Payment, payment.Id.ToString(), "mengubah status giro " + item.InstrumentNumber, before, new { item.Status, item.DepositedDate, item.ClearedDate, item.BouncedDate, Reason = reason }, cancellationToken: token);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    private static string? ValidateFee(Payment payment, decimal fee, decimal totalFees) => fee < 0 || totalFees < 0 ? "Biaya tidak boleh negatif." :
        totalFees > 0 && payment.Direction is not PaymentDirections.Inbound and not PaymentDirections.Outbound ? "Biaya hanya tersedia untuk penerimaan/pengeluaran." :
        payment.Direction == PaymentDirections.Inbound && totalFees > payment.NetPaymentAmount ? "Biaya melebihi penerimaan bersih setelah pajak potong." : null;
    private async Task<bool> HasRecoveredSettlementAsync(Payment payment, CancellationToken token)
    {
        // Only the explicit, audited demo import may have settled AR before cash
        // posting. Ordinary Approved payments must have no settlement events.
        if (payment.Status != PaymentStatuses.Approved || !await db.AuditLogs.AnyAsync(x =>
                x.Resource == "PAYMENT" && x.Action == "IMPORT_PAYMENT_SETTLEMENT" && x.EntityId == payment.Id.ToString(), token) ||
            await db.JournalEntries.IgnoreQueryFilters().AnyAsync(x => x.SourceId == payment.Id || x.IdempotencyKey == "payment:" + payment.Id.ToString("N"), token)) return false;
        var allocations = await db.PaymentAllocations.AsNoTracking().Where(x => x.PaymentId == payment.Id).ToArrayAsync(token);
        var expected = allocations.GroupBy(x => x.OpenItemId).ToDictionary(x => x.Key, x => x.Sum(y => y.Amount + y.DiscountAmount + y.WriteOffAmount));
        var events = await db.OpenItemSettlementEvents.AsNoTracking().Where(x => x.SourceType == "Payment" && x.SourceId == payment.Id).ToArrayAsync(token);
        if (expected.Count == 0 || events.Any(x => !expected.ContainsKey(x.OpenItemId) || x.EffectiveDate != payment.TransactionDate || x.SourceNumber != payment.Number)) return false;
        var corrected = await db.AuditLogs.AnyAsync(x => x.Resource == "PAYMENT" &&
            x.Action == "CORRECT_DEMO_PAYMENT_RECOGNITION" && x.EntityId == payment.Id.ToString(), token);
        foreach (var allocation in expected)
        {
            var history = events.Where(x => x.OpenItemId == allocation.Key).ToArray();
            if (corrected)
            {
                if (history.Length != 2 || history.Count(x => x.Amount == allocation.Value) != 1 || history.Count(x => x.Amount == -allocation.Value) != 1) return false;
            }
            else if (history.Length != 1 || history[0].Amount != allocation.Value) return false;
        }
        var ids = expected.Keys.ToArray();
        var items = await db.OpenItems.AsNoTracking().Where(x => ids.Contains(x.Id)).ToArrayAsync(token);
        if (items.Length != expected.Count || items.Any(x => !corrected && x.SettledAmount < expected[x.Id] || x.BranchId != payment.BranchId ||
            x.BusinessPartnerId != payment.BusinessPartnerId || x.CurrencyId != payment.CurrencyId)) return false;
        var recorded = await db.OpenItemSettlementEvents.AsNoTracking().Where(x => ids.Contains(x.OpenItemId))
            .GroupBy(x => x.OpenItemId).Select(x => new { Id = x.Key, Amount = x.Sum(y => y.Amount) }).ToDictionaryAsync(x => x.Id, x => x.Amount, token);
        return items.All(x => recorded.GetValueOrDefault(x.Id) == x.SettledAmount);
    }

    private async Task<string?> ValidateInstrumentsAsync(Payment payment, bool requireCleared, CancellationToken token)
    {
        var required = await db.PaymentMethods.AnyAsync(x => x.Id == payment.PaymentMethodId && x.RequiresInstrument, token);
        var items = await db.PaymentInstruments.Where(x => x.PaymentId == payment.Id && x.InstrumentType == PaymentMethodTypes.ChequeGiro && x.Status != PaymentInstrumentStatuses.Cancelled).ToListAsync(token);
        if (!required && items.Count == 0) return null;
        if (items.Sum(x => x.Amount) != payment.NetPaymentAmount) return "Total giro aktif harus sama dengan pembayaran bersih setelah pajak potong.";
        if (requireCleared && items.Any(x => x.Status != PaymentInstrumentStatuses.Cleared)) return "Seluruh giro harus cair sebelum posting pembayaran.";
        return null;
    }
    private static void TouchPayment(Payment payment, ClaimsPrincipal principal) { payment.Version++; payment.UpdatedAt = DateTime.UtcNow; payment.UpdatedBy = ActorId(principal); }
}
