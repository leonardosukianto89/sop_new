using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private async Task ValidatePaymentWithholdingsAsync(CancellationToken token)
    {
        var changed = ChangeTracker.Entries<PaymentWithholding>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        foreach (var entry in changed)
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Withholding evidence cannot be deleted. Cancel a Draft assessment or reverse the posted payment.");
            var record = entry.Entity;
            if (!PaymentWithholdingStatuses.All.Contains(record.Status) || string.IsNullOrWhiteSpace(record.Number) || record.RequestId == Guid.Empty ||
                !Regex.IsMatch(record.RequestHash, "^[A-F0-9]{64}$") || record.ConsiderationAmount <= 0 || record.TaxableBase <= 0 || record.Amount <= 0 ||
                record.GrossAllocationAmount <= record.Amount || record.ExchangeRateSnapshot <= 0 || record.TaxDate == default ||
                string.IsNullOrWhiteSpace(record.TaxCode) || string.IsNullOrWhiteSpace(record.TaxName) || string.IsNullOrWhiteSpace(record.SourceNumber) ||
                string.IsNullOrWhiteSpace(record.IssuerName) || string.IsNullOrWhiteSpace(record.RecipientName) ||
                !Regex.IsMatch(record.IssuerTaxId, "^[0-9]{15,16}$") || !Regex.IsMatch(record.RecipientTaxId, "^[0-9]{15,16}$"))
                throw new InvalidOperationException("Withholding requires a valid dated assessment, source allocation, identity snapshots and request fingerprint.");
            if (!record.UseDemoCertificate && (record.IssuerTaxId.All(c => c == '0') || record.RecipientTaxId.All(c => c == '0')))
                throw new InvalidOperationException("A real withholding assessment requires completed taxpayer identifiers. Zero placeholders belong only to the local demo simulation.");
            foreach (var place in new[] { (record.IssuerNitku, record.IssuerTaxId), (record.RecipientNitku, record.RecipientTaxId) })
                if (place.Item1 is { } nitku && (!Regex.IsMatch(nitku, "^[0-9]{22}$") || !nitku.StartsWith(place.Item2.Length == 15 ? "0" + place.Item2 : place.Item2, StringComparison.Ordinal)))
                    throw new InvalidOperationException("NITKU must contain 22 digits and match its taxpayer identity.");
            TaxCalculationSnapshot snapshot;
            try { snapshot = JsonSerializer.Deserialize<TaxCalculationSnapshot>(record.TaxSnapshotJson) ?? throw new JsonException(); }
            catch (JsonException) { throw new InvalidOperationException("Withholding tax snapshot is invalid."); }
            if (snapshot.TaxDate != record.TaxDate || snapshot.Lines.Count != 1 || snapshot.Components.Count != 1 || snapshot.TaxAmount != 0 ||
                snapshot.NetAmount != record.ConsiderationAmount || snapshot.WithholdingAmount != record.Amount || snapshot.Components[0].TaxableBase != record.TaxableBase ||
                !snapshot.Components[0].Rule.Withholding || snapshot.Components[0].Rule.TaxType != "PPh" ||
                snapshot.Components[0].Rule.TaxCodeId != record.TaxCodeId || snapshot.Components[0].Rule.RateVersionId != record.TaxRateVersionId)
                throw new InvalidOperationException("Withholding amounts must agree with their immutable Tax Code/rate/DPP snapshot.");
            var payment = Payments.Local.SingleOrDefault(x => x.Id == record.PaymentId) ?? await Payments.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == record.PaymentId, token);
            var allocation = PaymentAllocations.Local.SingleOrDefault(x => x.Id == record.PaymentAllocationId) ??
                await PaymentAllocations.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == record.PaymentAllocationId, token);
            if (allocation.PaymentId != payment.Id || allocation.OpenItemId != record.OpenItemId || payment.CurrencyId != record.CurrencyId ||
                payment.ExchangeRateSnapshot != record.ExchangeRateSnapshot || record.TaxDate > payment.TransactionDate ||
                payment.Direction is not PaymentDirections.Inbound and not PaymentDirections.Outbound)
                throw new InvalidOperationException("Withholding source, currency, rate and recognition date must match the payment.");
            var source = OpenItems.Local.SingleOrDefault(x => x.Id == record.OpenItemId) ??
                await OpenItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == record.OpenItemId, token);
            var rule = snapshot.Components[0].Rule;
            if (source.SourceNumber != record.SourceNumber || source.DocumentDate > record.TaxDate || source.CurrencyId != record.CurrencyId ||
                source.BranchId != payment.BranchId || source.BusinessPartnerId != payment.BusinessPartnerId ||
                source.ItemType != (payment.IsCashInbound ? OpenItemTypes.Receivable : OpenItemTypes.Payable) || snapshot.PricesIncludeTax ||
                (payment.IsCashInbound ? rule.ReceivableAccountId : rule.PayableAccountId) != record.FinanceAccountId ||
                rule.Code != record.TaxCode || snapshot.Lines[0].LineId != record.Id || snapshot.Components[0].LineId != record.Id)
                throw new InvalidOperationException("Withholding source and account mapping must agree with its assessment snapshot.");
            var calculated = TaxMath.Calculate(record.TaxDate, snapshot.CurrencyCode, snapshot.CurrencyDigits, snapshot.RoundingIncrement,
                [new(record.Id, record.ConsiderationAmount)], [rule], false);
            if (calculated.Components[0] != snapshot.Components[0] || calculated.Lines[0] != snapshot.Lines[0])
                throw new InvalidOperationException("Withholding calculation does not agree with its stored rate, DPP and rounding rules.");
            if (entry.State == EntityState.Added)
            {
                if (IndonesianWithholdingRounding.Applies(snapshot) && (rule.TaxableBaseRoundingIncrement != 1m || rule.TaxAmountRoundingIncrement != 1m ||
                    rule.RoundingReference != IndonesianWithholdingRounding.Reference))
                    throw new InvalidOperationException("Indonesian PPh assessments must snapshot whole-rupiah DPP and withholding rounding under PER-11/PJ/2025 Article 129.");
                if (record.Status != PaymentWithholdingStatuses.Draft || payment.Status != PaymentStatuses.Draft || allocation.IsDeleted ||
                    allocation.Amount != record.GrossAllocationAmount || record.ArchiveKey != Guid.Empty)
                    throw new InvalidOperationException("New withholding assessments require an active allocation on a Draft payment.");
            }
            else
            {
                string[] allowed = [nameof(PaymentWithholding.Status), nameof(PaymentWithholding.ArchiveKey), nameof(PaymentWithholding.PostingJournalEntryId),
                    nameof(PaymentWithholding.ReversalJournalEntryId), nameof(PaymentWithholding.ReversalDate), nameof(PaymentWithholding.CorrectionReason),
                    nameof(PaymentWithholding.PostedAt), nameof(PaymentWithholding.PostedBy), nameof(PaymentWithholding.UpdatedAt), nameof(PaymentWithholding.UpdatedBy), nameof(PaymentWithholding.Version)];
                if (entry.Properties.Any(x => x.IsModified && !allowed.Contains(x.Metadata.Name)))
                    throw new InvalidOperationException("Withholding assessment snapshots are immutable. Cancel the Draft assessment to replace it.");
                var old = entry.OriginalValues.GetValue<string>(nameof(PaymentWithholding.Status));
                if (old == record.Status && entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not nameof(PaymentWithholding.UpdatedAt)
                    and not nameof(PaymentWithholding.UpdatedBy) and not nameof(PaymentWithholding.Version)))
                    throw new InvalidOperationException("Assessment lifecycle metadata changes only with its posting or correction transition.");
                if (record.ArchiveKey != Guid.Empty && (record.Status != PaymentWithholdingStatuses.Cancelled || record.ArchiveKey != record.Id || payment.Status != PaymentStatuses.Draft))
                    throw new InvalidOperationException("Only a replaced Draft assessment may release its source allocation.");
                var valid = old == record.Status || old == PaymentWithholdingStatuses.Draft && record.Status == PaymentWithholdingStatuses.Cancelled &&
                    payment.Status is PaymentStatuses.Draft or PaymentStatuses.Cancelled || old == PaymentWithholdingStatuses.Draft && record.Status == PaymentWithholdingStatuses.Posted && payment.Status == PaymentStatuses.Posted ||
                    old == PaymentWithholdingStatuses.Posted && record.Status == PaymentWithholdingStatuses.Reversed && payment.Status == PaymentStatuses.Reversed;
                if (!valid) throw new InvalidOperationException("Withholding must follow the payment posting/correction lifecycle.");
            }
            if (record.Status is PaymentWithholdingStatuses.Posted or PaymentWithholdingStatuses.Reversed &&
                (!record.PostingJournalEntryId.HasValue || !record.PostedAt.HasValue || !record.PostedBy.HasValue))
                throw new InvalidOperationException("Posted withholding requires its original journal and actual posting actor/time.");
            if (record.Status == PaymentWithholdingStatuses.Reversed && (!record.ReversalJournalEntryId.HasValue || !record.ReversalDate.HasValue || string.IsNullOrWhiteSpace(record.CorrectionReason)))
                throw new InvalidOperationException("Reversed withholding requires a dated correction journal and reason.");
            if (record.UseDemoCertificate && !await SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token))
                throw new InvalidOperationException("Simulated certificates are available only in the administrator-configured demo deployment.");
        }
        foreach (var entry in ChangeTracker.Entries<WithholdingCertificateEvent>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State != EntityState.Added) throw new InvalidOperationException("Withholding certificate history is append-only.");
            var item = entry.Entity;
            if (!WithholdingCertificateActions.All.Contains(item.Action) || item.Sequence <= 0 || item.RequestId == Guid.Empty ||
                !Regex.IsMatch(item.RequestHash, "^[A-F0-9]{64}$") || item.EffectiveDate == default ||
                item.Action != WithholdingCertificateActions.CorrectionRequired && string.IsNullOrWhiteSpace(item.Reference) ||
                item.Action != WithholdingCertificateActions.Recorded && string.IsNullOrWhiteSpace(item.Reason))
                throw new InvalidOperationException("Certificate evidence requires a reference, effective date, sequence and idempotent request.");
            var withholding = PaymentWithholdings.Local.SingleOrDefault(x => x.Id == item.PaymentWithholdingId) ??
                await PaymentWithholdings.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == item.PaymentWithholdingId, token);
            if (item.EffectiveDate < withholding.TaxDate || item.IsDemo && !withholding.UseDemoCertificate ||
                item.Action is WithholdingCertificateActions.CorrectionRequired or WithholdingCertificateActions.CancellationConfirmed && withholding.Status != PaymentWithholdingStatuses.Reversed)
                throw new InvalidOperationException("Certificate evidence does not match its assessment or accounting correction.");
        }
        // Caches must include the historical assessment retained on a cancelled or
        // reversed payment, but not a Draft assessment explicitly replaced by the user.
        var affected = changed.Select(x => x.Entity.PaymentId).Concat(ChangeTracker.Entries<Payment>()
            .Where(x => x.State == EntityState.Modified && x.Property(nameof(Payment.WithholdingAmount)).IsModified || x.State == EntityState.Added && x.Entity.WithholdingAmount != 0)
            .Select(x => x.Entity.Id)).Concat(ChangeTracker.Entries<PaymentAllocation>()
            .Where(x => x.State == EntityState.Modified && x.Property(nameof(PaymentAllocation.WithholdingAmount)).IsModified || x.State == EntityState.Added && x.Entity.WithholdingAmount != 0)
            .Select(x => x.Entity.PaymentId)).Distinct().ToArray();
        foreach (var id in affected)
        {
            var records = await PaymentWithholdings.IgnoreQueryFilters().AsNoTracking().Where(x => x.PaymentId == id).ToDictionaryAsync(x => x.Id, token);
            foreach (var entry in ChangeTracker.Entries<PaymentWithholding>().Where(x => x.Entity.PaymentId == id)) records[entry.Entity.Id] = entry.Entity;
            var active = records.Values.Where(x => x.ArchiveKey == Guid.Empty).ToArray();
            var payment = Payments.Local.SingleOrDefault(x => x.Id == id) ?? await Payments.IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id, token);
            if (payment.WithholdingAmount != active.Sum(x => x.Amount) || payment.WithholdingAmount < 0 || payment.WithholdingAmount >= payment.Amount || payment.CashAmount < 0)
                throw new InvalidOperationException("Payment gross, withholding and net cash totals must reconcile.");
            var lines = await PaymentAllocations.IgnoreQueryFilters().AsNoTracking().Where(x => x.PaymentId == id).ToDictionaryAsync(x => x.Id, token);
            foreach (var entry in ChangeTracker.Entries<PaymentAllocation>().Where(x => x.Entity.PaymentId == id)) lines[entry.Entity.Id] = entry.Entity;
            foreach (var line in lines.Values)
                if (line.WithholdingAmount != active.Where(x => x.PaymentAllocationId == line.Id).Sum(x => x.Amount) || line.WithholdingAmount < 0 ||
                    line.WithholdingAmount >= line.Amount || line.IsDeleted && line.WithholdingAmount != 0)
                    throw new InvalidOperationException("Allocation withholding must agree with its retained assessments and leave positive net cash.");
        }
    }
}
