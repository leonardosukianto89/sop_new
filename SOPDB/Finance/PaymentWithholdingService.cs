using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Finance;

public sealed class PaymentWithholdingService(ApplicationDbContext db, IPermissionChecker permissions, MasterCodeService numbers, AuditService audit) : IPaymentWithholdingService
{
    public async Task<PaymentWithholdingView?> GetPaymentAsync(Guid paymentId, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == paymentId, token);
        if (payment is null) return null;
        var currency = await db.Currencies.Where(x => x.Id == payment.CurrencyId).Select(x => x.CurrencyCode).SingleAsync(token);
        var lines = await db.PaymentAllocations.AsNoTracking().Where(x => x.PaymentId == payment.Id).OrderBy(x => x.LineNumber).Take(251).ToArrayAsync(token);
        var records = await db.PaymentWithholdings.AsNoTracking().Where(x => x.PaymentId == payment.Id).OrderBy(x => x.CreatedAt).ThenBy(x => x.Number).Take(251).ToArrayAsync(token);
        if (lines.Length > 250 || records.Length > 250) throw new InvalidOperationException("This payment exceeds the withholding page limit. Use separate payment batches.");
        var allocationViews = new List<WithholdingAllocationView>();
        foreach (var line in lines)
        {
            var basis = await GetBasisAsync(line.Id, user, token);
            if (basis is null) continue;
            allocationViews.Add(new(line.Id, line.OpenItemId, basis.SourceNumber, basis.InvoiceDate, line.Amount, line.WithholdingAmount, basis.InvoiceConsideration, basis.SuggestedConsideration));
        }
        var ids = records.Select(x => x.Id).ToArray();
        var certificates = await db.WithholdingCertificateEvents.AsNoTracking().Where(x => ids.Contains(x.PaymentWithholdingId)).OrderBy(x => x.Sequence).ToArrayAsync(token);
        var accountIds = records.Select(x => x.FinanceAccountId).Distinct().ToArray();
        var accounts = await db.FinanceAccounts.AsNoTracking().Where(x => accountIds.Contains(x.Id)).Select(x => new { x.Id, x.AccountNumber, x.Name }).ToDictionaryAsync(x => x.Id, token);
        var journalIds = records.SelectMany(x => new[] { x.PostingJournalEntryId, x.ReversalJournalEntryId }).Where(x => x.HasValue).Select(x => x!.Value).ToArray();
        var visibleJournals = await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.View)
            ? (await db.JournalEntries.AsNoTracking().Where(x => journalIds.Contains(x.Id)).Select(x => x.Id).ToArrayAsync(token)).ToHashSet() : [];
        var views = records.Select(x =>
        {
            var rule = JsonSerializer.Deserialize<TaxCalculationSnapshot>(x.TaxSnapshotJson)!.Components.Single().Rule;
            var account = accounts.GetValueOrDefault(x.FinanceAccountId);
            return new WithholdingAssessmentView(x.Id, x.Number, x.PaymentAllocationId, x.SourceNumber, x.Status, x.Version, x.TaxCode, x.GovernmentCode,
                x.TaxDate, x.ConsiderationAmount, x.TaxableBase, x.Amount, account is null ? "Unavailable" : account.AccountNumber + " · " + account.Name,
                rule.RatePercentage, rule.BaseNumerator, rule.BaseDenominator, rule.TaxableBaseRoundingIncrement, rule.TaxAmountRoundingIncrement, rule.RoundingReference,
                x.IssuerName, x.IssuerTaxId, x.RecipientName, x.RecipientTaxId,
                x.IssuerNitku, x.RecipientNitku, x.BasisReason, x.UseDemoCertificate,
                x.PostingJournalEntryId.HasValue && visibleJournals.Contains(x.PostingJournalEntryId.Value) ? x.PostingJournalEntryId : null,
                x.ReversalJournalEntryId.HasValue && visibleJournals.Contains(x.ReversalJournalEntryId.Value) ? x.ReversalJournalEntryId : null, x.ReversalDate, x.CorrectionReason,
                certificates.Where(c => c.PaymentWithholdingId == x.Id).Select(c => new WithholdingCertificateView(c.Sequence, c.Action, c.Reference, c.EffectiveDate, c.IsDemo, c.Reason, c.CreatedAt)).ToArray());
        }).ToArray();
        var codes = await db.TaxCodes.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted && x.IsWithholding && x.TaxType == "PPh" &&
            (x.AppliesTo == "Both" || x.AppliesTo == (payment.IsCashInbound ? "Sales" : "Purchase"))).OrderBy(x => x.Code)
            .Select(x => new WithholdingTaxOption(x.Id, x.Code, x.Name)).ToArrayAsync(token);
        var canEdit = await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Edit);
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Payment, token))
        {
            var fieldPolicy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Payment, cancellationToken: token);
            canEdit = canEdit && WithholdingReadPolicy.Fields[PermissionResources.Payment].Where(x => x.StartsWith("withholding.", StringComparison.Ordinal)).All(fieldPolicy.CanEdit);
        }
        var oldAction = db.ScopeCommandAction;
        try { db.ScopeCommandAction = PermissionActions.Edit; canEdit = canEdit && await db.Payments.AnyAsync(x => x.Id == paymentId, token); }
        finally { db.ScopeCommandAction = oldAction; }
        return new(payment.Id, payment.Number, payment.Direction, payment.Status, payment.Version, currency, payment.TransactionDate,
            payment.Amount, payment.WithholdingAmount, payment.NetPaymentAmount, payment.FeeAmount, payment.CashAmount,
            await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token), canEdit, allocationViews, codes, views);
    }

    public async Task<WithholdingBasisSuggestion?> GetBasisAsync(Guid allocationId, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.View, false, token);
        var allocation = await db.PaymentAllocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == allocationId, token);
        if (allocation is null) return null;
        var item = await db.OpenItems.AsNoTracking().SingleOrDefaultAsync(x => x.Id == allocation.OpenItemId, token);
        if (item is null) return null;
        decimal? consideration = null;
        if (item.SourceId.HasValue && item.SourceType == "SalesInvoice" && await permissions.HasPermissionAsync(user, PermissionResources.SalesInvoice, PermissionActions.View))
        {
            var invoice = await db.SalesInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.SourceId && x.OpenItemId == item.Id && x.TotalAmount == item.OriginalAmount, token);
            if (invoice is not null && await SourceFieldsAsync(user, PermissionResources.SalesInvoice, ["subtotalAmount", "discountAmount", "taxAmount", "totalAmount"], token)) consideration = invoice.TotalAmount - invoice.TaxAmount;
        }
        if (item.SourceId.HasValue && item.SourceType == "SupplierInvoice" && await permissions.HasPermissionAsync(user, PermissionResources.Purchasing, PermissionActions.View))
        {
            var invoice = await db.SupplierInvoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.SourceId && x.OpenItemId == item.Id && x.TotalAmount == item.OriginalAmount, token);
            if (invoice is not null && await SourceFieldsAsync(user, PermissionResources.Purchasing, ["totalAmount", "taxAmount"], token)) consideration = invoice.TotalAmount - invoice.TaxAmount;
        }
        var digits = await db.Currencies.Where(x => x.Id == item.CurrencyId).Select(x => x.MinorUnitDigits).SingleAsync(token);
        return new(item.Id, item.SourceNumber, item.OriginalAmount, consideration, allocation.Amount,
            consideration.HasValue ? decimal.Round(consideration.Value * allocation.Amount / item.OriginalAmount, digits, MidpointRounding.AwayFromZero) : null, item.DocumentDate);
    }

    public async Task<PaymentResult> AddWithholdingAsync(AddPaymentWithholdingCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token);
        var actor = Actor(user); var requestHash = Hash(new { Actor = actor, Command = command });
        if (command.RequestId == Guid.Empty) return PaymentResult.Failure("A withholding request identifier is required.");
        var replay = await db.PaymentWithholdings.AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == command.RequestId, token);
        if (replay is not null) return replay.RequestHash == requestHash ? PaymentResult.Success(replay.PaymentId, replay.Number) : PaymentResult.Failure("This withholding request was already used with different values.");
        var allocation = await db.PaymentAllocations.SingleOrDefaultAsync(x => x.Id == command.PaymentAllocationId, token);
        if (allocation is null) return PaymentResult.Failure("Payment allocation is unavailable in your access scope.");
        var payment = await PaymentForUpdateAsync(allocation.PaymentId, token);
        if (payment is null || payment.Status != PaymentStatuses.Draft || payment.Version != command.PaymentVersion)
            return PaymentResult.Failure("Withholding can be added only to the latest Draft payment.");
        if (payment.Direction is not PaymentDirections.Inbound and not PaymentDirections.Outbound)
            return PaymentResult.Failure("Allocate an invoice on a customer receipt or supplier payment before adding withholding.");
        if (await db.PaymentWithholdings.AnyAsync(x => x.PaymentAllocationId == allocation.Id && x.TaxCodeId == command.TaxCodeId && x.ArchiveKey == Guid.Empty, token))
            return PaymentResult.Failure("This allocation already has an assessment for the selected Tax Code. Cancel it before replacing it.");
        var item = await db.OpenItems.SingleOrDefaultAsync(x => x.Id == allocation.OpenItemId, token);
        if (item is null || item.BusinessPartnerId != payment.BusinessPartnerId || item.CurrencyId != payment.CurrencyId || item.BranchId != payment.BranchId)
            return PaymentResult.Failure("Withholding requires the matching invoice, partner, currency and branch.");
        if (command.TaxDate < item.DocumentDate || command.TaxDate > payment.TransactionDate || command.TaxDate > await BusinessDateClock.CompanyTodayAsync(db, token))
            return PaymentResult.Failure("Tax recognition must be on or after the source document date and no later than payment or today.");
        if (command.ConsiderationAmount <= 0 || command.BasisReason?.Length > 500) return PaymentResult.Failure("Enter the taxable consideration excluding VAT and a reason of at most 500 characters.");
        var basis = await GetBasisAsync(allocation.Id, user, token);
        var reason = Clean(command.BasisReason);
        var currency = await db.Currencies.AsNoTracking().SingleAsync(x => x.Id == payment.CurrencyId, token);
        if (decimal.Round(command.ConsiderationAmount, currency.MinorUnitDigits) != command.ConsiderationAmount)
            return PaymentResult.Failure("Taxable consideration exceeds the currency precision.");
        var suggested = basis?.SuggestedConsideration is { } value ? decimal.Round(value, currency.MinorUnitDigits, MidpointRounding.AwayFromZero) : (decimal?)null;
        if ((!suggested.HasValue || suggested != command.ConsiderationAmount) && (reason?.Length ?? 0) < 8)
            return PaymentResult.Failure("Explain the taxable basis when it differs from the invoice proportion or the imported source has no tax breakdown.");
        var maximum = basis?.InvoiceConsideration ?? item.OriginalAmount;
        var reserved = await db.PaymentWithholdings.IgnoreQueryFilters().AsNoTracking().Where(x => x.OpenItemId == item.Id && x.TaxCodeId == command.TaxCodeId &&
            (x.Status == PaymentWithholdingStatuses.Draft || x.Status == PaymentWithholdingStatuses.Posted)).SumAsync(x => (decimal?)x.ConsiderationAmount, token) ?? 0;
        if (command.ConsiderationAmount + reserved > maximum)
            return PaymentResult.Failure("The taxable basis exceeds the remaining source consideration for this Tax Code.");
        var priorCorrections = await db.PaymentWithholdings.IgnoreQueryFilters().Where(x => x.OpenItemId == item.Id && x.TaxCodeId == command.TaxCodeId && x.Status == PaymentWithholdingStatuses.Reversed).Select(x => x.Id).ToArrayAsync(token);
        if (await db.WithholdingCertificateEvents.IgnoreQueryFilters().AnyAsync(x => priorCorrections.Contains(x.PaymentWithholdingId) && x.Action == WithholdingCertificateActions.Recorded &&
            !db.WithholdingCertificateEvents.IgnoreQueryFilters().Any(y => y.PaymentWithholdingId == x.PaymentWithholdingId && y.Action == WithholdingCertificateActions.CancellationConfirmed), token))
            return PaymentResult.Failure("Resolve the reversed source certificate before recording a new assessment for the same invoice and Tax Code.");
        var taxCode = await db.TaxCodes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == command.TaxCodeId && x.IsActive && !x.IsDeleted && x.IsWithholding && x.TaxType == "PPh", token);
        if (taxCode is null) return PaymentResult.Failure("Select an active PPh withholding Tax Code with published dated rates.");
        var id = Guid.NewGuid(); TaxCalculationSnapshot snapshot;
        try { snapshot = await new TaxCalculationService(db, permissions).CalculateAsync(new(payment.CurrencyId, command.TaxDate,
            payment.Direction == PaymentDirections.Inbound ? "Sales" : "Purchase", [taxCode.Id], [new(id, command.ConsiderationAmount)]), user, token); }
        catch (InvalidOperationException exception) { return PaymentResult.Failure(exception.Message); }
        snapshot = IndonesianWithholdingRounding.Apply(snapshot);
        if (snapshot.Components.Count != 1 || !snapshot.Components[0].Rule.Withholding || snapshot.WithholdingAmount <= 0 ||
            snapshot.WithholdingAmount + allocation.WithholdingAmount >= allocation.Amount || payment.IsCashInbound && payment.FeeAmount > payment.Amount - payment.WithholdingAmount - snapshot.WithholdingAmount)
            return PaymentResult.Failure("Withholding must leave positive net allocation cash and cover any bank fee.");
        var account = payment.Direction == PaymentDirections.Inbound ? snapshot.Components[0].Rule.ReceivableAccountId : snapshot.Components[0].Rule.PayableAccountId;
        if (!account.HasValue || !await ValidAccountAsync(account.Value, payment.Direction == PaymentDirections.Inbound ? "Asset" : "Liability", token))
            return PaymentResult.Failure("Configure a dedicated active withholding receivable/payable account on the Tax Code.");
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Company, PermissionActions.View) || !await permissions.HasPermissionAsync(user, PermissionResources.BusinessPartner, PermissionActions.View) ||
            !await SourceFieldsAsync(user, PermissionResources.Company, ["legalName", "taxId"], token) || !await SourceFieldsAsync(user, PermissionResources.BusinessPartner, ["name", "taxId"], token))
            throw new UnauthorizedAccessException("Withholding requires access to the source taxpayer identity fields.");
        var companyId = await db.Branches.Where(x => x.Id == payment.BranchId).Select(x => (Guid?)x.CompanyId).SingleOrDefaultAsync(token);
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == companyId, token);
        var partner = await db.BusinessPartners.AsNoTracking().SingleOrDefaultAsync(x => x.Id == item.BusinessPartnerId, token);
        if (company is null || partner is null) return PaymentResult.Failure("The source company or partner is unavailable in your access scope.");
        var companyTin = Digits(company.TaxId); var partnerTin = Digits(partner.TaxId);
        var demoMode = command.UseDemoCertificate && await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token);
        if (command.UseDemoCertificate && !demoMode) return PaymentResult.Failure("Simulated certificates are available only in the configured demo deployment.");
        bool CompleteTin(string value) => Regex.IsMatch(value, "^[0-9]{15,16}$") && value.Any(c => c != '0');
        if (!demoMode && (!CompleteTin(companyTin) || !CompleteTin(partnerTin)))
            return PaymentResult.Failure("Complete the company and partner taxpayer identifiers before recording withholding.");
        // The pre-existing demo masters need not be rewritten to simulate tax.
        // Zero identity is retained only inside an explicitly labelled local demo
        // assessment; it must never be treated as a verified taxpayer identifier.
        if (demoMode && !CompleteTin(companyTin)) companyTin = "0000000000000000";
        if (demoMode && !CompleteTin(partnerTin)) partnerTin = "0000000000000000";
        var issuerTin = payment.IsCashInbound ? partnerTin : companyTin; var recipientTin = payment.IsCashInbound ? companyTin : partnerTin;
        foreach (var place in new[] { (command.IssuerNitku, issuerTin), (command.RecipientNitku, recipientTin) })
            if (!string.IsNullOrWhiteSpace(place.Item1) && (!Regex.IsMatch(place.Item1.Trim(), "^[0-9]{22}$") || !place.Item1.Trim().StartsWith(place.Item2.Length == 15 ? "0" + place.Item2 : place.Item2, StringComparison.Ordinal)))
                return PaymentResult.Failure("NITKU must contain 22 digits matching the taxpayer identifier.");
        // Allocate the number before changing money caches: numbering may save its counter.
        var number = await numbers.NextCodeAsync("PAYMENT_WITHHOLDING", "WHT", 5);
        var now = DateTime.UtcNow;
        var record = new PaymentWithholding { Id = id, Number = number, PaymentId = payment.Id, PaymentAllocationId = allocation.Id, OpenItemId = item.Id,
            TaxCodeId = taxCode.Id, TaxRateVersionId = snapshot.Components[0].Rule.RateVersionId, CurrencyId = payment.CurrencyId, FinanceAccountId = account.Value,
            TaxDate = command.TaxDate, GrossAllocationAmount = allocation.Amount, ConsiderationAmount = snapshot.NetAmount, TaxableBase = snapshot.Components[0].TaxableBase,
            Amount = snapshot.WithholdingAmount, ExchangeRateSnapshot = payment.ExchangeRateSnapshot, TaxSnapshotJson = JsonSerializer.Serialize(snapshot),
            TaxCode = taxCode.Code, TaxName = taxCode.Name, GovernmentCode = taxCode.GovernmentCode, SourceNumber = item.SourceNumber,
            IssuerName = payment.IsCashInbound ? partner.Name : company.LegalName, IssuerTaxId = issuerTin,
            RecipientName = payment.IsCashInbound ? company.LegalName : partner.Name, RecipientTaxId = recipientTin,
            IssuerNitku = Clean(command.IssuerNitku), RecipientNitku = Clean(command.RecipientNitku), BasisReason = reason,
            UseDemoCertificate = command.UseDemoCertificate, RequestId = command.RequestId, RequestHash = requestHash,
            CreatedAt = now, UpdatedAt = now, CreatedBy = actor, UpdatedBy = actor };
        db.PaymentWithholdings.Add(record); allocation.WithholdingAmount += record.Amount; allocation.Version++;
        payment.WithholdingAmount += record.Amount; payment.Version++; payment.UpdatedAt = now; payment.UpdatedBy = actor;
        if (record.UseDemoCertificate) db.WithholdingCertificateEvents.Add(new() { PaymentWithholdingId = id, Sequence = 1, RequestId = Guid.NewGuid(),
            RequestHash = Hash(new { Assessment = id, Adapter = "LocalDemoCertificate" }), Reference = "DEMO-" + number, EffectiveDate = record.TaxDate,
            IsDemo = true, Reason = "Local demo certificate; no request was sent to the tax authority.", CreatedAt = now, CreatedBy = actor });
        await audit.WriteAsync(user, "ADD_WITHHOLDING", PermissionResources.Payment, payment.Id.ToString(), "Recorded withholding assessment " + number,
            after: new { Assessment = record, payment.Amount, payment.WithholdingAmount, payment.CashAmount }, isSensitive: true, cancellationToken: token);
        return PaymentResult.Success(payment.Id, number);
    }

    public async Task<PaymentResult> CancelWithholdingAsync(CancelPaymentWithholdingCommand command, ClaimsPrincipal user, CancellationToken token = default)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token); var actor = Actor(user);
        var item = await db.PaymentWithholdings.SingleOrDefaultAsync(x => x.Id == command.WithholdingId, token);
        if (item is null) return PaymentResult.Failure("Withholding is unavailable in your access scope.");
        var payment = await PaymentForUpdateAsync(item.PaymentId, token);
        if (payment is null || payment.Status != PaymentStatuses.Draft || payment.Version != command.PaymentVersion || item.Status != PaymentWithholdingStatuses.Draft)
            return PaymentResult.Failure("Only the latest Draft withholding assessment can be cancelled.");
        var reason = Clean(command.Reason); if (reason is null || reason.Length is < 8 or > 500) return PaymentResult.Failure("Enter a cancellation reason of 8–500 characters.");
        var allocation = await db.PaymentAllocations.SingleAsync(x => x.Id == item.PaymentAllocationId, token);
        var before = JsonSerializer.Serialize(item); item.Status = PaymentWithholdingStatuses.Cancelled; item.ArchiveKey = item.Id; item.CorrectionReason = reason;
        item.UpdatedAt = DateTime.UtcNow; item.UpdatedBy = actor; item.Version++;
        allocation.WithholdingAmount -= item.Amount; allocation.Version++; payment.WithholdingAmount -= item.Amount; payment.Version++; payment.UpdatedAt = item.UpdatedAt; payment.UpdatedBy = actor;
        await audit.WriteAsync(user, "CANCEL_WITHHOLDING", PermissionResources.Payment, payment.Id.ToString(), "Cancelled Draft assessment " + item.Number,
            before: before, after: item, isSensitive: true, cancellationToken: token);
        return PaymentResult.Success(payment.Id, item.Number);
    }

    public Task<PaymentResult> RecordWithholdingCertificateAsync(RecordWithholdingCertificateCommand command, ClaimsPrincipal user, CancellationToken token = default) =>
        CertificateAsync(command.WithholdingId, command.WithholdingVersion, command.Reference, command.CertificateDate, command.Note, command.RequestId, false, user, token);
    public Task<PaymentResult> ConfirmWithholdingCancellationAsync(ConfirmWithholdingCancellationCommand command, ClaimsPrincipal user, CancellationToken token = default) =>
        CertificateAsync(command.WithholdingId, command.WithholdingVersion, command.Reference, command.ConfirmationDate, command.Reason, command.RequestId, true, user, token);

    private async Task<PaymentResult> CertificateAsync(Guid id, long version, string reference, DateOnly date, string? reason, Guid requestId, bool cancellation, ClaimsPrincipal user, CancellationToken token)
    {
        await AccessAsync(user, PermissionActions.Edit, true, token); var actor = Actor(user);
        var hash = Hash(new { Id = id, Version = version, Reference = reference, Date = date, Reason = reason, Request = requestId, Cancellation = cancellation, Actor = actor });
        var replay = await db.WithholdingCertificateEvents.SingleOrDefaultAsync(x => x.RequestId == requestId, token);
        if (replay is not null)
        {
            if (replay.RequestHash != hash) return PaymentResult.Failure("The certificate request was already used with different values.");
            var previous = await db.PaymentWithholdings.AsNoTracking().SingleAsync(x => x.Id == replay.PaymentWithholdingId, token);
            return PaymentResult.Success(previous.PaymentId, previous.Number);
        }
        var record = await db.PaymentWithholdings.SingleOrDefaultAsync(x => x.Id == id, token);
        if (record is null) return PaymentResult.Failure("Withholding is unavailable in your access scope.");
        var payment = await PaymentForUpdateAsync(record.PaymentId, token);
        if (payment is null || record.Version != version) return PaymentResult.Failure("Withholding changed. Reload its latest version.");
        if (cancellation ? record.Status != PaymentWithholdingStatuses.Reversed : record.Status is PaymentWithholdingStatuses.Cancelled or PaymentWithholdingStatuses.Reversed || payment.Status is PaymentStatuses.PendingApproval or PaymentStatuses.Approved)
            return PaymentResult.Failure("Record certificate evidence on a Draft or Posted assessment; confirm cancellation only after accounting reversal.");
        reference = reference?.Trim() ?? ""; reason = Clean(reason);
        if (requestId == Guid.Empty || reference.Length is < 1 or > 100 || date < record.TaxDate || date > await BusinessDateClock.CompanyTodayAsync(db, token) ||
            cancellation && (date < record.ReversalDate || (reason?.Length ?? 0) < 8) || reason?.Length > 500)
            return PaymentResult.Failure("Enter the certificate reference, a valid effective date, request identifier and correction reason.");
        var history = await db.WithholdingCertificateEvents.Where(x => x.PaymentWithholdingId == id).OrderBy(x => x.Sequence).ToArrayAsync(token);
        if (cancellation && history.All(x => x.Action != WithholdingCertificateActions.Recorded)) return PaymentResult.Failure("There is no recorded certificate to cancel.");
        if (cancellation && history.LastOrDefault(x => x.Action == WithholdingCertificateActions.Recorded) is { } previousCertificate && date < previousCertificate.EffectiveDate)
            return PaymentResult.Failure("Certificate cancellation cannot predate the recorded certificate issue date.");
        if (!cancellation && history.Any(x => x.Action == WithholdingCertificateActions.Recorded) && (reason?.Length ?? 0) < 8)
            return PaymentResult.Failure("Explain why an existing certificate reference is being corrected.");
        if (record.UseDemoCertificate && !reference.StartsWith("DEMO-", StringComparison.Ordinal)) return PaymentResult.Failure("A simulated certificate reference must retain the DEMO prefix.");
        if (!record.UseDemoCertificate && reference.StartsWith("DEMO-", StringComparison.Ordinal)) return PaymentResult.Failure("A real certificate cannot use a simulated reference.");
        var item = new WithholdingCertificateEvent { PaymentWithholdingId = id, Sequence = history.LastOrDefault()?.Sequence + 1 ?? 1,
            RequestId = requestId, RequestHash = hash, Action = cancellation ? WithholdingCertificateActions.CancellationConfirmed : WithholdingCertificateActions.Recorded,
            Reference = reference, EffectiveDate = date, Reason = reason, IsDemo = record.UseDemoCertificate, CreatedBy = actor };
        db.WithholdingCertificateEvents.Add(item); record.Version++; record.UpdatedAt = DateTime.UtcNow; record.UpdatedBy = actor;
        await audit.WriteAsync(user, cancellation ? "CONFIRM_WITHHOLDING_CANCEL" : "RECORD_WITHHOLDING_CERTIFICATE", PermissionResources.Payment, payment.Id.ToString(),
            (cancellation ? "Confirmed tax certificate cancellation for " : "Recorded tax certificate for ") + record.Number, after: item, isSensitive: true, cancellationToken: token);
        return PaymentResult.Success(payment.Id, record.Number);
    }

    private Task AccessAsync(ClaimsPrincipal user, string action, bool editing, CancellationToken token) =>
        WithholdingReadPolicy.CheckAsync(db, permissions, user, action, editing, token: token);
    private async Task<bool> SourceFieldsAsync(ClaimsPrincipal user, string resource, string[] keys, CancellationToken token)
    {
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == resource, token)) return true;
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        return keys.All(key => policy.Rules.TryGetValue(key, out var rule) && rule.TableVisible && (!rule.IsSensitive || rule.CanViewUnmasked));
    }
    private async Task<bool> ValidAccountAsync(Guid id, string type, CancellationToken token)
    {
        return await db.FinanceAccounts.AnyAsync(x => x.Id == id && x.IsPostable && x.Status == "Active" && !x.IsDeleted &&
            db.FinanceAccountTypes.Any(t => t.Id == x.AccountTypeId && t.IsActive && t.SystemType == type) &&
            !db.FinanceAccountSubtypes.Any(s => s.Id == x.AccountSubtypeId && s.SystemBehaviorKey == "CASH") &&
            !db.OperationalAccountMappings.Any(m => m.FinanceAccountId == x.Id && (m.Role == "CASH" || m.Role == "AR" || m.Role == "AP" || m.Role == "INVENTORY")), token);
    }
    private async Task<Payment?> PaymentForUpdateAsync(Guid id, CancellationToken token)
    {
        var query = db.Payments.AsQueryable();
        if (db.Database.CurrentTransaction is not null && db.Database.IsRelational()) query = db.Database.IsNpgsql()
            ? db.Payments.FromSqlInterpolated($"SELECT * FROM \"Payments\" WHERE \"Id\"={id} FOR UPDATE")
            : db.Payments.FromSqlInterpolated($"SELECT * FROM `Payments` WHERE `Id`={id} FOR UPDATE");
        return await query.SingleOrDefaultAsync(x => x.Id == id, token);
    }
    private static Guid Actor(ClaimsPrincipal user) => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new UnauthorizedAccessException();
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
    private static string Digits(string? value) => Regex.Replace(value ?? "", "[^0-9]", "");
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
