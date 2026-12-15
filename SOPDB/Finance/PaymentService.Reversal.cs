using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class PaymentService
{
    public async Task<PaymentResult> ReverseAsync(ReversePaymentCommand command, ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionResources.Payment, PermissionActions.Reverse))
            return PaymentResult.Failure("Tidak memiliki akses reversal Payment.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return PaymentResult.Failure("Identitas actor tidak valid.");
        var payment = await FindPaymentForUpdateAsync(command.PaymentId, cancellationToken);
        if (payment is null) return PaymentResult.Failure("Payment tidak ditemukan.");
        // A retried request returns the existing correction, even with the original version.
        if (payment.Status == PaymentStatuses.Reversed && payment.ReversalJournalEntryId.HasValue)
            return PaymentResult.Success(payment.Id, payment.Number);
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Payment && x.FieldKey == "reversalDate", cancellationToken))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(principal, PermissionResources.Payment, cancellationToken: cancellationToken);
            if (!policy.CanEdit("reversalDate") || !policy.CanEdit("reversalReason"))
                return PaymentResult.Failure("Tidak memiliki akses Field Access untuk tanggal atau alasan reversal.");
        }
        if (payment.Version != command.BaseVersion) return PaymentResult.Failure($"Payment sudah berubah. Version saat ini {payment.Version}. Muat ulang sebelum reversal.");
        if (payment.Status != PaymentStatuses.Posted || payment.ReversalOfPaymentId.HasValue)
            return PaymentResult.Failure("Hanya pembayaran Posted asli yang dapat direversal.");
        var reason = command.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            return PaymentResult.Failure("Alasan reversal wajib diisi, maksimal 500 karakter.");
        if (command.ReversalDate < payment.TransactionDate || command.ReversalDate < payment.ValueDate)
            return PaymentResult.Failure("Tanggal reversal tidak boleh mendahului tanggal transaksi atau tanggal efektif pembayaran.");

        // The caller has already passed PAYMENT/REVERSE scope. The posting engine reads
        // only this payment's journal; it does not require access to unrelated GL records.
        var original = await db.JournalEntries.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.IdempotencyKey == "payment:" + payment.Id.ToString("N"), cancellationToken);
        if (original is null || original.SourceType != JournalEntrySources.Operational || original.SourceId != payment.Id ||
            original.BranchId != payment.BranchId || original.Status != JournalEntryStatuses.Posted || original.ReversalJournalEntryId.HasValue)
            return PaymentResult.Failure("Jurnal pembayaran belum tersedia atau sudah dikoreksi. Minta administrator merekonsiliasi pembayaran ini.");
        if (command.ReversalDate < original.PostingDate)
            return PaymentResult.Failure("Tanggal reversal tidak boleh mendahului tanggal posting jurnal.");
        var period = await db.FiscalPeriods.AsNoTracking().SingleOrDefaultAsync(x =>
            x.StartDate <= command.ReversalDate && x.EndDate >= command.ReversalDate, cancellationToken);
        if (period is null) return PaymentResult.Failure("Tidak ada periode fiskal untuk tanggal reversal.");
        if (!await db.FiscalYears.AnyAsync(x => x.Id == period.FiscalYearId && x.Status == FiscalYearStatuses.Open && !x.IsDeleted, cancellationToken))
            return PaymentResult.Failure("Tahun fiskal untuk tanggal reversal harus Open.");
        var moduleStatus = await db.FiscalPeriodModuleLocks.AsNoTracking()
            .Where(x => x.FiscalPeriodId == period.Id && x.Module == FiscalModules.Finance)
            .Select(x => x.Status).SingleOrDefaultAsync(cancellationToken) ?? period.Status;
        if (period.Status != FiscalPeriodStatuses.Open || moduleStatus != FiscalPeriodStatuses.Open)
            return PaymentResult.Failure("Pilih tanggal reversal dalam periode Finance yang masih Open.");
        var originalLines = await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.JournalEntryId == original.Id).OrderBy(x => x.LineNumber).ToListAsync(cancellationToken);
        if (originalLines.Count == 0 || originalLines.Sum(x => x.BaseDebitAmount) != original.TotalDebit ||
            originalLines.Sum(x => x.BaseCreditAmount) != original.TotalCredit || original.TotalDebit != original.TotalCredit)
            return PaymentResult.Failure("Rincian jurnal pembayaran belum seimbang. Minta administrator melakukan rekonsiliasi.");

        var plan = await BuildOpenItemSettlementPlanAsync(payment, includeCurrentPayment: false, cancellationToken);
        if (plan.Errors.Count > 0) return PaymentResult.Failure(plan.Errors);
        var taxCorrection = await PrepareWithholdingReversalAsync(payment, command.ReversalDate, cancellationToken);
        if (taxCorrection.Error is not null) return PaymentResult.Failure(taxCorrection.Error);
        var withholdingIds = taxCorrection.Corrections.Select(x => x.Record.Id).ToArray();
        var allocations = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).ToListAsync(cancellationToken);
        var expected = allocations.GroupBy(x => x.OpenItemId).ToDictionary(x => x.Key, x => x.Sum(y => y.Amount + y.DiscountAmount + y.WriteOffAmount));
        var recorded = await db.OpenItemSettlementEvents.Where(x => x.SourceType == "Payment" && x.SourceId == payment.Id ||
                x.SourceType == "PaymentWithholding" && withholdingIds.Contains(x.SourceId))
            .GroupBy(x => x.OpenItemId).Select(x => new { Id = x.Key, Amount = x.Sum(y => y.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, cancellationToken);
        if (expected.Count != recorded.Count || expected.Any(x => recorded.GetValueOrDefault(x.Key) != x.Value) ||
            plan.OpenItems.Any(x => plan.TargetSettledAmounts[x.Id] < x.NonCashSettledAmount - taxCorrection.Corrections.Where(c => c.Record.OpenItemId == x.Id).Sum(c => c.Record.Amount)) ||
            taxCorrection.Corrections.Any(x => (plan.WithholdingDeltas?.GetValueOrDefault(x.Record.Id) ?? 0) != -x.Record.Amount))
            return PaymentResult.Failure("Histori settlement pembayaran perlu direkonsiliasi sebelum reversal.");

        var before = new { Payment = Snapshot(payment), OpenItems = plan.OpenItems.Select(Snapshot).ToArray() };
        var advanceError = await CancelGeneratedAdvanceAsync(payment, cancellationToken, actor.Value);
        if (advanceError is not null) return PaymentResult.Failure(advanceError);
        var now = DateTime.UtcNow;
        var reversal = new JournalEntry
        {
            Number = "REV-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(),
            IdempotencyKey = "payment-reversal:" + payment.Id.ToString("N"),
            BranchId = original.BranchId, FiscalPeriodId = period.Id, CurrencyId = original.CurrencyId,
            DocumentDate = command.ReversalDate, PostingDate = command.ReversalDate,
            SourceType = JournalEntrySources.Reversal, SourceId = original.Id, SourceNumber = original.Number,
            ReferenceNumber = payment.Number, Description = $"Reversal {payment.Number}: {reason}",
            ReversalOfJournalEntryId = original.Id, Status = JournalEntryStatuses.Posted,
            TotalDebit = original.TotalCredit, TotalCredit = original.TotalDebit,
            CreatedAt = now, CreatedBy = actor.Value, UpdatedAt = now, UpdatedBy = actor.Value,
            PostedAt = now, PostedBy = actor.Value
        };
        db.JournalEntries.Add(reversal);
        db.JournalEntryLines.AddRange(originalLines.Select(line => new JournalEntryLine
        {
            JournalEntryId = reversal.Id, LineNumber = line.LineNumber, FinanceAccountId = line.FinanceAccountId,
            DepartmentId = line.DepartmentId, BusinessPartnerId = line.BusinessPartnerId, ProductId = line.ProductId,
            CurrencyId = line.CurrencyId, DebitAmount = line.CreditAmount, CreditAmount = line.DebitAmount,
            ExchangeRateSnapshot = line.ExchangeRateSnapshot, BaseDebitAmount = line.BaseCreditAmount,
            BaseCreditAmount = line.BaseDebitAmount, Description = $"Reversal {payment.Number}", SourceLineId = line.Id,
            CreatedAt = now, CreatedBy = actor.Value
        }));
        original.Status = JournalEntryStatuses.Reversed; original.ReversalJournalEntryId = reversal.Id;
        original.ReversedAt = now; original.ReversedBy = actor.Value; original.UpdatedAt = now; original.UpdatedBy = actor.Value; original.Version++;
        payment.Status = PaymentStatuses.Reversed; payment.ReversalJournalEntryId = reversal.Id;
        payment.ReversalDate = command.ReversalDate; payment.ReversalReason = reason;
        payment.ReversedAt = now; payment.ReversedBy = actor.Value; payment.UpdatedAt = now; payment.UpdatedBy = actor.Value; payment.Version++;
        await ReverseWithholdingJournalsAsync(taxCorrection.Corrections, period.Id, command.ReversalDate, reason, actor.Value, now, cancellationToken);
        ApplyOpenItemSettlementPlan(plan, actor.Value, now, payment, command.ReversalDate);
        db.AuditLogs.Add(new SOPMODEL.Entities.AuditLog
        {
            ActorUserId = actor.Value, ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Payment reversal",
            Action = "REVERSE", Resource = PermissionResources.GeneralJournal, EntityId = original.Id.ToString(),
            Summary = $"Reversed {original.Number} through Payment {payment.Number}: {reversal.Number}.",
            AfterJson = JsonSerializer.Serialize(new { OriginalJournalId = original.Id, ReversalJournalId = reversal.Id, PaymentId = payment.Id, command.ReversalDate, Reason = reason })
        });
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "REVERSE", PermissionResources.Payment, payment.Id.ToString(),
            $"reversal Payment {payment.Number} melalui {reversal.Number}.", before,
            new { Payment = Snapshot(payment), ReversalJournalId = reversal.Id, ReversalNumber = reversal.Number,
                OpenItems = plan.OpenItems.Select(Snapshot).ToArray() }, cancellationToken: cancellationToken);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    private async Task<Payment?> FindPaymentForUpdateAsync(Guid id, CancellationToken token)
    {
        IQueryable<Payment> query = db.Payments;
        if (db.Database.CurrentTransaction is not null && db.Database.IsRelational())
        {
            // Take the header lock before reading balances or creating a journal.
            // Concurrent retries of one payment then read its committed terminal
            // status instead of upgrading two shared reads into competing writes.
            query = db.Database.IsNpgsql()
                ? db.Payments.FromSqlInterpolated($"SELECT * FROM \"Payments\" WHERE \"Id\" = {id} FOR UPDATE")
                : db.Payments.FromSqlInterpolated($"SELECT * FROM `Payments` WHERE `Id` = {id} FOR UPDATE");
        }
        return await query.SingleOrDefaultAsync(x => x.Id == id, token);
    }
}
