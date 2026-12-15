using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Attachments;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Reporting;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Settings;
using SOPMODEL.Entities.Service;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidateSaveAppendOnlyAsync(CancellationToken cancellationToken)
    {
        if (ChangeTracker.Entries<DemoWebhookReceipt>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Local webhook receipts are append-only.");
        var eventFields = new[] { nameof(OutboxMessage.EventId), nameof(OutboxMessage.EventType), nameof(OutboxMessage.AggregateResource),
            nameof(OutboxMessage.AggregateId), nameof(OutboxMessage.AggregateVersion), nameof(OutboxMessage.PayloadJson),
            nameof(OutboxMessage.HeadersJson), nameof(OutboxMessage.OccurredAt), nameof(OutboxMessage.CorrelationId) };
        if (ChangeTracker.Entries<OutboxMessage>().Any(x => x.State == EntityState.Deleted ||
            x.State == EntityState.Modified && eventFields.Any(name => x.Property(name).IsModified)))
            throw new InvalidOperationException("The source facts of an outbox event are immutable. Supersede an incorrect example with an audited replacement.");
        foreach (var entry in ChangeTracker.Entries<FiscalPeriod>().Where(x => x.State != EntityState.Unchanged))
            ValidateArchiveEntry(entry, "Fiscal Period");
        foreach (var entry in ChangeTracker.Entries<FiscalPeriodModuleLock>().Where(x => x.State != EntityState.Unchanged))
            ValidateArchiveEntry(entry, "Fiscal Period module lock");
        foreach (var entry in ChangeTracker.Entries<SalesPriceListItem>().Where(x => x.State != EntityState.Unchanged))
            ValidateArchiveEntry(entry, "Sales Price List item");
        foreach (var entry in ChangeTracker.Entries<PurchasePriceListItem>().Where(x => x.State != EntityState.Unchanged))
            ValidateArchiveEntry(entry, "Purchase Price List item");
        foreach (var entry in ChangeTracker.Entries<PaymentAllocation>().Where(x => x.State != EntityState.Unchanged))
            ValidateArchiveEntry(entry, "Payment allocation");
        foreach (var entry in ChangeTracker.Entries<PaymentTermLine>())
        {
            if (entry.State == EntityState.Deleted)
                throw new InvalidOperationException("Installment Payment Term harus diarsipkan, bukan dihapus fisik.");
            if (entry.State == EntityState.Modified && entry.OriginalValues.GetValue<bool>(nameof(PaymentTermLine.IsDeleted)))
                throw new InvalidOperationException("Installment Payment Term terarsip tidak dapat diubah atau dipulihkan.");
            if (entry.State == EntityState.Modified && entry.Entity.IsDeleted)
            {
                if (!entry.Entity.DeletedAt.HasValue || !entry.Entity.DeletedBy.HasValue ||
                    entry.Properties.Where(x=>x.IsModified).Any(x=>x.Metadata.Name is not (
                        nameof(PaymentTermLine.IsDeleted) or nameof(PaymentTermLine.DeletedAt) or
                        nameof(PaymentTermLine.DeletedBy) or nameof(PaymentTermLine.UpdatedAt) or
                        nameof(PaymentTermLine.UpdatedBy) or nameof(PaymentTermLine.Version))))
                    throw new InvalidOperationException("Arsip installment wajib menyimpan actor/waktu dan tidak boleh mengubah isi installment.");
            }
        }
        var invalidAuditMutation = ChangeTracker.Entries<AuditLog>()
            .Any(x => x.State is EntityState.Modified or EntityState.Deleted);
        if (invalidAuditMutation)
        {
            throw new InvalidOperationException(
                "Audit log bersifat append-only dan tidak dapat diubah atau dihapus.");
        }
        var invalidCommentMutation = ChangeTracker.Entries<TaskComment>()
            .Any(x => x.State is EntityState.Modified or EntityState.Deleted);
        if (invalidCommentMutation)
        {
            throw new InvalidOperationException(
                "Komentar task bersifat append-only dan tidak dapat diubah atau dihapus.");
        }
        await Task.CompletedTask;
    }

    private static void ValidateArchiveEntry(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry, string label)
    {
        if (entry.State == EntityState.Deleted)
            throw new InvalidOperationException($"{label} harus diarsipkan, bukan dihapus fisik.");
        var archived = entry.CurrentValues.GetValue<bool>("IsDeleted");
        if (entry.State == EntityState.Added && archived)
            throw new InvalidOperationException($"{label} baru tidak boleh langsung berupa arsip.");
        if (entry.Metadata.FindProperty("ArchiveKey") is not null &&
            entry.CurrentValues.GetValue<Guid>("ArchiveKey") != (archived ? entry.CurrentValues.GetValue<Guid>("Id") : Guid.Empty))
            throw new InvalidOperationException($"Archive key {label} tidak valid.");
        if (entry.State != EntityState.Modified) return;
        if (entry.OriginalValues.GetValue<bool>("IsDeleted"))
            throw new InvalidOperationException($"{label} terarsip tidak dapat diubah atau dipulihkan.");
        if (archived && (!entry.CurrentValues.GetValue<DateTime?>("DeletedAt").HasValue ||
            !entry.CurrentValues.GetValue<Guid?>("DeletedBy").HasValue ||
            entry.CurrentValues.GetValue<Guid?>("DeletedBy") == Guid.Empty ||
            entry.Properties.Where(x => x.IsModified).Any(x => x.Metadata.Name is not
                ("IsDeleted" or "DeletedAt" or "DeletedBy" or "ArchiveKey" or "UpdatedAt" or "UpdatedBy" or "Version"))))
            throw new InvalidOperationException($"Arsip {label} wajib menyimpan actor/waktu tanpa mengubah isi record.");
    }

    private async Task ValidateSaveTaxesAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<TaxCode>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            var taxCode = entry.Entity;
            if (!TaxTypes.All.Contains(taxCode.TaxType) ||
                !TaxAppliesTo.All.Contains(taxCode.AppliesTo) ||
                !TaxCalculationMethods.All.Contains(taxCode.CalculationMethod) ||
                !TaxRoundingLevels.All.Contains(taxCode.RoundingLevel) ||
                taxCode.CalculationSequence < 1)
                throw new InvalidOperationException("Konfigurasi Tax Code tidak valid.");
            if (taxCode.IsRecoverable && taxCode.AppliesTo == TaxAppliesTo.Sales)
                throw new InvalidOperationException(
                    "Recoverable tax harus berlaku untuk Purchase/Both.");
            if (taxCode.AppliesTo != TaxAppliesTo.Purchase &&
                !taxCode.IsWithholding &&
                !taxCode.OutputTaxAccountId.HasValue)
                throw new InvalidOperationException(
                    "Output Tax Account wajib untuk pajak Sales.");
            if (taxCode.AppliesTo != TaxAppliesTo.Sales &&
                taxCode.IsRecoverable &&
                !taxCode.InputTaxAccountId.HasValue)
                throw new InvalidOperationException(
                    "Input Tax Account wajib untuk recoverable Purchase tax.");
            if (taxCode.IsWithholding &&
                !taxCode.PayableAccountId.HasValue &&
                !taxCode.ReceivableAccountId.HasValue)
                throw new InvalidOperationException(
                    "Withholding membutuhkan Payable atau Receivable Account.");
            if (entry.State == EntityState.Modified &&
                entry.Property(x => x.CalculationMethod).IsModified &&
                await TaxRateVersions.AsNoTracking().AnyAsync(
                    x => x.TaxCodeId == taxCode.Id,
                    cancellationToken))
                throw new InvalidOperationException(
                    "Calculation Method terkunci setelah Tax Rate pertama dibuat.");
        }

        foreach (var entry in ChangeTracker.Entries<TaxRateVersion>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            var rate = entry.Entity;
            if (rate.ValidTo < rate.ValidFrom)
                throw new InvalidOperationException(
                    "Periode Tax Rate tidak valid.");
            if (rate.RatePercentage.HasValue == rate.FixedAmount.HasValue)
                throw new InvalidOperationException(
                    "Tax Rate harus memiliki tepat satu nilai Percentage atau Fixed Amount.");
            if (rate.TaxableBaseNumerator < 0 || rate.TaxableBaseNumerator > 1000000 || rate.TaxableBaseDenominator <= 0 || rate.TaxableBaseDenominator > 1000000)
                throw new InvalidOperationException("DPP numerator/denominator is invalid.");
            if (rate.RatePercentage is < 0 or > 100 || rate.FixedAmount < 0)
                throw new InvalidOperationException("Nilai Tax Rate tidak valid.");
            if (entry.State == EntityState.Modified)
            {
                var previousStatus = entry.OriginalValues.GetValue<string>(
                    nameof(TaxRateVersion.Status));
                var validTransition =
                    previousStatus == rate.Status ||
                    previousStatus == TaxRateStatuses.Draft &&
                        rate.Status == TaxRateStatuses.PendingApproval ||
                    previousStatus == TaxRateStatuses.PendingApproval &&
                        rate.Status is TaxRateStatuses.Published or TaxRateStatuses.Rejected ||
                    previousStatus == TaxRateStatuses.Published &&
                        rate.Status == TaxRateStatuses.Superseded;
                if (!validTransition)
                    throw new InvalidOperationException(
                        $"Perubahan status Tax Rate {previousStatus} ke {rate.Status} tidak valid.");
                if (previousStatus != TaxRateStatuses.Draft &&
                    previousStatus == rate.Status &&
                    entry.Properties.Any(x =>
                        x.IsModified &&
                        x.Metadata.Name is not nameof(TaxRateVersion.UpdatedAt) and
                            not nameof(TaxRateVersion.UpdatedBy) and
                            not nameof(TaxRateVersion.Version)))
                    throw new InvalidOperationException(
                        "Tax Rate selain Draft bersifat immutable.");
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveFiscalAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<FiscalYear>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Fiscal Year tidak boleh dihapus fisik; gunakan soft delete Draft.");
            }
            var year = entry.Entity;
            if (!FiscalCalendarTypes.All.Contains(year.CalendarType) ||
                year.Status is not FiscalYearStatuses.Draft and
                    not FiscalYearStatuses.Open and
                    not FiscalYearStatuses.Closed ||
                year.EndDate < year.StartDate)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Fiscal Year tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(FiscalYear.Status));
                var validTransition =
                    originalStatus == year.Status ||
                    originalStatus == FiscalYearStatuses.Draft &&
                        year.Status == FiscalYearStatuses.Open ||
                    originalStatus == FiscalYearStatuses.Open &&
                        year.Status == FiscalYearStatuses.Closed ||
                    originalStatus == FiscalYearStatuses.Closed &&
                        year.Status == FiscalYearStatuses.Open;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Fiscal Year {originalStatus} ke {year.Status} tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<FiscalPeriod>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException("Fiscal Period harus diarsipkan, bukan dihapus fisik.");
            }
            var period = entry.Entity;
            if (period.ArchiveKey != (period.IsDeleted ? period.Id : Guid.Empty))
                throw new InvalidOperationException("Archive key Fiscal Period tidak valid.");
            if (period.IsDeleted)
            {
                var year = ChangeTracker.Entries<FiscalYear>().FirstOrDefault(x => x.Entity.Id == period.FiscalYearId)?.Entity
                    ?? await FiscalYears.AsNoTracking().SingleAsync(x => x.Id == period.FiscalYearId, cancellationToken);
                if (year.Status != FiscalYearStatuses.Draft || year.IsDeleted)
                    throw new InvalidOperationException("Fiscal Period hanya dapat diarsipkan pada Fiscal Year Draft aktif.");
                var remainingLocks = await FiscalPeriodModuleLocks.IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.FiscalPeriodId == period.Id && !x.IsDeleted).Select(x => x.Id).ToListAsync(cancellationToken);
                if (remainingLocks.Any(id => !ChangeTracker.Entries<FiscalPeriodModuleLock>()
                        .Any(x => x.Entity.Id == id && x.Entity.IsDeleted && x.Entity.DeletedBy == period.DeletedBy && x.Entity.DeletedAt == period.DeletedAt)))
                    throw new InvalidOperationException("Arsip Fiscal Period wajib menyertakan seluruh module lock dalam transaksi yang sama.");
            }
            if (!FiscalPeriodStatuses.All.Contains(period.Status) ||
                period.PeriodNo < 1 ||
                period.EndDate < period.StartDate)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Fiscal Period tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<FiscalPeriodModuleLock>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException("Module lock harus diarsipkan, bukan dihapus fisik.");
            }
            var parent = ChangeTracker.Entries<FiscalPeriod>().FirstOrDefault(x => x.Entity.Id == entry.Entity.FiscalPeriodId)?.Entity
                ?? await FiscalPeriods.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == entry.Entity.FiscalPeriodId, cancellationToken);
            if (entry.Entity.IsDeleted != parent.IsDeleted || entry.Entity.IsDeleted &&
                (entry.Entity.DeletedBy != parent.DeletedBy || entry.Entity.DeletedAt != parent.DeletedAt))
                throw new InvalidOperationException("Module lock mengikuti status arsip dan metadata Fiscal Period.");
            if (!FiscalModules.All.Contains(entry.Entity.Module) ||
                !FiscalPeriodStatuses.All.Contains(entry.Entity.Status))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Fiscal Period module lock tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<FiscalPeriodReopenRequest>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Permintaan reopen bersifat append-only.");
            }
            var request = entry.Entity;
            if (!FiscalReopenStatuses.All.Contains(request.Status) ||
                !FiscalPeriodStatuses.All.Contains(request.FromStatus) ||
                !FiscalPeriodStatuses.All.Contains(request.TargetStatus) ||
                FiscalPeriodStatuses.Rank(request.TargetStatus) >=
                FiscalPeriodStatuses.Rank(request.FromStatus))
            {
                throw new InvalidOperationException(
                    "Konfigurasi permintaan reopen tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(FiscalPeriodReopenRequest.Status));
                if (originalStatus != request.Status &&
                    (originalStatus != FiscalReopenStatuses.PendingApproval ||
                     request.Status is not FiscalReopenStatuses.Approved and
                         not FiscalReopenStatuses.Rejected))
                {
                    throw new InvalidOperationException(
                        "Transisi status permintaan reopen tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<FiscalClosingChecklistItem>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Checklist closing tidak boleh dihapus; gunakan status Cleared/Waived.");
            }
            if (!FiscalModules.All.Contains(entry.Entity.Module) ||
                !FiscalClosingChecklistKeys.All.Contains(entry.Entity.ChecklistKey) ||
                !FiscalClosingChecklistStatuses.All.Contains(entry.Entity.Status) ||
                entry.Entity.IssueCount < 0)
            {
                throw new InvalidOperationException(
                    "Konfigurasi checklist closing tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<FiscalPostingException>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Fiscal Posting Exception bersifat append-only.");
            }
            if (!FiscalModules.All.Contains(entry.Entity.Module) ||
                string.IsNullOrWhiteSpace(entry.Entity.Reason))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Fiscal Posting Exception tidak valid.");
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSavePaymentsAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<PaymentMethod>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Payment Method harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var method = entry.Entity;
                if (string.IsNullOrWhiteSpace(method.Code) ||
                    string.IsNullOrWhiteSpace(method.Name) ||
                    !PaymentMethodTypes.All.Contains(method.MethodType) ||
                    method.ClearingDays < 0)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Payment Method tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<OpenItem>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Open Item tidak boleh dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var item = entry.Entity;
                if (string.IsNullOrWhiteSpace(item.Number) ||
                    !OpenItemTypes.All.Contains(item.ItemType) ||
                    !OpenItemStatuses.All.Contains(item.Status) ||
                    item.OriginalAmount <= 0m ||
                    item.SettledAmount < 0m ||
                    item.NonCashSettledAmount < 0m || item.NonCashSettledAmount > item.SettledAmount ||
                    item.SettledAmount > item.OriginalAmount ||
                    item.DueDate < item.DocumentDate)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Open Item tidak valid.");
                }
                if (item.Status == OpenItemStatuses.Settled &&
                    item.SettledAmount != item.OriginalAmount)
                {
                    throw new InvalidOperationException(
                        "Open Item Settled harus memiliki settled amount penuh.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<Payment>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Payment tidak boleh dihapus fisik; gunakan cancel/reversal.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var payment = entry.Entity;
            if (payment.Status is not PaymentStatuses.Cancelled and not PaymentStatuses.Reversed &&
                (entry.State == EntityState.Added || entry.Property(nameof(Payment.CashBankAccountId)).IsModified ||
                 entry.Property(nameof(Payment.CurrencyId)).IsModified ||
                 entry.Property(nameof(Payment.Status)).IsModified && payment.Status is PaymentStatuses.PendingApproval or PaymentStatuses.Approved or PaymentStatuses.Posted))
            {
                var cashAccountError = await SOPDB.Finance.CashBankAccountPolicy.ValidateAsync(this, payment.CashBankAccountId, payment.CurrencyId, cancellationToken);
                if (cashAccountError is not null) throw new InvalidOperationException(cashAccountError);
            }
            if (string.IsNullOrWhiteSpace(payment.Number) ||
                !PaymentDirections.All.Contains(payment.Direction) ||
                !PaymentStatuses.All.Contains(payment.Status) ||
                payment.Amount <= 0m ||
                payment.FeeAmount < 0m || payment.Direction == PaymentDirections.Inbound && payment.FeeAmount > payment.Amount ||
                payment.AppliedAmount < 0m ||
                payment.AppliedAmount > payment.Amount ||
                payment.ExchangeRateSnapshot <= 0m ||
                payment.ValueDate < payment.TransactionDate)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Payment tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(Payment.Status));
                if (originalStatus == PaymentStatuses.Draft && payment.WithholdingAmount > 0 && entry.Properties.Any(x => x.IsModified && x.Metadata.Name is
                    nameof(Payment.Direction) or nameof(Payment.BranchId) or nameof(Payment.BusinessPartnerId) or nameof(Payment.CurrencyId) or
                    nameof(Payment.Amount) or nameof(Payment.ExchangeRateSnapshot) or nameof(Payment.TransactionDate) or nameof(Payment.ValueDate)))
                    throw new InvalidOperationException("Cancel Draft withholding before changing payment source, dates, currency or gross amount.");
                var validTransition =
                    originalStatus == payment.Status ||
                    originalStatus == PaymentStatuses.Draft &&
                    payment.Status is PaymentStatuses.PendingApproval or
                        PaymentStatuses.Cancelled ||
                    originalStatus == PaymentStatuses.PendingApproval &&
                    payment.Status is PaymentStatuses.Approved or
                        PaymentStatuses.Cancelled or PaymentStatuses.Draft ||
                    originalStatus == PaymentStatuses.Approved &&
                    payment.Status is PaymentStatuses.Cancelled or PaymentStatuses.Posted ||
                    originalStatus == PaymentStatuses.Posted && payment.Status == PaymentStatuses.Reversed &&
                    payment.ReversalJournalEntryId.HasValue && payment.ReversalDate.HasValue &&
                    !string.IsNullOrWhiteSpace(payment.ReversalReason) && payment.ReversedBy.HasValue && payment.ReversedAt.HasValue;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Payment {originalStatus} ke {payment.Status} tidak valid.");
                }
                if (originalStatus is PaymentStatuses.Posted or
                    PaymentStatuses.Reversed)
                {
                    if (originalStatus == PaymentStatuses.Reversed || payment.Status != PaymentStatuses.Reversed || entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not
                        nameof(Payment.Status) and not nameof(Payment.ReversalJournalEntryId) and not nameof(Payment.ReversalDate) and not
                        nameof(Payment.ReversalReason) and not nameof(Payment.ReversedAt) and not nameof(Payment.ReversedBy) and not
                        nameof(Payment.UpdatedAt) and not nameof(Payment.UpdatedBy) and not nameof(Payment.Version)))
                        throw new InvalidOperationException("Payment Posted/Reversed immutable; gunakan reversal dengan histori.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PaymentAllocation>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            var paymentStatus = ChangeTracker.Entries<Payment>()
                .Where(x => x.Entity.Id == entry.Entity.PaymentId)
                .Select(x => x.Entity.Status)
                .FirstOrDefault() ??
                await Payments.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.PaymentId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            var postingFx=entry.State==EntityState.Modified&&entry.Properties.All(x=>!x.IsModified||x.Metadata.Name is nameof(PaymentAllocation.RealizedFxGainLoss) or nameof(PaymentAllocation.Version))&&
                ChangeTracker.Entries<Payment>().Any(x=>x.Entity.Id==entry.Entity.PaymentId&&x.State==EntityState.Modified&&x.Entity.Status==PaymentStatuses.Posted&&
                    x.OriginalValues.GetValue<string>(nameof(Payment.Status))==PaymentStatuses.Approved)&&
                ChangeTracker.Entries<SOPMODEL.Entities.Distribution.OpenItemSettlementEvent>().Any(x=>x.State==EntityState.Added&&x.Entity.SourceType=="Payment"&&
                    x.Entity.SourceId==entry.Entity.PaymentId&&x.Entity.OpenItemId==entry.Entity.OpenItemId&&x.Entity.Amount>0&&x.Entity.BaseAmount.HasValue);
            if (paymentStatus != PaymentStatuses.Draft&&!postingFx)
            {
                throw new InvalidOperationException(
                    "Allocation Payment hanya dapat diubah saat Payment Draft.");
            }
            if (entry.State != EntityState.Deleted)
            {
                var allocation = entry.Entity;
                if (entry.State == EntityState.Modified && allocation.WithholdingAmount != 0 &&
                    entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not nameof(PaymentAllocation.WithholdingAmount) and not nameof(PaymentAllocation.Version)))
                    throw new InvalidOperationException("Cancel Draft withholding before changing or archiving its source allocation.");
                if (allocation.LineNumber <= 0 ||
                    allocation.Amount <= 0m || allocation.FeeAmount < 0m ||
                    allocation.DiscountAmount < 0m ||
                    allocation.WriteOffAmount < 0m ||
                    allocation.ExchangeRateSnapshot <= 0m)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Allocation Payment tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PaymentInstrument>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            var paymentStatus = ChangeTracker.Entries<Payment>()
                .Where(x => x.Entity.Id == entry.Entity.PaymentId)
                .Select(x => x.Entity.Status)
                .FirstOrDefault() ??
                await Payments.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.PaymentId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            if (paymentStatus is PaymentStatuses.Cancelled or
                PaymentStatuses.Reversed)
            {
                throw new InvalidOperationException(
                    "Instrument Payment tidak dapat diubah setelah Payment dibatalkan/reversed.");
            }
            if (entry.State != EntityState.Deleted)
            {
                var instrument = entry.Entity;
                if (!PaymentMethodTypes.All.Contains(instrument.InstrumentType) ||
                    !PaymentInstrumentStatuses.All.Contains(instrument.Status) ||
                    string.IsNullOrWhiteSpace(instrument.InstrumentNumber) ||
                    instrument.Amount <= 0m ||
                    instrument.DueDate < instrument.IssueDate)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Instrument Payment tidak valid.");
                }
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSavePurchasingAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<PurchaseRequest>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Purchase Request tidak boleh dihapus fisik; gunakan cancel/close.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var request = entry.Entity;
            if (string.IsNullOrWhiteSpace(request.Number) ||
                !PurchaseRequestStatuses.All.Contains(request.Status) ||
                request.RequiredDate < request.RequestDate ||
                request.EstimatedTotal < 0m ||
                string.IsNullOrWhiteSpace(request.SourceType))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Purchase Request tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(PurchaseRequest.Status));
                var validTransition =
                    originalStatus == request.Status ||
                    originalStatus == PurchaseRequestStatuses.Draft &&
                    request.Status is PurchaseRequestStatuses.PendingApproval or
                        PurchaseRequestStatuses.Cancelled ||
                    originalStatus == PurchaseRequestStatuses.PendingApproval &&
                    request.Status is PurchaseRequestStatuses.Approved or
                        PurchaseRequestStatuses.Draft or
                        PurchaseRequestStatuses.Rejected or
                        PurchaseRequestStatuses.Cancelled ||
                    originalStatus == PurchaseRequestStatuses.Approved &&
                    request.Status is PurchaseRequestStatuses.PartiallySourced or
                        PurchaseRequestStatuses.FullySourced or
                        PurchaseRequestStatuses.Closed or
                        PurchaseRequestStatuses.Cancelled ||
                    originalStatus == PurchaseRequestStatuses.PartiallySourced &&
                    request.Status is PurchaseRequestStatuses.FullySourced or
                        PurchaseRequestStatuses.Closed or
                        PurchaseRequestStatuses.Cancelled ||
                    originalStatus == PurchaseRequestStatuses.FullySourced &&
                    request.Status is PurchaseRequestStatuses.Closed or
                        PurchaseRequestStatuses.Cancelled;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Purchase Request {originalStatus} ke {request.Status} tidak valid.");
                }
                if (originalStatus is PurchaseRequestStatuses.Closed or
                    PurchaseRequestStatuses.Cancelled)
                {
                    throw new InvalidOperationException(
                        "Purchase Request Closed/Cancelled immutable.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PurchaseRequestLine>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            var requestStatus = ChangeTracker.Entries<PurchaseRequest>()
                .Where(x => x.Entity.Id == entry.Entity.PurchaseRequestId)
                .Select(x => x.Entity.Status)
                .FirstOrDefault() ??
                await PurchaseRequests.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.PurchaseRequestId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            if (entry.State == EntityState.Deleted &&
                requestStatus != PurchaseRequestStatuses.Draft)
            {
                throw new InvalidOperationException(
                    "Line Purchase Request hanya dapat dihapus saat Draft.");
            }
            if (entry.State != EntityState.Deleted)
            {
                var line = entry.Entity;
                if (line.LineNumber <= 0 ||
                    !PurchaseNeedTypes.All.Contains(line.NeedType) ||
                    string.IsNullOrWhiteSpace(line.Uom) ||
                    line.RequestedQuantity <= 0m ||
                    line.SourcedQuantity < 0m ||
                    line.SourcedQuantity > line.RequestedQuantity ||
                    line.EstimatedUnitPrice < 0m)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi line Purchase Request tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PurchaseOrder>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Purchase Order tidak boleh dihapus fisik; gunakan cancel/close/revision.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var order = entry.Entity;
            if (string.IsNullOrWhiteSpace(order.Number) ||
                !PurchaseOrderStatuses.All.Contains(order.Status) ||
                order.RequiredDate < order.OrderDate ||
                order.ExchangeRateSnapshot <= 0m ||
                order.SubtotalAmount < 0m ||
                order.DiscountAmount < 0m ||
                order.TaxAmount < 0m ||
                order.FreightAmount < 0m ||
                order.TotalAmount < 0m ||
                order.ReceivedAmount < 0m ||
                order.InvoicedAmount < 0m)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Purchase Order tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(PurchaseOrder.Status));
                var validTransition =
                    originalStatus == order.Status ||
                    originalStatus == PurchaseOrderStatuses.Draft &&
                    order.Status is PurchaseOrderStatuses.PendingApproval or
                        PurchaseOrderStatuses.Approved or
                        PurchaseOrderStatuses.Cancelled ||
                    originalStatus == PurchaseOrderStatuses.PendingApproval &&
                    order.Status is PurchaseOrderStatuses.Approved or
                        PurchaseOrderStatuses.Cancelled ||
                    originalStatus == PurchaseOrderStatuses.Approved &&
                    order.Status is PurchaseOrderStatuses.PartiallyReceived or
                        PurchaseOrderStatuses.Received or
                        PurchaseOrderStatuses.Closed or
                        PurchaseOrderStatuses.Cancelled ||
                    originalStatus == PurchaseOrderStatuses.PartiallyReceived &&
                    order.Status is PurchaseOrderStatuses.Received or
                        PurchaseOrderStatuses.PartiallyInvoiced or
                        PurchaseOrderStatuses.Invoiced or
                        PurchaseOrderStatuses.Closed or
                        PurchaseOrderStatuses.Cancelled ||
                    originalStatus == PurchaseOrderStatuses.Received &&
                    order.Status is PurchaseOrderStatuses.PartiallyInvoiced or
                        PurchaseOrderStatuses.Invoiced or
                        PurchaseOrderStatuses.Closed or
                        PurchaseOrderStatuses.Cancelled ||
                    originalStatus == PurchaseOrderStatuses.PartiallyInvoiced &&
                    order.Status is PurchaseOrderStatuses.Invoiced or
                        PurchaseOrderStatuses.Closed or
                        PurchaseOrderStatuses.Cancelled ||
                    originalStatus == PurchaseOrderStatuses.Invoiced &&
                    order.Status is PurchaseOrderStatuses.Closed or
                        PurchaseOrderStatuses.Cancelled;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Purchase Order {originalStatus} ke {order.Status} tidak valid.");
                }
                if (originalStatus is PurchaseOrderStatuses.Closed or
                    PurchaseOrderStatuses.Cancelled)
                {
                    throw new InvalidOperationException(
                        "Purchase Order Closed/Cancelled immutable.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PurchaseOrderLine>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            var orderStatus = ChangeTracker.Entries<PurchaseOrder>()
                .Where(x => x.Entity.Id == entry.Entity.PurchaseOrderId)
                .Select(x => x.Entity.Status)
                .FirstOrDefault() ??
                await PurchaseOrders.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.PurchaseOrderId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            if (entry.State == EntityState.Deleted &&
                orderStatus != PurchaseOrderStatuses.Draft)
            {
                throw new InvalidOperationException(
                    "Line Purchase Order hanya dapat dihapus saat Draft.");
            }
            if (entry.State != EntityState.Deleted)
            {
                var line = entry.Entity;
                if (line.LineNumber <= 0 ||
                    !PurchaseNeedTypes.All.Contains(line.NeedType) ||
                    string.IsNullOrWhiteSpace(line.Uom) ||
                    line.OrderedQuantity <= 0m ||
                    line.ReceivedQuantity < 0m ||
                    line.InvoicedQuantity < 0m ||
                    line.CancelledQuantity < 0m ||
                    line.ReceivedQuantity + line.CancelledQuantity >
                        line.OrderedQuantity ||
                    line.InvoicedQuantity > line.ReceivedQuantity ||
                    line.UnitPrice < 0m ||
                    line.DiscountAmount < 0m ||
                    line.TaxAmount < 0m ||
                    line.LineTotal < 0m)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi line Purchase Order tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PurchaseReceipt>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Purchase Receipt tidak boleh dihapus fisik; gunakan correction/reversal.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var receipt = entry.Entity;
            if (string.IsNullOrWhiteSpace(receipt.Number) ||
                !PurchaseReceiptTypes.All.Contains(receipt.ReceiptType) ||
                !PurchaseReceiptStatuses.All.Contains(receipt.Status) ||
                receipt.AcceptedAmount < 0m)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Purchase Receipt tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(PurchaseReceipt.Status));
                var validTransition =
                    originalStatus == receipt.Status ||
                    originalStatus == PurchaseReceiptStatuses.Draft &&
                    receipt.Status is PurchaseReceiptStatuses.Posted or
                        PurchaseReceiptStatuses.Cancelled ||
                    originalStatus == PurchaseReceiptStatuses.Posted &&
                    receipt.Status == PurchaseReceiptStatuses.Cancelled;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Purchase Receipt {originalStatus} ke {receipt.Status} tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<PurchaseReceiptLine>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State != EntityState.Added)
            {
                var receiptStatus = ChangeTracker.Entries<PurchaseReceipt>()
                    .Where(x => x.Entity.Id == entry.Entity.PurchaseReceiptId)
                    .Select(x => x.Entity.Status)
                    .FirstOrDefault() ??
                    await PurchaseReceipts.AsNoTracking()
                        .Where(x => x.Id == entry.Entity.PurchaseReceiptId)
                        .Select(x => x.Status)
                        .SingleOrDefaultAsync(cancellationToken);
                if (receiptStatus == PurchaseReceiptStatuses.Posted)
                {
                    throw new InvalidOperationException(
                        "Line Purchase Receipt Posted immutable.");
                }
            }
            if (entry.State != EntityState.Deleted)
            {
                var line = entry.Entity;
                if (line.LineNumber <= 0 ||
                    string.IsNullOrWhiteSpace(line.Uom) ||
                    line.ReceivedQuantity <= 0m ||
                    line.AcceptedQuantity < 0m ||
                    line.RejectedQuantity < 0m ||
                    line.AcceptedQuantity + line.RejectedQuantity !=
                        line.ReceivedQuantity ||
                    line.UnitCost < 0m ||
                    line.LineAmount < 0m)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi line Purchase Receipt tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<SupplierInvoice>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Supplier Invoice tidak boleh dihapus fisik; gunakan cancel/reversal.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var invoice = entry.Entity;
            ValidateInvoiceTaxSnapshot(invoice.TaxCalculationSnapshotJson, invoice.InvoiceDate, invoice.SubtotalAmount, invoice.TaxAmount);
            if (string.IsNullOrWhiteSpace(invoice.Number) ||
                string.IsNullOrWhiteSpace(invoice.SupplierInvoiceNumber) ||
                !SupplierInvoiceStatuses.All.Contains(invoice.Status) ||
                invoice.DueDate < invoice.InvoiceDate ||
                invoice.SubtotalAmount < 0m ||
                invoice.TaxAmount < 0m ||
                invoice.FreightAmount < 0m ||
                invoice.TotalAmount <= 0m)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Supplier Invoice tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(SupplierInvoice.Status));
                var validTransition =
                    originalStatus == invoice.Status ||
                    originalStatus == SupplierInvoiceStatuses.Draft &&
                    invoice.Status is SupplierInvoiceStatuses.Matched or
                        SupplierInvoiceStatuses.PendingApproval or
                        SupplierInvoiceStatuses.Cancelled ||
                    originalStatus == SupplierInvoiceStatuses.Matched &&
                    invoice.Status is SupplierInvoiceStatuses.Approved or
                        SupplierInvoiceStatuses.Cancelled ||
                    originalStatus == SupplierInvoiceStatuses.PendingApproval &&
                    invoice.Status is SupplierInvoiceStatuses.Approved or
                        SupplierInvoiceStatuses.Cancelled ||
                    originalStatus == SupplierInvoiceStatuses.Approved &&
                    invoice.Status is SupplierInvoiceStatuses.Posted or
                        SupplierInvoiceStatuses.Cancelled ||
                    originalStatus == SupplierInvoiceStatuses.Posted &&
                    invoice.Status == SupplierInvoiceStatuses.Reversed;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Supplier Invoice {originalStatus} ke {invoice.Status} tidak valid.");
                }
                if (originalStatus == SupplierInvoiceStatuses.Reversed)
                {
                    throw new InvalidOperationException(
                        "Supplier Invoice Reversed immutable.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<SupplierInvoiceLine>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State != EntityState.Added)
            {
                var invoiceStatus = ChangeTracker.Entries<SupplierInvoice>()
                    .Where(x => x.Entity.Id == entry.Entity.SupplierInvoiceId)
                    .Select(x => x.Entity.Status)
                    .FirstOrDefault() ??
                    await SupplierInvoices.AsNoTracking()
                        .Where(x => x.Id == entry.Entity.SupplierInvoiceId)
                        .Select(x => x.Status)
                        .SingleOrDefaultAsync(cancellationToken);
                if (invoiceStatus != SupplierInvoiceStatuses.Draft)
                {
                    throw new InvalidOperationException(
                        "Line Supplier Invoice hanya dapat diubah saat Draft.");
                }
            }
            if (entry.State != EntityState.Deleted)
            {
                var line = entry.Entity;
                if (line.LineNumber <= 0 ||
                    string.IsNullOrWhiteSpace(line.Uom) ||
                    line.Quantity <= 0m ||
                    line.UnitPrice < 0m ||
                    line.TaxAmount < 0m ||
                    line.LineTotal <= 0m)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi line Supplier Invoice tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<ThreeWayMatch>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Three-way match bersifat append-only pada slice ini.");
            }
            if (entry.State == EntityState.Added &&
                !ThreeWayMatchStatuses.All.Contains(entry.Entity.Status))
            {
                throw new InvalidOperationException(
                    "Status three-way match tidak valid.");
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveServiceAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<ServiceCase>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Case harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }

            var serviceCase = entry.Entity;
            if (string.IsNullOrWhiteSpace(serviceCase.Number) ||
                string.IsNullOrWhiteSpace(serviceCase.Subject) ||
                string.IsNullOrWhiteSpace(serviceCase.Description) ||
                !ServiceCaseStatuses.All.Contains(serviceCase.Status) ||
                !ServiceCasePriorities.All.Contains(serviceCase.Priority) ||
                !ServiceCaseOrigins.All.Contains(serviceCase.Origin) ||
                !IsJsonObject(serviceCase.CustomData) ||
                serviceCase.TargetResolutionAt <= serviceCase.ReportedAt)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Case tidak valid.");
            }
            if (serviceCase.Status is ServiceCaseStatuses.Resolved or
                    ServiceCaseStatuses.Closed &&
                (serviceCase.ResolvedAt is null ||
                 serviceCase.ResolvedBy is null ||
                 string.IsNullOrWhiteSpace(serviceCase.ResolutionNote)))
            {
                throw new InvalidOperationException(
                    "Case Resolved/Closed wajib memiliki resolution audit dan note.");
            }
            if (serviceCase.Status is ServiceCaseStatuses.Closed or
                    ServiceCaseStatuses.Cancelled &&
                (serviceCase.ClosedAt is null ||
                 serviceCase.ClosedBy is null ||
                 string.IsNullOrWhiteSpace(serviceCase.ResolutionNote)))
            {
                throw new InvalidOperationException(
                    "Case Closed/Cancelled wajib memiliki closure audit dan note.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues
                    .GetValue<string>(nameof(ServiceCase.Status));
                if (originalStatus != serviceCase.Status)
                {
                    var validTransition = originalStatus switch
                    {
                        ServiceCaseStatuses.New => serviceCase.Status is
                            ServiceCaseStatuses.InProgress or
                            ServiceCaseStatuses.OnHold or
                            ServiceCaseStatuses.Resolved or
                            ServiceCaseStatuses.Cancelled,
                        ServiceCaseStatuses.InProgress => serviceCase.Status is
                            ServiceCaseStatuses.OnHold or
                            ServiceCaseStatuses.Resolved or
                            ServiceCaseStatuses.Cancelled,
                        ServiceCaseStatuses.OnHold => serviceCase.Status is
                            ServiceCaseStatuses.InProgress or
                            ServiceCaseStatuses.Resolved or
                            ServiceCaseStatuses.Cancelled,
                        ServiceCaseStatuses.Resolved => serviceCase.Status is
                            ServiceCaseStatuses.InProgress or
                            ServiceCaseStatuses.Closed,
                        _ => false
                    };
                    if (!validTransition)
                    {
                        throw new InvalidOperationException(
                            $"Perubahan status Case {originalStatus} ke {serviceCase.Status} tidak valid.");
                    }
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<WorkOrder>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Work Order harus diarsipkan/cancel, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }

            var workOrder = entry.Entity;
            if (string.IsNullOrWhiteSpace(workOrder.Number) ||
                string.IsNullOrWhiteSpace(workOrder.Subject) ||
                string.IsNullOrWhiteSpace(workOrder.Description) ||
                string.IsNullOrWhiteSpace(workOrder.ServiceAddress) ||
                !WorkOrderTypes.All.Contains(workOrder.WorkType) ||
                !WorkOrderStatuses.All.Contains(workOrder.Status) ||
                !ServiceCasePriorities.All.Contains(workOrder.Priority) ||
                workOrder.ScheduledStart.HasValue != workOrder.ScheduledEnd.HasValue ||
                workOrder.ScheduledEnd <= workOrder.ScheduledStart)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Work Order tidak valid.");
            }
            if (workOrder.Status == WorkOrderStatuses.Scheduled &&
                (!workOrder.ScheduledStart.HasValue ||
                 !workOrder.ScheduledEnd.HasValue))
            {
                throw new InvalidOperationException(
                    "Work Order Scheduled wajib memiliki jadwal lengkap.");
            }
            if (workOrder.Status == WorkOrderStatuses.Completed &&
                (workOrder.ActualStart is null ||
                 workOrder.CompletedAt is null ||
                 workOrder.CompletedBy is null ||
                 string.IsNullOrWhiteSpace(workOrder.CompletionNote)))
            {
                throw new InvalidOperationException(
                    "Work Order Completed wajib memiliki completion audit dan note.");
            }
            if (workOrder.Status == WorkOrderStatuses.Cancelled &&
                (workOrder.CancelledAt is null ||
                 workOrder.CancelledBy is null ||
                 string.IsNullOrWhiteSpace(workOrder.CancellationReason)))
            {
                throw new InvalidOperationException(
                    "Work Order Cancelled wajib memiliki cancellation audit dan reason.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues
                    .GetValue<string>(nameof(WorkOrder.Status));
                if (originalStatus != workOrder.Status)
                {
                    var validTransition = originalStatus switch
                    {
                        WorkOrderStatuses.Draft => workOrder.Status is
                            WorkOrderStatuses.Scheduled or
                            WorkOrderStatuses.Cancelled,
                        WorkOrderStatuses.Scheduled => workOrder.Status is
                            WorkOrderStatuses.InProgress or
                            WorkOrderStatuses.OnHold or
                            WorkOrderStatuses.Cancelled,
                        WorkOrderStatuses.InProgress => workOrder.Status is
                            WorkOrderStatuses.OnHold or
                            WorkOrderStatuses.Completed or
                            WorkOrderStatuses.Cancelled,
                        WorkOrderStatuses.OnHold => workOrder.Status is
                            WorkOrderStatuses.Scheduled or
                            WorkOrderStatuses.InProgress or
                            WorkOrderStatuses.Cancelled,
                        _ => false
                    };
                    if (!validTransition)
                    {
                        throw new InvalidOperationException(
                            $"Perubahan status Work Order {originalStatus} ke {workOrder.Status} tidak valid.");
                    }
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<ServiceAssignment>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Service Assignment harus diarsipkan/cancel, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }

            var assignment = entry.Entity;
            if (assignment.SequenceNumber <= 0 ||
                string.IsNullOrWhiteSpace(assignment.Instructions) ||
                !ServiceAssignmentRoles.All.Contains(assignment.Role) ||
                !ServiceAssignmentStatuses.All.Contains(assignment.Status) ||
                assignment.ScheduledEnd <= assignment.ScheduledStart)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Service Assignment tidak valid.");
            }
            if (assignment.Status is ServiceAssignmentStatuses.InProgress or
                    ServiceAssignmentStatuses.Completed &&
                assignment.ActualStart is null)
            {
                throw new InvalidOperationException(
                    "Service Assignment In Progress/Completed wajib memiliki actual start.");
            }
            if (ServiceAssignmentStatuses.IsTerminal(assignment.Status) &&
                (assignment.ActualEnd is null ||
                 string.IsNullOrWhiteSpace(assignment.OutcomeNote)))
            {
                throw new InvalidOperationException(
                    "Service Assignment terminal wajib memiliki actual end dan outcome note.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues
                    .GetValue<string>(nameof(ServiceAssignment.Status));
                if (originalStatus != assignment.Status)
                {
                    var validTransition = originalStatus switch
                    {
                        ServiceAssignmentStatuses.Assigned => assignment.Status is
                            ServiceAssignmentStatuses.Accepted or
                            ServiceAssignmentStatuses.Declined or
                            ServiceAssignmentStatuses.Cancelled,
                        ServiceAssignmentStatuses.Accepted => assignment.Status is
                            ServiceAssignmentStatuses.InProgress or
                            ServiceAssignmentStatuses.Cancelled,
                        ServiceAssignmentStatuses.InProgress => assignment.Status is
                            ServiceAssignmentStatuses.Completed or
                            ServiceAssignmentStatuses.Cancelled,
                        _ => false
                    };
                    if (!validTransition)
                    {
                        throw new InvalidOperationException(
                            $"Perubahan status Service Assignment {originalStatus} ke {assignment.Status} tidak valid.");
                    }
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<WorkOrderLineItem>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Work Order Line Item harus diarsipkan/cancel, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }

            var line = entry.Entity;
            if (line.LineNumber <= 0 ||
                string.IsNullOrWhiteSpace(line.Description) ||
                string.IsNullOrWhiteSpace(line.Uom) ||
                !WorkOrderLineItemTypes.All.Contains(line.ItemType) ||
                !WorkOrderLineItemStatuses.All.Contains(line.Status) ||
                line.PlannedQuantity <= 0m ||
                line.ActualQuantity < 0m ||
                line.UnitCost < 0m ||
                line.PlannedCost != decimal.Round(
                    line.PlannedQuantity * line.UnitCost,
                    2,
                    MidpointRounding.AwayFromZero) ||
                !line.MaterialLedgerId.HasValue && line.ActualCost != decimal.Round(
                    line.ActualQuantity * line.UnitCost,
                    2,
                    MidpointRounding.AwayFromZero))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Work Order Line Item tidak valid.");
            }
            if (line.ItemType is WorkOrderLineItemTypes.Material or
                    WorkOrderLineItemTypes.Service &&
                line.ProductId is null)
            {
                throw new InvalidOperationException(
                    "Line Item Material/Service wajib memiliki Product.");
            }
            if (line.Status is WorkOrderLineItemStatuses.InProgress or
                    WorkOrderLineItemStatuses.Completed &&
                line.ActualStart is null)
            {
                throw new InvalidOperationException(
                    "Line Item In Progress/Completed wajib memiliki actual start.");
            }
            if (WorkOrderLineItemStatuses.IsTerminal(line.Status) &&
                (line.ActualEnd is null ||
                 string.IsNullOrWhiteSpace(line.OutcomeNote)))
            {
                throw new InvalidOperationException(
                    "Line Item terminal wajib memiliki actual end dan outcome note.");
            }
            if (line.Status == WorkOrderLineItemStatuses.Completed &&
                line.ActualQuantity <= 0m)
            {
                throw new InvalidOperationException(
                    "Line Item Completed wajib memiliki actual quantity.");
            }
            if (line.MaterialLedgerId.HasValue)
            {
                var movement = StockLedgerEntries.Local.SingleOrDefault(x => x.Id == line.MaterialLedgerId) ??
                    await StockLedgerEntries.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == line.MaterialLedgerId, cancellationToken);
                if (line.ItemType != WorkOrderLineItemTypes.Material || line.Status != WorkOrderLineItemStatuses.Completed ||
                    !line.MaterialActualUnitCost.HasValue || line.MaterialActualUnitCost < 0 || !line.MaterialPostingDate.HasValue ||
                    string.IsNullOrWhiteSpace(line.MaterialShelf) || movement is null || movement.SourceType != "WorkOrderMaterial" ||
                    movement.MovementType != "WorkOrderMaterialIssue" || movement.Status != "Posted" || movement.ProductId != line.ProductId ||
                    movement.WarehouseId != line.MaterialWarehouseId || movement.StockLotSerialId != line.MaterialStockLotSerialId ||
                    movement.Shelf != line.MaterialShelf || DateOnly.FromDateTime(movement.PostedAt) != line.MaterialPostingDate ||
                    movement.Quantity != -line.ActualQuantity || decimal.Round(movement.UnitCost, 6, MidpointRounding.AwayFromZero) != line.MaterialActualUnitCost ||
                    movement.IdempotencyKey != "work-order-material:" + line.Id.ToString("N"))
                    throw new InvalidOperationException("Completed stock material requires its matching posted valuation movement.");
                var allocated = await InventoryCostAllocations.AsNoTracking().Where(x => x.IssueLedgerId == line.MaterialLedgerId).SumAsync(x => x.Quantity * x.UnitCost, cancellationToken);
                allocated += InventoryCostAllocations.Local.Where(x => Entry(x).State == EntityState.Added && x.IssueLedgerId == line.MaterialLedgerId).Sum(x => x.Quantity * x.UnitCost);
                if (line.ActualCost != decimal.Round(allocated, 2, MidpointRounding.AwayFromZero))
                    throw new InvalidOperationException("Material actual cost must equal its consumed valuation allocations.");
            }
            if (line.Status == WorkOrderLineItemStatuses.Completed && line.ItemType == WorkOrderLineItemTypes.Material &&
                !line.MaterialLedgerId.HasValue && await Products.AnyAsync(x => x.Id == line.ProductId && x.IsInventoryItem, cancellationToken))
                throw new InvalidOperationException("Stock material completion must post its inventory consumption atomically.");
            if (entry.State == EntityState.Modified)
            {
                if (entry.OriginalValues.GetValue<Guid?>(nameof(WorkOrderLineItem.MaterialLedgerId)).HasValue &&
                    entry.Properties.Any(x => x.IsModified))
                    throw new InvalidOperationException("Posted material consumption is immutable. Use a correction document.");
                var originalStatus = entry.OriginalValues
                    .GetValue<string>(nameof(WorkOrderLineItem.Status));
                if (originalStatus != line.Status)
                {
                    var validTransition = originalStatus switch
                    {
                        WorkOrderLineItemStatuses.Planned => line.Status is
                            WorkOrderLineItemStatuses.InProgress or
                            WorkOrderLineItemStatuses.Completed or
                            WorkOrderLineItemStatuses.Cancelled,
                        WorkOrderLineItemStatuses.InProgress => line.Status is
                            WorkOrderLineItemStatuses.Completed or
                            WorkOrderLineItemStatuses.Cancelled,
                        _ => false
                    };
                    if (!validTransition)
                    {
                        throw new InvalidOperationException(
                            $"Perubahan status Work Order Line Item {originalStatus} ke {line.Status} tidak valid.");
                    }
                }
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveCrmAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<Lead>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Lead harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var lead = entry.Entity;
            if (string.IsNullOrWhiteSpace(lead.Number) ||
                string.IsNullOrWhiteSpace(lead.Name) ||
                !LeadStatuses.All.Contains(lead.Status) ||
                (string.IsNullOrWhiteSpace(lead.Email) &&
                 string.IsNullOrWhiteSpace(lead.Phone)) ||
                lead.Score is < 0 or > 100 ||
                lead.EstimatedValue < 0m)
            {
                throw new InvalidOperationException(
                    "Konfigurasi Lead tidak valid.");
            }
            if (lead.Status == LeadStatuses.Converted &&
                (!lead.ConvertedBusinessPartnerId.HasValue ||
                 !lead.ConvertedOpportunityId.HasValue ||
                 !lead.ConvertedAt.HasValue ||
                 !lead.ConvertedBy.HasValue))
            {
                throw new InvalidOperationException(
                    "Lead Converted wajib memiliki Business Partner, Opportunity, dan conversion audit.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<Opportunity>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Opportunity harus diarsipkan/cancel, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var opportunity = entry.Entity;
            if (string.IsNullOrWhiteSpace(opportunity.Number) ||
                string.IsNullOrWhiteSpace(opportunity.Title) ||
                !OpportunityStages.All.Contains(opportunity.Stage) ||
                !OpportunityStatuses.All.Contains(opportunity.Status) ||
                opportunity.Probability is < 0 or > 100 ||
                opportunity.EstimatedValue < 0 ||
                opportunity.LeadScore is < 0 or > 100 ||
                string.IsNullOrWhiteSpace(opportunity.Source) ||
                !IsJsonObject(opportunity.CustomData))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Opportunity tidak valid.");
            }
            if (opportunity.Status == OpportunityStatuses.Open &&
                !OpportunityStages.OpenStages.Contains(opportunity.Stage))
            {
                throw new InvalidOperationException(
                    "Opportunity Open wajib memakai stage pipeline aktif.");
            }
            if ((opportunity.Status is OpportunityStatuses.Won or
                    OpportunityStatuses.Lost) &&
                (opportunity.ClosedAt is null ||
                 opportunity.ClosedBy is null ||
                 string.IsNullOrWhiteSpace(opportunity.WonLostReason)))
            {
                throw new InvalidOperationException(
                    "Opportunity Won/Lost wajib memiliki closed audit dan reason.");
            }
            if (opportunity.Status == OpportunityStatuses.Won &&
                (opportunity.Stage != OpportunityStages.Won ||
                 opportunity.Probability != 100))
            {
                throw new InvalidOperationException(
                    "Opportunity Won wajib stage Won dan probability 100.");
            }
            if (opportunity.Status == OpportunityStatuses.Lost &&
                (opportunity.Stage != OpportunityStages.Lost ||
                 opportunity.Probability != 0))
            {
                throw new InvalidOperationException(
                    "Opportunity Lost wajib stage Lost dan probability 0.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<OpportunityActivity>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Opportunity Activity bersifat append-only pada slice ini.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var activity = entry.Entity;
                if (activity.SequenceNumber < 1 ||
                    string.IsNullOrWhiteSpace(activity.Subject) ||
                    !OpportunityActivityTypes.All.Contains(activity.ActivityType) ||
                    !OpportunityActivityStatuses.All.Contains(activity.Status))
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Opportunity Activity tidak valid.");
                }
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveSalesAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<Quotation>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Quotation harus dicancel/diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var quotation = entry.Entity;
            if (string.IsNullOrWhiteSpace(quotation.Number) ||
                !QuotationStatuses.All.Contains(quotation.Status) ||
                quotation.RevisionNumber < 1 ||
                quotation.ValidUntil.Date < quotation.QuotationDate.Date ||
                quotation.ExchangeRate <= 0 ||
                quotation.Subtotal < 0 ||
                quotation.HeaderDiscountAmount < 0 ||
                quotation.HeaderDiscountAmount > quotation.Subtotal ||
                quotation.TaxAmount < 0 ||
                quotation.GrandTotal < 0 ||
                !IsJsonObject(quotation.CustomData))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Quotation tidak valid.");
            }
            if (quotation.Status == QuotationStatuses.PendingApproval &&
                !quotation.RequiresApproval)
            {
                throw new InvalidOperationException(
                    "Quotation PendingApproval wajib memiliki approval reason/flag.");
            }
            if (quotation.Status == QuotationStatuses.Accepted &&
                (quotation.AcceptedAt is null || quotation.AcceptedBy is null))
            {
                throw new InvalidOperationException(
                    "Quotation Accepted wajib memiliki accepted audit.");
            }
            if (quotation.Status == QuotationStatuses.Cancelled &&
                (quotation.CancelledAt is null ||
                 quotation.CancelledBy is null ||
                 string.IsNullOrWhiteSpace(quotation.ApprovalReason)))
            {
                throw new InvalidOperationException(
                    "Quotation Cancelled wajib memiliki cancel audit dan reason.");
            }
            if (quotation.Status == QuotationStatuses.Rejected &&
                (quotation.RejectedAt is null ||
                 quotation.RejectedBy is null ||
                 string.IsNullOrWhiteSpace(quotation.ApprovalReason)))
            {
                throw new InvalidOperationException(
                    "Quotation Rejected wajib memiliki reject audit dan reason.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<QuotationLine>())
        {
            if (entry.State == EntityState.Deleted)
            {
                var quotationStatus = await Quotations.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.QuotationId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
                if (quotationStatus != QuotationStatuses.Draft)
                {
                    throw new InvalidOperationException(
                        "Line Quotation hanya dapat dihapus saat Draft.");
                }
                continue;
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var line = entry.Entity;
            var gross = line.Quantity * line.BaseUnitPrice;
            if (line.LineNumber <= 0 ||
                string.IsNullOrWhiteSpace(line.Description) ||
                line.Quantity <= 0m ||
                line.BaseUnitPrice < 0m ||
                line.UnitPrice != line.BaseUnitPrice ||
                line.DiscountPercent is < 0m or > 100m ||
                line.TaxPercent is < 0m or > 100m ||
                line.DiscountAmount < 0m ||
                line.DiscountAmount > gross ||
                line.TaxAmount < 0m ||
                line.LineTotal < 0m ||
                line.AcceptedQuantity < 0m ||
                line.AcceptedQuantity > line.Quantity)
            {
                throw new InvalidOperationException(
                    "Konfigurasi line Quotation tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<SalesOrder>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Sales Order harus dicancel/ditutup, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var order = entry.Entity;
            if (string.IsNullOrWhiteSpace(order.Number) ||
                !SalesOrderStatuses.All.Contains(order.Status) ||
                order.ExchangeRate <= 0 ||
                order.Subtotal < 0 ||
                order.HeaderDiscountAmount < 0 ||
                order.HeaderDiscountAmount > order.Subtotal ||
                order.TaxAmount < 0 ||
                order.GrandTotal < 0 ||
                !IsJsonObject(order.CustomData))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Sales Order tidak valid.");
            }
            if (entry.State == EntityState.Modified && entry.Property(x => x.CreateRequestHash).IsModified)
                throw new InvalidOperationException("Sales Order create request hash immutable.");
            if (order.Status == SalesOrderStatuses.PendingApproval &&
                !order.RequiresApproval)
            {
                throw new InvalidOperationException(
                    "Sales Order PendingApproval wajib memiliki approval flag.");
            }
            if ((order.Status == SalesOrderStatuses.Confirmed ||
                 order.Status == SalesOrderStatuses.Processing ||
                 order.Status == SalesOrderStatuses.PartiallyFulfilled ||
                 order.Status == SalesOrderStatuses.Completed) &&
                (order.SubmittedAt is null ||
                 order.SubmittedBy is null ||
                 order.ConfirmedAt is null ||
                 order.ConfirmedBy is null))
            {
                throw new InvalidOperationException(
                    "Sales Order Confirmed/processing wajib memiliki submit dan confirm audit.");
            }
            if (order.Status == SalesOrderStatuses.Cancelled &&
                (order.CancelledAt is null ||
                 order.CancelledBy is null ||
                 string.IsNullOrWhiteSpace(order.ApprovalReason)))
            {
                throw new InvalidOperationException(
                    "Sales Order Cancelled wajib memiliki cancel audit dan reason.");
            }
            if (order.Status == SalesOrderStatuses.Closed &&
                (order.ClosedAt is null ||
                 order.ClosedBy is null ||
                 string.IsNullOrWhiteSpace(order.ApprovalReason)))
            {
                throw new InvalidOperationException(
                    "Sales Order Closed wajib memiliki close audit dan reason.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<SalesOrderLine>())
        {
            if (entry.State == EntityState.Deleted)
            {
                var orderStatus = ChangeTracker.Entries<SalesOrder>()
                    .Where(x => x.Entity.Id == entry.Entity.SalesOrderId)
                    .Select(x => x.Entity.Status)
                    .SingleOrDefault();
                if (string.IsNullOrWhiteSpace(orderStatus))
                {
                    orderStatus = await SalesOrders.AsNoTracking()
                        .Where(x => x.Id == entry.Entity.SalesOrderId)
                        .Select(x => x.Status)
                        .SingleOrDefaultAsync(cancellationToken);
                }
                if (orderStatus != SalesOrderStatuses.Draft)
                {
                    throw new InvalidOperationException(
                        "Line Sales Order hanya dapat dihapus saat Draft.");
                }
                continue;
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var line = entry.Entity;
            var gross = line.Quantity * line.BaseUnitPrice;
            if (line.LineNumber <= 0 ||
                string.IsNullOrWhiteSpace(line.Description) ||
                line.Quantity <= 0m ||
                line.BaseUnitPrice < 0m ||
                line.UnitPrice != line.BaseUnitPrice ||
                line.DiscountPercent is < 0m or > 100m ||
                line.TaxPercent is < 0m or > 100m ||
                line.DiscountAmount < 0m ||
                line.DiscountAmount > gross ||
                line.TaxAmount < 0m ||
                line.LineTotal < 0m ||
                line.ReservedQuantity < 0m ||
                line.DeliveredQuantity < 0m ||
                line.InvoicedQuantity < 0m ||
                line.CancelledQuantity < 0m ||
                line.ReservedQuantity > line.Quantity ||
                line.DeliveredQuantity > line.Quantity ||
                line.InvoicedQuantity > line.Quantity ||
                line.CancelledQuantity > line.Quantity)
            {
                throw new InvalidOperationException(
                    "Konfigurasi line Sales Order tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<OrderDelivery>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Order Delivery harus dicancel, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            if (string.IsNullOrWhiteSpace(entry.Entity.Number) ||
                !OrderDeliveryStatuses.All.Contains(entry.Entity.Status))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Order Delivery tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<OrderDeliveryLine>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Entity.LineNumber <= 0 ||
                entry.Entity.Quantity <= 0m ||
                entry.Entity.IssuedQuantity < 0m ||
                entry.Entity.IssuedQuantity > entry.Entity.Quantity)
            {
                throw new InvalidOperationException(
                    "Konfigurasi line Order Delivery tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<PurchaseOrderPayment>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Entity.AllocatedAmount <= 0m)
            {
                throw new InvalidOperationException(
                    "Allocation Purchase Payment wajib lebih besar dari nol.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<SalesOrderPayment>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            if (entry.Entity.AllocatedAmount <= 0m)
            {
                throw new InvalidOperationException(
                    "Allocation Sales Payment wajib lebih besar dari nol.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<SalesInvoice>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Sales Invoice harus dicancel/reverse, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var invoice = entry.Entity;
            if (entry.State == EntityState.Modified &&
                (entry.Property(nameof(SalesInvoice.IsDirectSale)).IsModified || entry.Property(nameof(SalesInvoice.CreateRequestHash)).IsModified))
                throw new InvalidOperationException("The invoice source mode and original request identity cannot be changed.");
            ValidateInvoiceTaxSnapshot(invoice.TaxCalculationSnapshotJson, invoice.InvoiceDate, invoice.SubtotalAmount - invoice.DiscountAmount, invoice.TaxAmount);
            if (string.IsNullOrWhiteSpace(invoice.Number) ||
                !SalesInvoiceStatuses.All.Contains(invoice.Status) ||
                invoice.DueDate < invoice.InvoiceDate ||
                invoice.ExchangeRateSnapshot <= 0m ||
                invoice.SubtotalAmount < 0m ||
                invoice.DiscountAmount < 0m ||
                invoice.DiscountAmount > invoice.SubtotalAmount ||
                invoice.TaxAmount < 0m ||
                invoice.FreightAmount < 0m ||
                invoice.TotalAmount <= 0m ||
                !IsJsonObject(invoice.CustomData))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Sales Invoice tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(SalesInvoice.Status));
                var validTransition =
                    originalStatus == invoice.Status ||
                    originalStatus == SalesInvoiceStatuses.Draft &&
                        invoice.Status is SalesInvoiceStatuses.PendingApproval or
                            SalesInvoiceStatuses.Approved or
                            SalesInvoiceStatuses.Cancelled ||
                    originalStatus == SalesInvoiceStatuses.PendingApproval &&
                        invoice.Status is SalesInvoiceStatuses.Approved or
                            SalesInvoiceStatuses.Cancelled ||
                    originalStatus == SalesInvoiceStatuses.Approved &&
                        invoice.Status == SalesInvoiceStatuses.Posted ||
                    originalStatus == SalesInvoiceStatuses.Posted &&
                        invoice.Status == SalesInvoiceStatuses.Reversed;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Sales Invoice {originalStatus} ke {invoice.Status} tidak valid.");
                }
                if (originalStatus == SalesInvoiceStatuses.Approved &&
                    invoice.Status == SalesInvoiceStatuses.Approved &&
                    entry.Properties.Any(x =>
                        x.IsModified &&
                        x.Metadata.Name is not nameof(SalesInvoice.UpdatedAt) and
                            not nameof(SalesInvoice.UpdatedBy) and
                            not nameof(SalesInvoice.Version)))
                {
                    throw new InvalidOperationException(
                        "Sales Invoice Approved bersifat final; gunakan posting/reversal/credit note.");
                }
                if (originalStatus == SalesInvoiceStatuses.Posted &&
                    invoice.Status == SalesInvoiceStatuses.Posted)
                {
                    throw new InvalidOperationException(
                        "Sales Invoice Posted bersifat immutable.");
                }
            }
            if (invoice.Status == SalesInvoiceStatuses.Approved &&
                (invoice.ApprovedAt is null ||
                 invoice.ApprovedBy is null ||
                 invoice.OpenItemId is null))
            {
                throw new InvalidOperationException(
                    "Sales Invoice Approved wajib memiliki approval audit dan Open Item AR.");
            }
            if (invoice.Status == SalesInvoiceStatuses.Posted &&
                (invoice.PostedAt is null ||
                 invoice.PostedBy is null ||
                 invoice.ApprovedAt is null ||
                 invoice.ApprovedBy is null ||
                 invoice.OpenItemId is null))
            {
                throw new InvalidOperationException(
                    "Sales Invoice Posted wajib memiliki approval, posting audit, dan Open Item AR.");
            }
            if (invoice.Status == SalesInvoiceStatuses.Cancelled &&
                (invoice.CancelledAt is null ||
                 invoice.CancelledBy is null ||
                 string.IsNullOrWhiteSpace(invoice.CancellationReason)))
            {
                throw new InvalidOperationException(
                    "Sales Invoice Cancelled wajib memiliki cancel audit dan reason.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<SalesInvoiceLine>())
        {
            if (entry.State == EntityState.Deleted)
            {
                var invoiceStatus = ChangeTracker.Entries<SalesInvoice>()
                    .Where(x => x.Entity.Id == entry.Entity.SalesInvoiceId)
                    .Select(x => x.Entity.Status)
                    .SingleOrDefault();
                if (string.IsNullOrWhiteSpace(invoiceStatus))
                {
                    invoiceStatus = await SalesInvoices.AsNoTracking()
                        .Where(x => x.Id == entry.Entity.SalesInvoiceId)
                        .Select(x => x.Status)
                        .SingleOrDefaultAsync(cancellationToken);
                }
                if (invoiceStatus != SalesInvoiceStatuses.Draft)
                {
                    throw new InvalidOperationException(
                        "Line Sales Invoice hanya dapat dihapus saat Draft.");
                }
                continue;
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var line = entry.Entity;
            var invoiceStatusForLine = ChangeTracker.Entries<SalesInvoice>()
                .Where(x => x.Entity.Id == line.SalesInvoiceId)
                .Select(x => x.Entity.Status)
                .SingleOrDefault();
            if (string.IsNullOrWhiteSpace(invoiceStatusForLine) &&
                entry.State is EntityState.Added or EntityState.Modified)
            {
                invoiceStatusForLine = await SalesInvoices.AsNoTracking()
                    .Where(x => x.Id == line.SalesInvoiceId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            }
            if (!string.IsNullOrWhiteSpace(invoiceStatusForLine) &&
                invoiceStatusForLine != SalesInvoiceStatuses.Draft &&
                entry.State is EntityState.Added or EntityState.Modified)
            {
                throw new InvalidOperationException(
                    "Line Sales Invoice hanya dapat ditambah/diubah saat Draft.");
            }
            var gross = line.Quantity * line.UnitPrice;
            if (line.LineNumber <= 0 ||
                string.IsNullOrWhiteSpace(line.Description) ||
                line.Quantity <= 0m ||
                line.UnitPrice < 0m ||
                line.DiscountPercent is < 0m or > 100m ||
                line.TaxPercent is < 0m or > 100m ||
                line.DiscountAmount < 0m ||
                line.DiscountAmount > gross ||
                line.TaxAmount < 0m ||
                line.LineTotal < 0m)
            {
                throw new InvalidOperationException(
                    "Konfigurasi line Sales Invoice tidak valid.");
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveReportingAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<ReportDefinition>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Report Definition harus diarsipkan/retired, bukan dihapus fisik.");
            }
            if (entry.State is not EntityState.Added and not EntityState.Modified)
            {
                continue;
            }
            var report = entry.Entity;
            if (string.IsNullOrWhiteSpace(report.Code) ||
                string.IsNullOrWhiteSpace(report.Name) ||
                !ReportDatasetCodes.All.Contains(report.DatasetCode) ||
                !ReportDefinitionTypes.All.Contains(report.ReportType) ||
                !ReportDefinitionStatuses.All.Contains(report.Status) ||
                string.IsNullOrWhiteSpace(report.RequiredResource) ||
                report.PreviewRowLimit is < 1 or > 1000 ||
                !IsJsonArray(report.ColumnJson) ||
                !IsJsonObject(report.FilterJson) ||
                !IsJsonArray(report.SortJson) ||
                !IsJsonArray(report.GroupJson) ||
                !IsJsonArray(report.AggregateJson) ||
                !IsJsonArray(report.CalculatedFieldJson) ||
                !IsJsonObject(report.VisualizationJson))
            {
                throw new InvalidOperationException(
                    "Konfigurasi Report Definition tidak valid.");
            }
            if (entry.State == EntityState.Modified)
            {
                var originalStatus = entry.OriginalValues.GetValue<string>(
                    nameof(ReportDefinition.Status));
                var validTransition =
                    originalStatus == report.Status ||
                    originalStatus == ReportDefinitionStatuses.Draft &&
                    report.Status == ReportDefinitionStatuses.Tested ||
                    originalStatus == ReportDefinitionStatuses.Tested &&
                    report.Status == ReportDefinitionStatuses.Published ||
                    originalStatus == ReportDefinitionStatuses.Published &&
                    report.Status == ReportDefinitionStatuses.Retired;
                if (!validTransition)
                {
                    throw new InvalidOperationException(
                        $"Perubahan status Report Definition {originalStatus} ke {report.Status} tidak valid.");
                }
                var allowedArchive = !report.IsSystem &&
                    !entry.OriginalValues.GetValue<bool>(nameof(ReportDefinition.IsDeleted)) &&
                    report.IsDeleted && report.Status == originalStatus &&
                    entry.Properties.Where(x => x.IsModified).All(x => x.Metadata.Name is
                        nameof(ReportDefinition.IsDeleted) or
                        nameof(ReportDefinition.DeletedAt) or
                        nameof(ReportDefinition.DeletedBy) or
                        nameof(ReportDefinition.UpdatedAt) or
                        nameof(ReportDefinition.UpdatedBy) or
                        nameof(ReportDefinition.Version));
                if (originalStatus == ReportDefinitionStatuses.Published)
                {
                    var allowedRetirement = report.Status ==
                        ReportDefinitionStatuses.Retired &&
                        entry.Properties
                            .Where(x => x.IsModified)
                            .All(x => x.Metadata.Name is
                                nameof(ReportDefinition.Status) or
                                nameof(ReportDefinition.RetiredAt) or
                                nameof(ReportDefinition.RetiredBy) or
                                nameof(ReportDefinition.UpdatedAt) or
                                nameof(ReportDefinition.UpdatedBy) or
                                nameof(ReportDefinition.Version));
                    if (!allowedRetirement && !allowedArchive)
                    {
                        throw new InvalidOperationException(
                            "Report Definition Published immutable; clone atau retire untuk perubahan.");
                    }
                }
                if (originalStatus == ReportDefinitionStatuses.Retired && !allowedArchive)
                {
                    throw new InvalidOperationException(
                        "Report Definition Retired immutable.");
                }
                if (entry.OriginalValues.GetValue<bool>(
                        nameof(ReportDefinition.IsSystem)) &&
                    (entry.Property(x => x.DatasetCode).IsModified ||
                     entry.Property(x => x.ColumnJson).IsModified ||
                     entry.Property(x => x.FilterJson).IsModified ||
                     entry.Property(x => x.CalculatedFieldJson).IsModified ||
                     entry.Property(x => x.IsDeleted).IsModified))
                {
                    throw new InvalidOperationException(
                        "System Report bawaan tidak boleh diubah; clone untuk customization.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<ReportSavedView>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Saved View harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var view = entry.Entity;
                if (string.IsNullOrWhiteSpace(view.Code) ||
                    string.IsNullOrWhiteSpace(view.Name) ||
                    !SavedViewScopes.All.Contains(view.Scope) ||
                    !IsJsonObject(view.FilterJson) ||
                    !IsJsonArray(view.SortJson) ||
                    !IsJsonArray(view.ColumnJson) ||
                    (view.Scope == SavedViewScopes.Role) !=
                        view.RoleId.HasValue ||
                    (view.Scope == SavedViewScopes.AssignmentGroup) !=
                        view.AssignmentGroupId.HasValue)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Saved View tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<Dashboard>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Dashboard harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var dashboard = entry.Entity;
                if (string.IsNullOrWhiteSpace(dashboard.Code) ||
                    string.IsNullOrWhiteSpace(dashboard.Name) ||
                    !DashboardOwnerTypes.All.Contains(dashboard.OwnerType) ||
                    !IsJsonObject(dashboard.LayoutJson) ||
                    (dashboard.OwnerType == DashboardOwnerTypes.User) !=
                        dashboard.OwnerUserId.HasValue ||
                    (dashboard.OwnerType == DashboardOwnerTypes.Role) !=
                        dashboard.RoleId.HasValue)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Dashboard tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<DashboardWidget>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var widget = entry.Entity;
                if (string.IsNullOrWhiteSpace(widget.WidgetKey) ||
                    string.IsNullOrWhiteSpace(widget.Title) ||
                    !DashboardWidgetTypes.All.Contains(widget.WidgetType) ||
                    !IsJsonObject(widget.PositionJson) ||
                    !IsJsonObject(widget.ConfigurationJson))
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Dashboard Widget tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<SOPMODEL.Entities.Reporting.ReportScheduleOutput>())
            if (entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException("Scheduled report outputs are immutable.");
        foreach (var entry in ChangeTracker.Entries<SOPMODEL.Entities.Reporting.ReportScheduleDelivery>())
            if (entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException("Scheduled report delivery history is immutable.");
        foreach (var entry in ChangeTracker.Entries<SOPMODEL.Entities.Reporting.ReportScheduleRun>())
        {
            if (entry.State == EntityState.Deleted)
                throw new InvalidOperationException("Scheduled report run history cannot be deleted.");
            if (entry.State == EntityState.Modified && (entry.Property(x => x.ScheduleId).IsModified ||
                entry.Property(x => x.ScheduledFor).IsModified || entry.Property(x => x.CreatedAt).IsModified))
                throw new InvalidOperationException("Scheduled report run identity is immutable.");
        }

        foreach (var entry in ChangeTracker.Entries<ReportSchedule>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Report Schedule harus diarsipkan/cancel, bukan dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var schedule = entry.Entity;
                if (string.IsNullOrWhiteSpace(schedule.Code) ||
                    string.IsNullOrWhiteSpace(schedule.Name) ||
                    !ReportScheduleFrequencies.All.Contains(schedule.Frequency) ||
                    !ReportScheduleStatuses.All.Contains(schedule.Status) ||
                    string.IsNullOrWhiteSpace(schedule.Timezone) ||
                    schedule.ValidTo.HasValue &&
                        schedule.ValidTo.Value < schedule.ValidFrom ||
                    schedule.SecureLinkExpiresInHours is < 1 or > 720 ||
                    schedule.RetryLimit is < 0 or > 10 ||
                    !IsJsonArray(schedule.OutputFormatsJson) ||
                    !IsJsonArray(schedule.RecipientUserIdsJson) ||
                    schedule.Frequency == ReportScheduleFrequencies.Custom &&
                    string.IsNullOrWhiteSpace(schedule.CronExpression))
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Report Schedule tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<ReportExecution>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Report Execution bersifat append-only.");
            }
            if (entry.State == EntityState.Added)
            {
                var execution = entry.Entity;
                if (string.IsNullOrWhiteSpace(execution.Number) ||
                    !ReportOutputFormats.All.Contains(execution.OutputFormat) ||
                    !ReportExecutionStatuses.All.Contains(execution.Status) ||
                    execution.RowCount < 0 ||
                    string.IsNullOrWhiteSpace(execution.SnapshotKey) ||
                    !IsJsonObject(execution.ParameterJson) ||
                    !IsJsonObject(execution.EffectiveFilterJson))
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Report Execution tidak valid.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<ReportExport>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Report Export audit tidak boleh dihapus.");
            }
            if (entry.State == EntityState.Modified &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .Any(x => x.Metadata.Name is not
                        nameof(ReportExport.DownloadCount) and not
                        nameof(ReportExport.LastDownloadedAt) and not
                        nameof(ReportExport.Version)))
            {
                throw new InvalidOperationException(
                    "Report Export metadata immutable setelah dibuat.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var export = entry.Entity;
                if (!ReportOutputFormats.All.Contains(export.ExportFormat) ||
                    export.ExportFormat == ReportOutputFormats.Screen ||
                    string.IsNullOrWhiteSpace(export.FileName) ||
                    export.RowCount < 0 ||
                    export.ExpiresAt <= export.CreatedAt)
                {
                    throw new InvalidOperationException(
                        "Konfigurasi Report Export tidak valid.");
                }
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveReferencesAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker
                     .Entries<PartnerBankAccountPrimary>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!BankAccountDirections.All.Contains(entry.Entity.Direction))
            {
                throw new InvalidOperationException(
                    "Direction primary rekening tidak valid.");
            }
            var account = ChangeTracker.Entries<PartnerBankAccount>()
                .Where(x => x.State != EntityState.Deleted)
                .Select(x => x.Entity)
                .SingleOrDefault(x =>
                    x.Id == entry.Entity.PartnerBankAccountId) ??
                await PartnerBankAccounts.AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id ==
                            entry.Entity.PartnerBankAccountId,
                        cancellationToken);
            if (account is null ||
                !account.IsActive ||
                account.IsDeleted ||
                account.BusinessPartnerId !=
                    entry.Entity.BusinessPartnerId ||
                account.CurrencyId != entry.Entity.CurrencyId ||
                !BankAccountPurposes.Supports(
                    account.Purpose,
                    entry.Entity.Direction))
            {
                throw new InvalidOperationException(
                    "Primary wajib menunjuk rekening aktif milik partner/currency yang sama dan purpose yang mendukung direction.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<PartnerBankAccount>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!BankAccountPurposes.All.Contains(
                    entry.Entity.Purpose) ||
                !BankAccountVerificationStatuses.All.Contains(
                    entry.Entity.VerificationStatus))
            {
                throw new InvalidOperationException(
                    "Purpose atau status verifikasi rekening tidak valid.");
            }
            if (entry.Entity.AccountNumberEncrypted.Length == 0 ||
                entry.Entity.AccountNumberHash.Length != 64 ||
                entry.Entity.AccountNumberLast4.Length is < 1 or > 4 ||
                string.IsNullOrWhiteSpace(
                    entry.Entity.EncryptionKeyReference))
            {
                throw new InvalidOperationException(
                    "Payload nomor rekening terenkripsi tidak lengkap.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<Bank>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!BankTypes.All.Contains(entry.Entity.BankType) ||
                entry.Entity.CountryCode.Length != 2 ||
                string.IsNullOrWhiteSpace(entry.Entity.BankCode))
            {
                throw new InvalidOperationException(
                    "Tipe, country, atau kode Bank tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<PaymentTerm>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!PaymentTermAppliesTo.All.Contains(
                    entry.Entity.AppliesTo) ||
                !PaymentTermBusinessDayAdjustments.All.Contains(
                    entry.Entity.BusinessDayAdjustment))
            {
                throw new InvalidOperationException(
                    "Applies to atau business-day adjustment Payment Term tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<PaymentTermLine>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            var validDayOfMonth =
                entry.Entity.DueBasis ==
                    PaymentTermDueBases.NextMonthDay
                    ? entry.Entity.DayOfMonth is >= 1 and <= 31
                    : entry.Entity.DayOfMonth is null;
            if (entry.Entity.SequenceNo <= 0 ||
                entry.Entity.Percentage <= 0m ||
                entry.Entity.Percentage > 100m ||
                decimal.Round(
                    entry.Entity.Percentage,
                    4) != entry.Entity.Percentage ||
                !PaymentTermDueBases.All.Contains(
                    entry.Entity.DueBasis) ||
                entry.Entity.DueDays is < 0 or > 3650 ||
                !validDayOfMonth)
            {
                throw new InvalidOperationException(
                    "Sequence, percentage, atau due rule installment Payment Term tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<PaymentTermLine>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified or
                         EntityState.Deleted))
        {
            var trackedTerm = ChangeTracker
                .Entries<PaymentTerm>()
                .SingleOrDefault(x =>
                    x.Entity.Id ==
                    entry.Entity.PaymentTermId);
            var term = trackedTerm?.Entity ??
                await PaymentTerms.AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id ==
                            entry.Entity.PaymentTermId,
                        cancellationToken);
            if (term is null)
            {
                throw new InvalidOperationException(
                    "Payment Term installment tidak memiliki header.");
            }
            if (term.IsActive &&
                trackedTerm?.State != EntityState.Added)
            {
                throw new InvalidOperationException(
                    "Nonaktifkan Payment Term sebelum mengubah installment.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<PaymentTerm>()
                     .Where(x =>
                         x.Entity.IsActive &&
                         (x.State == EntityState.Added ||
                          x.Property(term => term.IsActive)
                              .IsModified)))
        {
            var effectiveLines = await PaymentTermLines
                .AsNoTracking()
                .Where(x =>
                    x.PaymentTermId == entry.Entity.Id)
                .ToListAsync(cancellationToken);
            foreach (var trackedLine in ChangeTracker
                         .Entries<PaymentTermLine>()
                         .Where(x =>
                             x.State != EntityState.Unchanged &&
                             x.Entity.PaymentTermId ==
                             entry.Entity.Id))
            {
                effectiveLines.RemoveAll(x =>
                    x.Id == trackedLine.Entity.Id);
                  if (!trackedLine.Entity.IsDeleted && (trackedLine.State is
                      EntityState.Added or EntityState.Modified))
                {
                    effectiveLines.Add(trackedLine.Entity);
                }
            }
            if (effectiveLines.Count == 0 ||
                effectiveLines.Sum(x => x.Percentage) != 100m)
            {
                throw new InvalidOperationException(
                    "Payment Term aktif wajib memiliki installment berjumlah tepat 100%.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<HolidayCalendarEvent>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Holiday Calendar harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                await ValidateHolidayCalendarEventAsync(
                    entry.Entity,
                    cancellationToken);
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveAccountsAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker
                     .Entries<FinanceAccountType>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!FinanceAccountSystemTypes.All.Contains(
                    entry.Entity.SystemType) ||
                entry.Entity.NormalBalance !=
                    FinanceAccountSystemTypes.NormalBalance(
                        entry.Entity.SystemType))
            {
                throw new InvalidOperationException(
                    "System Type atau normal balance Account Type tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<FinanceAccount>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!FinanceAccountStatuses.All.Contains(
                    entry.Entity.Status) ||
                !FinanceAccountNormalBalances.All.Contains(
                    entry.Entity.NormalBalance) ||
                entry.Entity.IsControlAccount &&
                    entry.Entity.AllowManualJournal ||
                entry.Entity.HasPostedActivity &&
                    !entry.Entity.FirstPostedAt.HasValue)
            {
                throw new InvalidOperationException(
                    "Status, normal balance, control account, atau posting marker COA tidak valid.");
            }
            var accountType = ChangeTracker
                .Entries<FinanceAccountType>()
                .Where(x => x.State != EntityState.Deleted)
                .Select(x => x.Entity)
                .SingleOrDefault(x =>
                    x.Id == entry.Entity.AccountTypeId) ??
                await FinanceAccountTypes.AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Id == entry.Entity.AccountTypeId,
                        cancellationToken);
            if (accountType is null ||
                entry.Entity.NormalBalance !=
                    accountType.NormalBalance)
            {
                throw new InvalidOperationException(
                    "Normal balance Finance Account wajib derived dari Account Type.");
            }
            if (entry.Entity.Status != FinanceAccountStatuses.Draft)
            {
                var subtype = ChangeTracker
                    .Entries<FinanceAccountSubtype>()
                    .Where(x => x.State != EntityState.Deleted)
                    .Select(x => x.Entity)
                    .SingleOrDefault(x =>
                        x.Id == entry.Entity.AccountSubtypeId) ??
                    await FinanceAccountSubtypes.AsNoTracking()
                        .SingleOrDefaultAsync(
                            x => x.Id ==
                                entry.Entity.AccountSubtypeId,
                            cancellationToken);
                if (subtype is null ||
                    subtype.AccountTypeId !=
                        entry.Entity.AccountTypeId)
                {
                    throw new InvalidOperationException(
                        "Account Subtype Finance Account aktif wajib sesuai Account Type.");
                }
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<FinanceAccount>()
                     .Where(x =>
                         x.State == EntityState.Modified &&
                         x.OriginalValues.GetValue<string>(
                             nameof(FinanceAccount.Status)) !=
                            FinanceAccountStatuses.Draft))
        {
            var businessChanged =
                entry.Property(x => x.ReferenceCode).IsModified ||
                entry.Property(x => x.AccountNumber).IsModified ||
                entry.Property(x => x.Name).IsModified ||
                entry.Property(x => x.ParentAccountId).IsModified ||
                entry.Property(x => x.AccountTypeId).IsModified ||
                entry.Property(x => x.AccountSubtypeId).IsModified ||
                entry.Property(x => x.NormalBalance).IsModified ||
                entry.Property(x => x.IsPostable).IsModified ||
                entry.Property(x => x.IsControlAccount).IsModified ||
                entry.Property(x => x.AllowManualJournal).IsModified ||
                entry.Property(x => x.RequiresReconciliation).IsModified ||
                entry.Property(x => x.CurrencyId).IsModified ||
                entry.Property(x => x.SystemAccountKey).IsModified ||
                entry.Property(x => x.Status).IsModified ||
                entry.Property(x => x.InternalNote).IsModified ||
                entry.Property(x => x.IsDeleted).IsModified;
            var approvedInUnitOfWork = ChangeTracker
                .Entries<FinanceAccountChangeRequest>()
                .Any(x =>
                    x.State == EntityState.Modified &&
                    x.Entity.FinanceAccountId == entry.Entity.Id &&
                    x.OriginalValues.GetValue<string>(
                        nameof(FinanceAccountChangeRequest.Status)) ==
                        FinanceAccountApprovalStatuses.Pending &&
                    x.Entity.Status ==
                        FinanceAccountApprovalStatuses.Approved);
            if (businessChanged && !approvedInUnitOfWork)
            {
                throw new InvalidOperationException(
                    "Perubahan current Finance Account wajib diterapkan melalui approval request.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<FinanceAccount>()
                     .Where(x =>
                         x.State == EntityState.Modified &&
                         x.OriginalValues.GetValue<bool>(
                             nameof(FinanceAccount.HasPostedActivity))))
        {
            if (entry.Property(x => x.AccountNumber).IsModified ||
                entry.Property(x => x.AccountTypeId).IsModified ||
                entry.Property(x => x.AccountSubtypeId).IsModified ||
                entry.Property(x => x.CurrencyId).IsModified ||
                entry.Property(x => x.IsPostable).IsModified ||
                entry.Property(x => x.IsControlAccount).IsModified ||
                entry.Property(x => x.SystemAccountKey).IsModified ||
                entry.Entity.IsDeleted)
            {
                throw new InvalidOperationException(
                    "Struktur account yang pernah diposting bersifat immutable dan tidak dapat dihapus.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<FinanceAccountChangeRequest>()
                     .Where(x =>
                         x.State is EntityState.Added or
                         EntityState.Modified))
        {
            if (!FinanceAccountChangeTypes.All.Contains(
                    entry.Entity.ChangeType) ||
                !FinanceAccountApprovalStatuses.All.Contains(
                    entry.Entity.Status) ||
                string.IsNullOrWhiteSpace(
                    entry.Entity.ProposedDataJson))
            {
                throw new InvalidOperationException(
                    "Tipe, status, atau payload approval COA tidak valid.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<FinanceAccountChangeRequest>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Approval history COA bersifat append-only.");
            }
            if (entry.State != EntityState.Modified)
            {
                continue;
            }
            var originalStatus = entry.OriginalValues.GetValue<string>(
                nameof(FinanceAccountChangeRequest.Status));
            var validTransition =
                originalStatus ==
                    FinanceAccountApprovalStatuses.Draft &&
                entry.Entity.Status is
                    FinanceAccountApprovalStatuses.Draft or
                    FinanceAccountApprovalStatuses.Pending ||
                originalStatus ==
                    FinanceAccountApprovalStatuses.Pending &&
                entry.Entity.Status is
                    FinanceAccountApprovalStatuses.Approved or
                    FinanceAccountApprovalStatuses.Rejected;
            if (!validTransition ||
                originalStatus ==
                    FinanceAccountApprovalStatuses.Pending &&
                entry.Property(x => x.ProposedDataJson).IsModified)
            {
                throw new InvalidOperationException(
                    "Approval COA hanya dapat bergerak Draft-Pending-Approved/Rejected dan payload Pending bersifat immutable.");
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSaveJournalsAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker.Entries<JournalEntry>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "General Journal tidak boleh dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var journal = entry.Entity;
                if (string.IsNullOrWhiteSpace(journal.Number) ||
                    !JournalEntryStatuses.All.Contains(journal.Status) ||
                    !JournalEntrySources.All.Contains(journal.SourceType) ||
                    journal.TotalDebit < 0m ||
                    journal.TotalCredit < 0m ||
                    journal.ReversalOfJournalEntryId.HasValue &&
                    journal.ReversalJournalEntryId.HasValue ||
                    !IsJsonObject(journal.CustomData))
                {
                    throw new InvalidOperationException(
                        "Konfigurasi General Journal tidak valid.");
                }
                if (journal.Status is not JournalEntryStatuses.Draft and
                    not JournalEntryStatuses.Cancelled &&
                    (journal.TotalDebit <= 0m ||
                     journal.TotalCredit <= 0m ||
                     journal.TotalDebit != journal.TotalCredit))
                {
                    throw new InvalidOperationException(
                        "General Journal non-draft wajib balance dan memiliki total debit/credit.");
                }
            }
            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            var originalStatus = entry.OriginalValues.GetValue<string>(
                nameof(JournalEntry.Status));
            var validTransition =
                originalStatus == JournalEntryStatuses.Draft &&
                entry.Entity.Status is
                    JournalEntryStatuses.Draft or
                    JournalEntryStatuses.PendingApproval or
                    JournalEntryStatuses.Cancelled ||
                originalStatus == JournalEntryStatuses.PendingApproval &&
                entry.Entity.Status is
                    JournalEntryStatuses.PendingApproval or
                    JournalEntryStatuses.Draft or
                    JournalEntryStatuses.Approved or
                    JournalEntryStatuses.Cancelled ||
                originalStatus == JournalEntryStatuses.Approved &&
                entry.Entity.Status is
                    JournalEntryStatuses.Approved or
                    JournalEntryStatuses.Posted or
                    JournalEntryStatuses.Cancelled ||
                originalStatus == JournalEntryStatuses.Posted &&
                entry.Entity.Status == JournalEntryStatuses.Reversed &&
                entry.Entity.ReversalJournalEntryId.HasValue ||
                originalStatus == JournalEntryStatuses.Cancelled &&
                entry.Entity.Status == JournalEntryStatuses.Cancelled ||
                originalStatus == JournalEntryStatuses.Reversed &&
                entry.Entity.Status == JournalEntryStatuses.Reversed;
            if (!validTransition)
            {
                throw new InvalidOperationException(
                    "Status General Journal hanya dapat bergerak Draft-PendingApproval-Approved-Posted/Reversed atau Cancelled sebelum posting.");
            }
            if (originalStatus is JournalEntryStatuses.Posted or
                JournalEntryStatuses.Reversed or
                JournalEntryStatuses.Cancelled)
            {
                var immutableChanged = entry.Properties
                    .Where(x => x.IsModified)
                    .Any(x => x.Metadata.Name is not
                        nameof(JournalEntry.Status) and not
                        nameof(JournalEntry.ReversalJournalEntryId) and not
                        nameof(JournalEntry.ReversedAt) and not
                        nameof(JournalEntry.ReversedBy) and not
                        nameof(JournalEntry.UpdatedAt) and not
                        nameof(JournalEntry.UpdatedBy) and not
                        nameof(JournalEntry.Version));
                if (immutableChanged)
                {
                    throw new InvalidOperationException(
                        "General Journal terminal bersifat immutable dan hanya dapat dikoreksi melalui reversal.");
                }
            }
        }

        foreach (var entry in ChangeTracker.Entries<JournalEntryLine>()
                     .Where(x => x.State is EntityState.Added or
                         EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                var line = entry.Entity;
                if (line.LineNumber <= 0 ||
                    line.DebitAmount < 0m ||
                    line.CreditAmount < 0m ||
                    line.BaseDebitAmount < 0m ||
                    line.BaseCreditAmount < 0m ||
                    line.ExchangeRateSnapshot <= 0m ||
                    line.DebitAmount > 0m && line.CreditAmount > 0m ||
                    line.DebitAmount == 0m && line.CreditAmount == 0m)
                {
                    throw new InvalidOperationException(
                        "Line General Journal wajib memiliki sequence valid dan tepat salah satu dari debit/credit.");
                }
            }

            var trackedJournal = ChangeTracker.Entries<JournalEntry>()
                .SingleOrDefault(x => x.Entity.Id == entry.Entity.JournalEntryId);
            if (trackedJournal?.State == EntityState.Added)
            {
                continue;
            }
            var status = trackedJournal?.Entity.Status ??
                await JournalEntries.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.JournalEntryId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            if (status != JournalEntryStatuses.Draft)
            {
                throw new InvalidOperationException(
                    "Line General Journal hanya dapat diubah saat header masih Draft.");
            }
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSavePartnerReferencesAsync(CancellationToken cancellationToken)
    {
        foreach (var entry in ChangeTracker
                     .Entries<PartnerBankAccount>()
                     .Where(x =>
                         x.State == EntityState.Modified &&
                         (x.Property(account => account.IsActive)
                              .IsModified ||
                          x.Property(account => account.IsDeleted)
                              .IsModified ||
                          x.Property(account => account.Purpose)
                              .IsModified ||
                          x.Property(account => account.BusinessPartnerId)
                              .IsModified ||
                          x.Property(account => account.CurrencyId)
                              .IsModified)))
        {
            var effectivePrimaries = await PartnerBankAccountPrimaries
                .AsNoTracking()
                .Where(x =>
                    x.PartnerBankAccountId == entry.Entity.Id)
                .ToListAsync(cancellationToken);

            foreach (var trackedPrimary in ChangeTracker
                .Entries<PartnerBankAccountPrimary>()
                .Where(x =>
                    x.State != EntityState.Unchanged &&
                    x.Entity.PartnerBankAccountId ==
                    entry.Entity.Id))
            {
                effectivePrimaries.RemoveAll(x =>
                    x.Id == trackedPrimary.Entity.Id);
                if (trackedPrimary.State is
                    EntityState.Added or EntityState.Modified)
                {
                    effectivePrimaries.Add(trackedPrimary.Entity);
                }
            }

            if (effectivePrimaries.Any(primary =>
                    !entry.Entity.IsActive ||
                    entry.Entity.IsDeleted ||
                    primary.BusinessPartnerId !=
                        entry.Entity.BusinessPartnerId ||
                    primary.CurrencyId !=
                        entry.Entity.CurrencyId ||
                    !BankAccountPurposes.Supports(
                        entry.Entity.Purpose,
                        primary.Direction)))
            {
                throw new InvalidOperationException(
                    "Primary mapping wajib dipindahkan atau dihapus sebelum rekening dinonaktifkan, diarsipkan, diubah partner/currency, atau purpose tidak lagi mendukung direction.");
            }
        }
        foreach (var entry in ChangeTracker
                     .Entries<BusinessPartnerGroup>())
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    "Business Partner Group harus diarsipkan, bukan dihapus fisik.");
            }
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                await ValidateBusinessPartnerGroupAsync(
                    entry.Entity,
                    cancellationToken);
            }
        }
        foreach (var entry in ChangeTracker
                     .Entries<BusinessPartner>()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified))
        {
            await ValidateBusinessPartnerGroupAssignmentAsync(
                entry.Entity,
                cancellationToken);
        }
        await Task.CompletedTask;
    }

    private async Task ValidateSavePublishedConfigurationAsync(CancellationToken cancellationToken)
    {
        var invalidApprovalMutation = ChangeTracker.Entries<ApprovalAction>()
            .Any(x => x.State is EntityState.Modified or EntityState.Deleted);
        if (invalidApprovalMutation)
        {
            throw new InvalidOperationException(
                "Approval action bersifat append-only dan tidak dapat diubah atau dihapus.");
        }
        foreach (var entry in ChangeTracker.Entries<ExchangeRate>()
                     .Where(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            var replacementExists = entry.State == EntityState.Modified &&
                ChangeTracker.Entries<ExchangeRate>().Any(candidate =>
                    candidate.State == EntityState.Added &&
                    candidate.Entity.SupersedesRateId == entry.Entity.Id &&
                    candidate.Entity.CurrencyId == entry.Entity.CurrencyId &&
                    candidate.Entity.BaseCurrencyId == entry.Entity.BaseCurrencyId &&
                    candidate.Entity.RateDate == entry.Entity.RateDate &&
                    candidate.Entity.VersionNo ==
                        entry.OriginalValues.GetValue<int>(
                            nameof(ExchangeRate.VersionNo)) + 1 &&
                    candidate.Entity.IsCurrent &&
                    candidate.Entity.CurrentKey ==
                        entry.OriginalValues.GetValue<string?>(
                            nameof(ExchangeRate.CurrentKey)));
            var allowedSupersession =
                entry.State == EntityState.Modified &&
                entry.OriginalValues.GetValue<bool>(
                    nameof(ExchangeRate.IsCurrent)) &&
                !entry.Entity.IsCurrent &&
                entry.Entity.CurrentKey is null &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .All(x => x.Metadata.Name is
                        nameof(ExchangeRate.IsCurrent) or
                        nameof(ExchangeRate.CurrentKey) or
                        nameof(ExchangeRate.Version)) &&
                replacementExists;
            if (!allowedSupersession)
            {
                throw new InvalidOperationException(
                    "Exchange Rate immutable; koreksi harus membuat version baru.");
            }
        }

        foreach (var entry in ChangeTracker
                     .Entries<SalesPriceListVersion>()
                     .Where(x => x.State is
                         EntityState.Modified or EntityState.Deleted))
        {
            await ValidateSalesPriceListVersionMutationAsync(
                entry,
                cancellationToken);
        }
        foreach (var entry in ChangeTracker
                     .Entries<PurchasePriceListVersion>()
                     .Where(x => x.State is
                         EntityState.Modified or EntityState.Deleted))
        {
            await ValidatePurchasePriceListVersionMutationAsync(
                entry,
                cancellationToken);
        }
        foreach (var entry in ChangeTracker.Entries<SalesPriceListItem>()
                     .Where(x => x.State is
                         EntityState.Added or
                         EntityState.Modified or
                         EntityState.Deleted))
        {
            var status = await SalesPriceListVersionStatusAsync(
                entry.Entity.SalesPriceListVersionId,
                cancellationToken);
            if (status != PriceListVersionStatuses.Draft)
            {
                throw new InvalidOperationException(
                    "Item Sales Price List Published/Superseded immutable.");
            }
        }
        foreach (var entry in ChangeTracker.Entries<PurchasePriceListItem>()
                     .Where(x => x.State is
                         EntityState.Added or
                         EntityState.Modified or
                         EntityState.Deleted))
        {
            var status = await PurchasePriceListVersionStatusAsync(
                entry.Entity.PurchasePriceListVersionId,
                cancellationToken);
            if (status != PriceListVersionStatuses.Draft)
            {
                throw new InvalidOperationException(
                    "Item Purchase Price List Published/Superseded immutable.");
            }
        }
        foreach (var entry in ChangeTracker.Entries<PriceListImportBatch>()
                     .Where(x => x.State is
                         EntityState.Modified or EntityState.Deleted))
        {
            var originalStatus = entry.OriginalValues.GetValue<string>(
                nameof(PriceListImportBatch.Status));
            var allowedCompletion =
                entry.State == EntityState.Modified &&
                originalStatus == PriceListImportStatuses.Previewed &&
                entry.Entity.Status is
                    PriceListImportStatuses.Committed or
                    PriceListImportStatuses.Expired &&
                entry.Properties
                    .Where(x => x.IsModified)
                    .All(x => x.Metadata.Name is
                        nameof(PriceListImportBatch.Status) or
                        nameof(PriceListImportBatch.CommittedAt) or
                        nameof(PriceListImportBatch.CommittedBy) or
                        nameof(PriceListImportBatch.Version));
            if (!allowedCompletion)
            {
                throw new InvalidOperationException(
                    "Preview import Price List immutable setelah dibuat.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<CustomFieldVersion>()
                     .Where(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            var originalStatus = entry.OriginalValues.GetValue<string>(
                nameof(CustomFieldVersion.Status));
            if (originalStatus == CustomFieldVersionStatuses.Published)
            {
                var allowedInactivation = entry.State == EntityState.Modified &&
                    entry.Entity.Status == CustomFieldVersionStatuses.Inactive &&
                    entry.Properties
                        .Where(x => x.IsModified)
                        .All(x => x.Metadata.Name is
                            nameof(CustomFieldVersion.Status) or
                            nameof(CustomFieldVersion.InactivatedAt) or
                            nameof(CustomFieldVersion.InactivatedBy) or
                            nameof(CustomFieldVersion.Version));
                var allowedIndexProgress = entry.State == EntityState.Modified &&
                    entry.Entity.Status == CustomFieldVersionStatuses.Published &&
                    entry.Properties
                        .Where(x => x.IsModified)
                        .All(x => x.Metadata.Name is
                            nameof(CustomFieldVersion.IndexState) or
                            nameof(CustomFieldVersion.IndexRequestedAt) or
                            nameof(CustomFieldVersion.IndexCompletedAt) or
                            nameof(CustomFieldVersion.IndexedRecordCount) or
                            nameof(CustomFieldVersion.IndexError) or
                            nameof(CustomFieldVersion.Version));
                if (!allowedInactivation && !allowedIndexProgress)
                {
                    throw new InvalidOperationException(
                        "Custom Field Published immutable; perubahan metadata harus memakai version baru.");
                }
            }
            else if (originalStatus == CustomFieldVersionStatuses.Inactive)
            {
                throw new InvalidOperationException(
                    "Custom Field Inactive immutable dan tidak dapat diaktifkan ulang.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<FormVersion>()
                     .Where(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            var originalStatus = entry.OriginalValues.GetValue<string>(
                nameof(FormVersion.Status));
            if (originalStatus == FormVersionStatuses.Published)
            {
                var allowedRetirement = entry.State == EntityState.Modified &&
                    entry.Entity.Status == FormVersionStatuses.Retired &&
                    entry.Properties
                        .Where(x => x.IsModified)
                        .All(x => x.Metadata.Name is
                            nameof(FormVersion.Status) or
                            nameof(FormVersion.RetiredAt) or
                            nameof(FormVersion.RetiredBy) or
                            nameof(FormVersion.Version));
                if (!allowedRetirement)
                {
                    throw new InvalidOperationException(
                        "Form Published immutable; perubahan layout harus memakai version baru.");
                }
            }
            else if (originalStatus == FormVersionStatuses.Retired)
            {
                throw new InvalidOperationException(
                    "Form Retired immutable.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<WorkflowVersion>()
                     .Where(x => x.State is EntityState.Modified or EntityState.Deleted))
        {
            var originalStatus = entry.OriginalValues.GetValue<string>(
                nameof(WorkflowVersion.Status));
            if (originalStatus == WorkflowVersionStatuses.Published)
            {
                var allowedRetirement = entry.State == EntityState.Modified &&
                    entry.Entity.Status == WorkflowVersionStatuses.Retired &&
                    entry.Properties
                        .Where(x => x.IsModified)
                        .All(x => x.Metadata.Name is
                            nameof(WorkflowVersion.Status) or
                            nameof(WorkflowVersion.RetiredAt) or
                            nameof(WorkflowVersion.RetiredBy) or
                            nameof(WorkflowVersion.Version));
                if (!allowedRetirement)
                {
                    throw new InvalidOperationException(
                        "Workflow Published immutable; perubahan harus memakai version baru.");
                }
            }
            else if (originalStatus == WorkflowVersionStatuses.Retired)
            {
                throw new InvalidOperationException(
                    "Workflow Retired immutable; rollback harus membuat version baru.");
            }
        }

        var changedSteps = ChangeTracker.Entries<WorkflowStep>()
            .Where(x => x.State is EntityState.Modified or EntityState.Deleted)
            .ToList();
        foreach (var entry in changedSteps)
        {
            var status = ChangeTracker.Entries<WorkflowVersion>()
                .Where(x => x.Entity.Id == entry.Entity.WorkflowVersionId)
                .Select(x => x.Entity.Status)
                .FirstOrDefault() ??
                await WorkflowVersions.AsNoTracking()
                    .Where(x => x.Id == entry.Entity.WorkflowVersionId)
                    .Select(x => x.Status)
                    .SingleOrDefaultAsync(cancellationToken);
            if (status is WorkflowVersionStatuses.Published or
                WorkflowVersionStatuses.Retired)
            {
                throw new InvalidOperationException(
                    "Step pada Workflow Published/Retired immutable.");
            }
        }
        await Task.CompletedTask;
    }
}
