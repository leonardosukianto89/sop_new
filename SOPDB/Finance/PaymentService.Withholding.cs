using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed partial class PaymentService
{
    private async Task<string?> ValidateWithholdingForStatusAsync(Payment payment, ClaimsPrincipal user, CancellationToken token)
    {
        var records = await db.PaymentWithholdings.Where(x => x.PaymentId == payment.Id && x.ArchiveKey == Guid.Empty).ToArrayAsync(token);
        if (records.Length == 0) return payment.WithholdingAmount == 0 ? null : "Reconcile the payment withholding details before continuing.";
        if (payment.Direction is not PaymentDirections.Inbound and not PaymentDirections.Outbound || records.Any(x => x.Status != PaymentWithholdingStatuses.Draft) ||
            payment.WithholdingAmount != records.Sum(x => x.Amount) || payment.WithholdingAmount >= payment.Amount || payment.CashAmount < 0)
            return "Payment gross, withholding and net cash must agree with its Draft assessments.";
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Payment, token))
        {
            var fields = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Payment, cancellationToken: token);
            if (new[] { "withholding.amount", "withholding.taxDate", "withholding.taxId", "withholding.certificateReference" }
                .Any(key => !fields.Rules.TryGetValue(key, out var rule) || !rule.FormVisible || rule.IsSensitive && !rule.CanViewUnmasked))
                return "This payment requires access to its unmasked withholding evidence before approval or posting.";
        }
        foreach (var record in records)
        {
            var snapshot = System.Text.Json.JsonSerializer.Deserialize<SOPAPPLICATION.Finance.TaxCalculationSnapshot>(record.TaxSnapshotJson)!;
            if (IndonesianWithholdingRounding.Applies(snapshot) && snapshot.Components.Any(x => x.Rule.TaxableBaseRoundingIncrement != 1m || x.Rule.TaxAmountRoundingIncrement != 1m))
                return "Cancel and recreate this Draft assessment with the current whole-rupiah DPP and PPh rounding policy before submitting it.";
            var period = await db.FiscalPeriods.AsNoTracking().SingleOrDefaultAsync(x => x.StartDate <= record.TaxDate && x.EndDate >= record.TaxDate, token);
            if (period is null || period.Status != FiscalPeriodStatuses.Open ||
                !await db.FiscalYears.AnyAsync(x => x.Id == period.FiscalYearId && x.Status == FiscalYearStatuses.Open && !x.IsDeleted, token) ||
                await db.FiscalPeriodModuleLocks.AnyAsync(x => x.FiscalPeriodId == period.Id && x.Module == FiscalModules.Finance && x.Status != FiscalPeriodStatuses.Open, token))
                return "Choose a withholding recognition date in an open Finance period and fiscal year.";
            if (!await db.FinanceAccounts.AnyAsync(x => x.Id == record.FinanceAccountId && x.IsPostable && !x.IsDeleted && x.Status == FinanceAccountStatuses.Active &&
                db.FinanceAccountTypes.Any(t => t.Id == x.AccountTypeId && t.IsActive && t.SystemType == (payment.IsCashInbound ? "Asset" : "Liability")), token))
                return "The snapshotted withholding receivable/payable account is unavailable. Ask the administrator to restore its posting configuration.";
            if (payment.IsCashInbound && !await db.WithholdingCertificateEvents.AnyAsync(x => x.PaymentWithholdingId == record.Id && x.Action == WithholdingCertificateActions.Recorded, token))
                return "Record the customer withholding certificate before submitting this receipt.";
        }
        return null;
    }

    private async Task CancelUnpostedWithholdingsAsync(Payment payment, Guid actor, DateTime now, CancellationToken token)
    {
        // Keep planned money and source snapshots on the cancelled payment. They
        // never affected the ledger or outstanding balance.
        foreach (var record in await db.PaymentWithholdings.Where(x => x.PaymentId == payment.Id && x.ArchiveKey == Guid.Empty && x.Status == PaymentWithholdingStatuses.Draft).ToArrayAsync(token))
        {
            record.Status = PaymentWithholdingStatuses.Cancelled;
            record.CorrectionReason = "Parent payment cancelled before posting.";
            record.UpdatedAt = now; record.UpdatedBy = actor; record.Version++;
        }
    }

    private sealed record WithholdingJournalCorrection(PaymentWithholding Record, JournalEntry Original, JournalEntryLine[] Lines);

    private async Task<(string? Error, List<WithholdingJournalCorrection> Corrections)> PrepareWithholdingReversalAsync(Payment payment, DateOnly date, CancellationToken token)
    {
        var records = await db.PaymentWithholdings.Where(x => x.PaymentId == payment.Id && x.ArchiveKey == Guid.Empty).ToArrayAsync(token);
        var corrections = new List<WithholdingJournalCorrection>();
        if (records.Sum(x => x.Amount) != payment.WithholdingAmount) return ("Withholding details require reconciliation before reversal.", corrections);
        foreach (var record in records)
        {
            var original = await db.JournalEntries.IgnoreQueryFilters().SingleOrDefaultAsync(x => x.Id == record.PostingJournalEntryId &&
                x.IdempotencyKey == "payment-withholding:" + record.Id.ToString("N"), token);
            if (record.Status != PaymentWithholdingStatuses.Posted || original is null || original.Status != JournalEntryStatuses.Posted ||
                original.SourceType != JournalEntrySources.Operational || original.SourceId != record.Id || original.BranchId != payment.BranchId ||
                original.ReversalJournalEntryId.HasValue || date < original.PostingDate)
                return ("The original withholding journal is unavailable or already corrected. Ask the administrator to reconcile this assessment.", corrections);
            var lines = await db.JournalEntryLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.JournalEntryId == original.Id).OrderBy(x => x.LineNumber).ToArrayAsync(token);
            if (lines.Length != 2 || original.TotalDebit != original.TotalCredit || lines.Sum(x => x.BaseDebitAmount) != original.TotalDebit ||
                lines.Sum(x => x.BaseCreditAmount) != original.TotalCredit || original.TotalDebit != record.Amount * record.ExchangeRateSnapshot)
                return ("The original withholding journal amounts require reconciliation before reversal.", corrections);
            corrections.Add(new(record, original, lines));
        }
        return (null, corrections);
    }

    private async Task ReverseWithholdingJournalsAsync(IReadOnlyList<WithholdingJournalCorrection> corrections, Guid periodId, DateOnly date,
        string reason, Guid actor, DateTime now, CancellationToken token)
    {
        foreach (var correction in corrections)
        {
            var (record, original, lines) = correction;
            var reversal = new JournalEntry
            {
                Number = "REV-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant(), IdempotencyKey = "payment-withholding-reversal:" + record.Id.ToString("N"),
                BranchId = original.BranchId, FiscalPeriodId = periodId, CurrencyId = original.CurrencyId, DocumentDate = date, PostingDate = date,
                SourceType = JournalEntrySources.Reversal, SourceId = original.Id, SourceNumber = original.Number, ReferenceNumber = record.Number,
                Description = $"Reversal {record.Number}: {reason}", ReversalOfJournalEntryId = original.Id, Status = JournalEntryStatuses.Posted,
                TotalDebit = original.TotalCredit, TotalCredit = original.TotalDebit, CreatedAt = now, CreatedBy = actor,
                UpdatedAt = now, UpdatedBy = actor, PostedAt = now, PostedBy = actor
            };
            db.JournalEntries.Add(reversal);
            db.JournalEntryLines.AddRange(lines.Select(line => new JournalEntryLine
            {
                JournalEntryId = reversal.Id, LineNumber = line.LineNumber, FinanceAccountId = line.FinanceAccountId,
                DepartmentId = line.DepartmentId, BusinessPartnerId = line.BusinessPartnerId, ProductId = line.ProductId, CurrencyId = line.CurrencyId,
                DebitAmount = line.CreditAmount, CreditAmount = line.DebitAmount, ExchangeRateSnapshot = line.ExchangeRateSnapshot,
                BaseDebitAmount = line.BaseCreditAmount, BaseCreditAmount = line.BaseDebitAmount, Description = $"Reversal {record.Number}",
                SourceLineId = line.Id, CreatedAt = now, CreatedBy = actor
            }));
            original.Status = JournalEntryStatuses.Reversed; original.ReversalJournalEntryId = reversal.Id;
            original.ReversedAt = now; original.ReversedBy = actor; original.UpdatedAt = now; original.UpdatedBy = actor; original.Version++;
            record.Status = PaymentWithholdingStatuses.Reversed; record.ReversalJournalEntryId = reversal.Id;
            record.ReversalDate = date; record.CorrectionReason = reason; record.UpdatedAt = now; record.UpdatedBy = actor; record.Version++;
            var history = await db.WithholdingCertificateEvents.Where(x => x.PaymentWithholdingId == record.Id).OrderBy(x => x.Sequence).ToArrayAsync(token);
            if (history.Any(x => x.Action == WithholdingCertificateActions.Recorded))
                db.WithholdingCertificateEvents.Add(new()
                {
                    PaymentWithholdingId = record.Id, Sequence = history[^1].Sequence + 1, RequestId = Guid.NewGuid(),
                    RequestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("accounting-reversal:" + reversal.Id.ToString("N")))),
                    Action = WithholdingCertificateActions.CorrectionRequired, Reference = history.Last(x => x.Action == WithholdingCertificateActions.Recorded).Reference,
                    EffectiveDate = date, IsDemo = record.UseDemoCertificate, Reason = reason, CreatedAt = now, CreatedBy = actor
                });
            db.AuditLogs.Add(new SOPMODEL.Entities.AuditLog { ActorUserId = actor, ActorName = "Payment reversal", Action = "REVERSE",
                Resource = PermissionResources.GeneralJournal, EntityId = original.Id.ToString(),
                Summary = $"Reversed withholding {record.Number}: {original.Number} through {reversal.Number}." });
        }
    }
}
