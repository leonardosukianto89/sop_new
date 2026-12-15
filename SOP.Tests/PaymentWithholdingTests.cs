using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Theory]
    [InlineData("1124.49", "1124", "22")]
    [InlineData("1124.50", "1125", "23")]
    [InlineData("1125.49", "1125", "23")]
    [InlineData("1125.50", "1126", "23")]
    public void Withholding_indonesian_DPP_is_rounded_before_the_rate_and_PPh_uses_whole_rupiah(string consideration, string taxableBase, string amount)
    {
        var net = decimal.Parse(consideration, System.Globalization.CultureInfo.InvariantCulture);
        var line = Guid.NewGuid();
        var rule = new TaxRuleSnapshot(Guid.NewGuid(), Guid.NewGuid(), "PPH23", "PPh", "Document", 2m, 0m, 1m, 1m, true, false, null, null, Guid.NewGuid(), Guid.NewGuid());
        var unrounded = TaxMath.Calculate(new(2026, 11, 5), "IDR", 2, .01m, [new(line, net)], [rule], false);
        var result = IndonesianWithholdingRounding.Apply(unrounded);
        Assert.Equal(net, result.NetAmount);
        Assert.Equal(decimal.Parse(taxableBase, System.Globalization.CultureInfo.InvariantCulture), result.Components.Single().TaxableBase);
        Assert.Equal(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), result.WithholdingAmount);
        Assert.Equal(IndonesianWithholdingRounding.Reference, result.Components.Single().Rule.RoundingReference);
        Assert.Equal(1m, result.Components.Single().Rule.TaxableBaseRoundingIncrement);
        Assert.Equal(1m, result.Components.Single().Rule.TaxAmountRoundingIncrement);
        Assert.Equal(.01m, result.RoundingIncrement); Assert.Equal(2, result.CurrencyDigits);
    }

    [Theory]
    [InlineData(PaymentDirections.Inbound)]
    [InlineData(PaymentDirections.Outbound)]
    public async Task Withholding_partial_payment_posts_separate_dated_tax_and_cash_and_reverses_with_evidence(string direction)
    {
        await using var db = CreateDatabase();
        var (seed, code, taxAccount) = await SeedWithholdingAsync(db, direction);
        var user = Principal(seed.User);
        var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db));
        var taxes = Withholdings(db);
        var payment = await CreateWithholdingPaymentAsync(db, seed, payments, direction);
        var allocation = await db.PaymentAllocations.SingleAsync(x => x.PaymentId == payment.Id);
        var request = new AddPaymentWithholdingCommand(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported source verified against invoice", true, Guid.NewGuid());
        Ok(await taxes.AddWithholdingAsync(request, user));
        Ok(await taxes.AddWithholdingAsync(request, user)); // identical retry with its old payment version
        var record = Assert.Single(await db.PaymentWithholdings.ToArrayAsync());
        Assert.Equal(1m, record.Amount);
        Assert.Equal(50m, payment.Amount); Assert.Equal(1m, payment.WithholdingAmount);
        Assert.Equal(49m, payment.NetPaymentAmount); Assert.Equal(49m, payment.CashAmount);
        Assert.Equal(49m, allocation.NetCashAllocationAmount);
        Assert.Equal(0, seed.OpenItem.SettledAmount);
        Assert.Empty(await db.JournalEntries.ToArrayAsync());
        Assert.Empty(await db.OpenItemSettlementEvents.ToArrayAsync());
        var json = record.TaxSnapshotJson;
        Assert.Equal(2, JsonSerializer.Deserialize<TaxCalculationSnapshot>(json)!.Components.Single().Rule.RatePercentage);
        var print = await new SOPDB.Printing.DocumentPrintService(db, new AllowAllPermissionChecker()).GetAsync(user, "payment-withholding", record.Id);
        Assert.Equal(SOPAPPLICATION.Printing.DocumentPrintStatus.Found, print.Status);
        Assert.Contains("DEMO", print.Document!.Title); Assert.Contains("not issued", print.Document.Notes);
        Assert.Null(print.Document.Company!.Address);
        Assert.Contains(print.Document.Totals, x => x.Label == "Withholding" && x.Value == "1.00" || x.Label == "Withholding" && x.Value == "1,00");
        Ok(await payments.SubmitAsync(payment.Id, payment.Version, user));
        Ok(await payments.ApproveAsync(payment.Id, payment.Version, user));
        Assert.Equal(0, seed.OpenItem.SettledAmount);
        Assert.Empty(await db.JournalEntries.ToArrayAsync());
        Ok(await payments.PostAsync(payment.Id, payment.Version, user));
        Ok(await payments.PostAsync(payment.Id, payment.Version - 1, user));
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(50, seed.OpenItem.SettledAmount); Assert.Equal(1, seed.OpenItem.NonCashSettledAmount); Assert.Equal(50, seed.OpenItem.OutstandingAmount);
        var events = await db.OpenItemSettlementEvents.OrderBy(x => x.EffectiveDate).ToArrayAsync();
        Assert.Equal(2, events.Length);
        Assert.Equal("PaymentWithholding", events[0].SourceType); Assert.Equal(record.Id, events[0].SourceId);
        Assert.Equal(new DateOnly(2026, 7, 15), events[0].EffectiveDate); Assert.Equal(1, events[0].Amount);
        Assert.Equal("Payment", events[1].SourceType); Assert.Equal(49, events[1].Amount);
        Assert.Equal(new DateOnly(2026, 8, 5), events[1].EffectiveDate);
        var journals = await db.JournalEntries.ToArrayAsync(); Assert.Equal(2, journals.Length);
        var taxJournal = Assert.Single(journals, x => x.Id == record.PostingJournalEntryId);
        Assert.Equal(new DateOnly(2026, 7, 15), taxJournal.PostingDate);
        Assert.Equal(1, taxJournal.TotalDebit); Assert.Equal(1, taxJournal.TotalCredit);
        var taxLine = await db.JournalEntryLines.SingleAsync(x => x.JournalEntryId == taxJournal.Id && x.FinanceAccountId == taxAccount.Id);
        Assert.Equal(direction == PaymentDirections.Inbound ? 1m : 0m, taxLine.DebitAmount);
        Assert.Equal(direction == PaymentDirections.Outbound ? 1m : 0m, taxLine.CreditAmount);
        var cashJournal = Assert.Single(journals, x => x.SourceId == payment.Id);
        Assert.Equal(49, cashJournal.TotalDebit); Assert.Equal(49, cashJournal.TotalCredit);
        if (direction == PaymentDirections.Outbound)
        {
            var view = (await taxes.GetPaymentAsync(payment.Id, user))!;
            var xml = System.Xml.Linq.XDocument.Parse(System.Text.Encoding.UTF8.GetString(WithholdingBppuXml.Create(view)));
            Assert.Equal("BpuBulk", xml.Root!.Name.LocalName); Assert.Contains("DEMO ONLY", xml.ToString());
            Assert.Equal("24-104-24", xml.Descendants("TaxObjectCode").Single().Value);
            Assert.Equal("50", xml.Descendants("TaxBase").Single().Value); Assert.Equal("2", xml.Descendants("Rate").Single().Value);
            Assert.Equal("2026-07-15", xml.Descendants("WithholdingDate").Single().Value);
            var real = view with { Assessments = view.Assessments.Select(x => x with { IsDemo = false, Certificates = [] }).ToArray() };
            Assert.Throws<InvalidOperationException>(() => WithholdingBppuXml.Create(real));
            real = real with { Assessments = real.Assessments.Select(x => x with { IssuerNitku = "0" + x.IssuerTaxId + "000000", RecipientNitku = "0" + x.RecipientTaxId + "000000" }).ToArray() };
            Assert.DoesNotContain("DEMO ONLY", System.Text.Encoding.UTF8.GetString(WithholdingBppuXml.Create(real)));
            Assert.Throws<InvalidOperationException>(() => WithholdingBppuXml.Create(real with { Assessments = real.Assessments.Select(x => x with { GovernmentCode = "UNVERIFIED" }).ToArray() }));
        }
        Assert.Equal(json, record.TaxSnapshotJson);
        var reports = new SOPDB.Reporting.FinancialReports(db, new AllowAllPermissionChecker());
        var register = await reports.RunAsync(new("withholding", new(2026, 7, 1), new(2026, 7, 31)), user);
        var registerRow = Assert.Single(register.Rows);
        Assert.Equal(1m, registerRow["Effective Withholding"]); Assert.Equal(49m, registerRow["Net Allocation"]);
        Assert.Equal("Posted", registerRow["Status"]); Assert.Equal("DEMO", registerRow["Evidence"]);
        // Earlier recognition is visible before the later cash transaction.
        Assert.Equal(99, seed.OpenItem.OriginalAmount - events.Where(x => x.EffectiveDate <= new DateOnly(2026, 7, 31)).Sum(x => x.Amount));
        Ok(await payments.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 10), "Correct payment entered against wrong receipt"), user));
        Ok(await payments.ReverseAsync(new(payment.Id, payment.Version - 1, new(2026, 8, 10), "Correct payment entered against wrong receipt"), user));
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(0, seed.OpenItem.SettledAmount); Assert.Equal(0, seed.OpenItem.NonCashSettledAmount);
        Assert.Equal(100, seed.OpenItem.OutstandingAmount); Assert.Equal(4, await db.JournalEntries.CountAsync());
        Assert.Equal(0, await db.OpenItemSettlementEvents.SumAsync(x => x.Amount));
        Assert.Equal(PaymentWithholdingStatuses.Reversed, record.Status); Assert.NotNull(record.ReversalJournalEntryId);
        Assert.Equal(json, record.TaxSnapshotJson); Assert.Equal(1, payment.WithholdingAmount);
        var earlier = await reports.RunAsync(new("withholding", new(2026, 7, 1), new(2026, 7, 31)), user);
        Assert.Equal(1m, Assert.Single(earlier.Rows)["Effective Withholding"]);
        var corrected = await reports.RunAsync(new("withholding", new(2026, 7, 1), new(2026, 8, 10)), user);
        Assert.Equal(0m, Assert.Single(corrected.Rows)["Effective Withholding"]);
        Assert.Equal(1m, Assert.Single(corrected.Rows)["Reversed Withholding"]);
        var history = await db.WithholdingCertificateEvents.OrderBy(x => x.Sequence).ToArrayAsync();
        Assert.Equal(new[] { WithholdingCertificateActions.Recorded, WithholdingCertificateActions.CorrectionRequired }, history.Select(x => x.Action));
        Ok(await taxes.ConfirmWithholdingCancellationAsync(new(record.Id, record.Version, "DEMO-CANCEL-001", new(2026, 8, 10), "Simulated cancellation confirmed by demo adapter", Guid.NewGuid()), user));
        Assert.Equal(3, await db.WithholdingCertificateEvents.CountAsync());
        Assert.Equal(WithholdingCertificateActions.CancellationConfirmed, (await db.WithholdingCertificateEvents.OrderBy(x => x.Sequence).LastAsync()).Action);
        Assert.True(await db.AuditLogs.AnyAsync(x => x.Action == "ADD_WITHHOLDING" && x.ActorUserId == seed.User.Id));
    }

    [Fact]
    public async Task Cleared_replacement_giro_posts_net_cash_and_withholding_against_the_same_invoice()
    {
        await using var db = CreateDatabase();
        await VerifyClearedReplacementGiroAsync(db);
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Cleared_replacement_giro_posts_atomically_on_a_relational_database()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyClearedReplacementGiroAsync(db); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task VerifyClearedReplacementGiroAsync(ApplicationDbContext db)
    {
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        seed.Method.MethodType = PaymentMethodTypes.ChequeGiro;
        seed.Method.RequiresInstrument = true;
        await db.SaveChangesAsync();

        var user = Principal(seed.User);
        var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db));
        var payment = await CreateWithholdingPaymentAsync(db, seed, payments, PaymentDirections.Inbound);
        var instruments = Service(db);
        var date = new DateOnly(2026, 8, 5);
        Ok(await instruments.CreateInstrumentAsync(new(payment.Id, payment.Version, "GIRO-GROSS", null, date, date, 50m, null), user));
        var original = await db.PaymentInstruments.SingleAsync();
        var allocation = await db.PaymentAllocations.SingleAsync(x => x.PaymentId == payment.Id);
        Ok(await Withholdings(db).AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50m, "Invoice withholding evidence", true, Guid.NewGuid()), user));
        Ok(await instruments.ChangeInstrumentStatusAsync(original.Id, payment.Version, "Cancelled", date, "Replace with net amount", user));
        Ok(await instruments.CreateInstrumentAsync(new(payment.Id, payment.Version, "GIRO-NET", null, date, date, 49m, null), user));
        var replacement = await db.PaymentInstruments.SingleAsync(x => x.Id != original.Id);
        Ok(await instruments.ChangeInstrumentStatusAsync(replacement.Id, payment.Version, "Deposited", date, null, user));
        Ok(await instruments.ChangeInstrumentStatusAsync(replacement.Id, payment.Version, "Cleared", date, null, user));
        Ok(await payments.SubmitAsync(payment.Id, payment.Version, user));
        Ok(await payments.ApproveAsync(payment.Id, payment.Version, user));
        Ok(await payments.PostAsync(payment.Id, payment.Version, user));

        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(50m, seed.OpenItem.SettledAmount);
        Assert.Equal(1m, seed.OpenItem.NonCashSettledAmount);
        var withholding = await db.PaymentWithholdings.SingleAsync();
        Assert.Equal(PaymentWithholdingStatuses.Posted, withholding.Status);
        Assert.Equal(1m, (await db.JournalEntries.SingleAsync(x => x.Id == withholding.PostingJournalEntryId)).TotalDebit);
        Assert.Equal(49m, (await db.JournalEntries.SingleAsync(x => x.SourceId == payment.Id)).TotalDebit);
    }

    [Fact]
    public async Task Withholding_replacement_is_audited_and_cannot_edit_or_archive_its_source_allocation()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var user = Principal(seed.User); var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db));
        var payment = await CreateWithholdingPaymentAsync(db, seed, payments, PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync(); var taxes = Withholdings(db);
        var command = new AddPaymentWithholdingCommand(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported invoice breakdown verified", true, Guid.NewGuid());
        Ok(await taxes.AddWithholdingAsync(command, user));
        Assert.False((await taxes.AddWithholdingAsync(command with { ConsiderationAmount = 60 }, user)).Succeeded);
        Assert.False((await taxes.AddWithholdingAsync(command with { RequestId = Guid.NewGuid() }, user)).Succeeded);
        var operations = DomainIntegrationEventAssertions.Atomic<IPaymentOperationsService>(db, Service(db));
        Assert.False((await operations.RemoveAllocationAsync(allocation.Id, payment.Version, user)).Succeeded);
        // Failed atomic commands clear tracked state after their rollback. Read
        // the committed header rather than asserting against a detached copy.
        payment = await db.Payments.SingleAsync(x => x.Id == payment.Id);
        var record = await db.PaymentWithholdings.SingleAsync();
        Ok(await taxes.CancelWithholdingAsync(new(record.Id, payment.Version, "Replace incorrect imported taxable basis"), user));
        Assert.Equal(PaymentWithholdingStatuses.Cancelled, record.Status); Assert.Equal(record.Id, record.ArchiveKey);
        Assert.Equal(0, payment.WithholdingAmount); Assert.Equal(50, payment.CashAmount);
        Ok(await taxes.AddWithholdingAsync(command with { RequestId = Guid.NewGuid(), PaymentVersion = payment.Version, ConsiderationAmount = 40 }, user));
        Assert.Equal(1m, payment.WithholdingAmount); Assert.Equal(2, await db.PaymentWithholdings.CountAsync());
        Ok(await payments.CancelAsync(payment.Id, payment.Version, user));
        Assert.All(await db.PaymentWithholdings.ToArrayAsync(), x => Assert.Equal(PaymentWithholdingStatuses.Cancelled, x.Status));
        Assert.Equal(1m, payment.WithholdingAmount); Assert.Equal(49m, payment.CashAmount);
        Assert.Empty(await db.OpenItemSettlementEvents.ToArrayAsync()); Assert.Empty(await db.JournalEntries.ToArrayAsync());
    }

    [Fact]
    public async Task Withholding_receipt_requires_certificate_and_open_tax_period_before_approval()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var user = Principal(seed.User); var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db));
        var payment = await CreateWithholdingPaymentAsync(db, seed, payments, PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync(); var taxes = Withholdings(db);
        Ok(await taxes.AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported source verified against invoice", false, Guid.NewGuid()), user));
        Assert.False((await payments.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        var record = await db.PaymentWithholdings.SingleAsync();
        var certificate = new RecordWithholdingCertificateCommand(record.Id, record.Version, "BUPOT-TEST-001", new(2026, 7, 15), null, Guid.NewGuid());
        Ok(await taxes.RecordWithholdingCertificateAsync(certificate, user));
        Ok(await taxes.RecordWithholdingCertificateAsync(certificate, user));
        Assert.Single(await db.WithholdingCertificateEvents.ToArrayAsync());
        var period = await db.FiscalPeriods.SingleAsync(x => x.PeriodNo == 7);
        db.FiscalPeriodModuleLocks.Add(new() { FiscalPeriodId = period.Id, Module = FiscalModules.Finance, Status = FiscalPeriodStatuses.SoftClosed, UpdatedBy = seed.User.Id });
        await db.SaveChangesAsync();
        Assert.False((await payments.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Equal(PaymentStatuses.Draft, payment.Status); Assert.Equal(0, seed.OpenItem.SettledAmount);
    }

    [Fact]
    public async Task Withholding_immutable_assessment_rejects_amount_or_account_tampering()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var payment = await CreateWithholdingPaymentAsync(db, seed, DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db)), PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync();
        Ok(await Withholdings(db).AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported invoice source verified", true, Guid.NewGuid()), Principal(seed.User)));
        var record = await db.PaymentWithholdings.SingleAsync();
        record.FinanceAccountId = seed.CashAccount.Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        await db.Entry(record).ReloadAsync();
        record.Amount += 1;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Withholding_reader_returns_snapshot_and_certificate_history_and_denies_revoked_fields()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var user = Principal(seed.User);
        var payment = await CreateWithholdingPaymentAsync(db, seed, DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db)), PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync(); var service = Withholdings(db);
        Ok(await service.AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported invoice source verified", true, Guid.NewGuid()), user));
        var view = await service.GetPaymentAsync(payment.Id, user);
        Assert.NotNull(view); Assert.Equal(49, view.Cash); Assert.Equal(1, view.Withheld);
        var record = Assert.Single(view.Assessments);
        Assert.Equal("020000000000000", record.IssuerTaxId); Assert.Equal("010000000000000", record.RecipientTaxId);
        Assert.StartsWith("DEMO-", Assert.Single(record.Certificates).Reference);
        Assert.Equal(2, record.RatePercentage); Assert.True(view.CanEdit);
        // Defining a protected resource without its necessary field grants must
        // fail closed, including after a previously successful detail request.
        db.FieldDefinitions.Add(new FieldDefinition { Resource = SOPDB.Security.PermissionResources.Payment, FieldKey = "withholding.taxId", Name = "Taxpayer identity", IsSensitive = true });
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetPaymentAsync(payment.Id, user));
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Withholding_atomic_post_rolls_back_both_journals_and_events_and_concurrent_retries_post_once()
    {
        await using var schema = SspRelationalTestDatabase.TryCreate()!;
        var (seed, code, _) = await SeedWithholdingAsync(schema, PaymentDirections.Inbound);
        var user = Principal(seed.User);
        var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(schema, Service(schema));
        var payment = await CreateWithholdingPaymentAsync(schema, seed, payments, PaymentDirections.Inbound);
        var allocation = await schema.PaymentAllocations.SingleAsync();
        Ok(await Withholdings(schema).AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported invoice source verified", true, Guid.NewGuid()), user));
        Ok(await payments.SubmitAsync(payment.Id, payment.Version, user));
        Ok(await payments.ApproveAsync(payment.Id, payment.Version, user));
        var id = payment.Id; var version = payment.Version;
        await using (var failing = SspRelationalTestDatabase.OpenExisting(schema, new FailWithholdingPostingAudit()))
            await Assert.ThrowsAsync<InvalidOperationException>(() => DomainIntegrationEventAssertions.Atomic<IPaymentService>(failing, Service(failing)).PostAsync(id, version, user));
        schema.ChangeTracker.Clear();
        Assert.Equal(PaymentStatuses.Approved, (await schema.Payments.SingleAsync()).Status);
        Assert.Equal(PaymentWithholdingStatuses.Draft, (await schema.PaymentWithholdings.SingleAsync()).Status);
        Assert.Null((await schema.PaymentWithholdings.SingleAsync()).PostingJournalEntryId);
        Assert.Equal(0, (await schema.OpenItems.SingleAsync()).SettledAmount);
        Assert.Empty(await schema.JournalEntries.ToArrayAsync()); Assert.Empty(await schema.OpenItemSettlementEvents.ToArrayAsync());
        await using var one = SspRelationalTestDatabase.OpenExisting(schema);
        await using var two = SspRelationalTestDatabase.OpenExisting(schema);
        var results = await Task.WhenAll(DomainIntegrationEventAssertions.Atomic<IPaymentService>(one, Service(one)).PostAsync(id, version, user),
            DomainIntegrationEventAssertions.Atomic<IPaymentService>(two, Service(two)).PostAsync(id, version, user));
        Assert.All(results, Ok);
        schema.ChangeTracker.Clear();
        Assert.Equal(2, await schema.JournalEntries.CountAsync()); Assert.Equal(2, await schema.OpenItemSettlementEvents.CountAsync());
        Assert.Equal(50, (await schema.OpenItems.SingleAsync()).SettledAmount);
        Assert.Equal(1, (await schema.OpenItems.SingleAsync()).NonCashSettledAmount);
        Assert.Single(await schema.AuditLogs.Where(x => x.Action == "POST" && x.Resource == SOPDB.Security.PermissionResources.Payment).ToArrayAsync());
    }

    private sealed class FailWithholdingPostingAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Resource == "PAYMENT" && x.Entity.Action == "POST"))
                throw new InvalidOperationException("Injected withholding posting audit failure");
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task Withholding_demo_configuration_adds_only_prerequisites_once_and_preserves_later_admin_changes()
    {
        await using var db = CreateDatabase();
        var (seed, existing, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var items = await db.OpenItems.AsNoTracking().Select(x => new { x.Id, x.OriginalAmount, x.SettledAmount, x.NonCashSettledAmount }).ToArrayAsync();
        var accountCount = await db.FinanceAccounts.CountAsync();
        await SOPDB.Seeding.DemoWithholdingSeedData.EnsureAsync(db);
        Assert.Equal(accountCount + 2, await db.FinanceAccounts.CountAsync());
        var configured = await db.TaxCodes.SingleAsync(x => x.Code == SOPDB.Seeding.DemoWithholdingSeedData.TaxCode);
        Assert.Equal("24-104-24", configured.GovernmentCode); Assert.Equal(2, (await db.TaxRateVersions.SingleAsync(x => x.TaxCodeId == configured.Id)).RatePercentage);
        Assert.NotEqual(configured.PayableAccountId, configured.ReceivableAccountId);
        Assert.Equal(items, await db.OpenItems.AsNoTracking().Select(x => new { x.Id, x.OriginalAmount, x.SettledAmount, x.NonCashSettledAmount }).ToArrayAsync());
        Assert.Empty(await db.Payments.ToArrayAsync()); Assert.Empty(await db.JournalEntries.ToArrayAsync()); Assert.Empty(await db.OpenItemSettlementEvents.ToArrayAsync());
        configured.Name = "Administrator customized withholding fixture"; await db.SaveChangesAsync();
        await SOPDB.Seeding.DemoWithholdingSeedData.EnsureAsync(db);
        Assert.Equal("Administrator customized withholding fixture", configured.Name);
        Assert.Equal(accountCount + 2, await db.FinanceAccounts.CountAsync());
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "DEMO_WITHHOLDING_CONFIGURATION").ToArrayAsync());
        Assert.Equal("WHT-PPh23", existing.Code);
    }

    [Fact]
    public async Task Withholding_demo_simulates_incomplete_identities_without_rewriting_source_masters()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var company = await db.Companies.SingleAsync(); company.TaxId = null; seed.Partner.TaxId = "0100000000100";
        await db.SaveChangesAsync();
        var payment = await CreateWithholdingPaymentAsync(db, seed, DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db)), PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync(); var taxes = Withholdings(db); var user = Principal(seed.User);
        var command = new AddPaymentWithholdingCommand(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported demo invoice verified", false, Guid.NewGuid());
        Assert.False((await taxes.AddWithholdingAsync(command, user)).Succeeded);
        Ok(await taxes.AddWithholdingAsync(command with { UseDemoCertificate = true, RequestId = Guid.NewGuid() }, user));
        var record = await db.PaymentWithholdings.SingleAsync();
        Assert.True(record.UseDemoCertificate); Assert.Equal("0000000000000000", record.IssuerTaxId); Assert.Equal("0000000000000000", record.RecipientTaxId);
        Assert.Null((await db.Companies.AsNoTracking().SingleAsync()).TaxId);
        Assert.Equal("0100000000100", (await db.BusinessPartners.AsNoTracking().SingleAsync()).TaxId);
    }

    [Fact]
    public async Task Withholding_reader_always_requires_source_identity_permissions_even_without_field_definitions()
    {
        await using var db = CreateDatabase();
        var (seed, _, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var payment = await CreateWithholdingPaymentAsync(db, seed, DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db)), PaymentDirections.Inbound);
        var service = new PaymentWithholdingService(db, new DenyWithholdingIdentity(), new MasterCodeService(db), new AuditService(db));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetPaymentAsync(payment.Id, Principal(seed.User)));
    }

    private sealed class DenyWithholdingIdentity : SOPDB.Security.IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(System.Security.Claims.ClaimsPrincipal user, string resource, string action) =>
            Task.FromResult(resource != SOPDB.Security.PermissionResources.Company);
    }

    [Fact]
    public async Task Withholding_parent_tax_source_is_locked_until_its_draft_assessment_is_cancelled()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var payment = await CreateWithholdingPaymentAsync(db, seed, DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db)), PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync(); var user = Principal(seed.User); var taxes = Withholdings(db);
        Ok(await taxes.AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported source verified against invoice", true, Guid.NewGuid()), user));
        payment.TransactionDate = payment.ValueDate = new(2026, 8, 6);
        var blocked = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("Cancel Draft withholding", blocked.Message);
        await db.Entry(payment).ReloadAsync();
        var record = await db.PaymentWithholdings.SingleAsync();
        Ok(await taxes.CancelWithholdingAsync(new(record.Id, payment.Version, "Revise source payment transaction date"), user));
        payment.TransactionDate = payment.ValueDate = new(2026, 8, 6); await db.SaveChangesAsync();
        Assert.Equal(new DateOnly(2026, 8, 6), payment.TransactionDate); Assert.Equal(0, payment.WithholdingAmount);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Withholding_two_accounts_cannot_consume_the_same_invoice_tax_basis_twice()
    {
        await using var schema = SspRelationalTestDatabase.TryCreate()!;
        var (seed, code, _) = await SeedWithholdingAsync(schema, PaymentDirections.Inbound);
        var second = new ApplicationUser { UserName = "withholding-second", NormalizedUserName = "WITHHOLDING-SECOND", Email = "withholding-second@example.test",
            NormalizedEmail = "WITHHOLDING-SECOND@EXAMPLE.TEST", EmailCanonical = "withholding-second@example.test", FullName = "Second finance account", Status = UserStatuses.Active };
        var role = new ApplicationRole { Code = "WHT-FINANCE", Name = "Withholding finance" };
        seed.User.IsBuiltinAdmin = false; schema.AddRange(second, role);
        foreach (var actor in new[] { seed.User, second })
        {
            schema.UserRoles.Add(new() { UserId = actor.Id, RoleId = role.Id });
            foreach (var dimension in new[] { "BRANCH", "OWNERSHIP" }) schema.UserRoleScopePolicies.Add(new() { UserId = actor.Id, RoleId = role.Id, DimensionType = dimension, ScopeMode = "ALL" });
        }
        foreach (var resource in new[] { "PAYMENT", "BRANCH" }) foreach (var action in new[] { "VIEW", "CREATE", "EDIT" })
            schema.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = action, IsAllowed = true });
        schema.RolePermissions.Add(new() { RoleId = role.Id, Resource = "BUSINESS_PARTNER", Action = "VIEW", IsAllowed = true });
        await schema.SaveChangesAsync();
        var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(schema, Service(schema));
        var firstPayment = await CreateWithholdingPaymentAsync(schema, seed, payments, PaymentDirections.Inbound);
        var secondPayment = await CreateWithholdingPaymentAsync(schema, seed with { User = second }, payments, PaymentDirections.Inbound);
        var firstLine = await schema.PaymentAllocations.SingleAsync(x => x.PaymentId == firstPayment.Id);
        var secondLine = await schema.PaymentAllocations.SingleAsync(x => x.PaymentId == secondPayment.Id);
        var firstRequest = new AddPaymentWithholdingCommand(firstLine.Id, firstPayment.Version, code.Id, new(2026, 7, 15), 100,
            "Full invoice income recognition at first partial payment", true, Guid.NewGuid());
        var secondRequest = firstRequest with { PaymentAllocationId = secondLine.Id, PaymentVersion = secondPayment.Version, RequestId = Guid.NewGuid() };
        await using var one = SspRelationalTestDatabase.OpenExisting(schema);
        await using var two = SspRelationalTestDatabase.OpenExisting(schema);
        var results = await Task.WhenAll(Withholdings(one).AddWithholdingAsync(firstRequest, Principal(seed.User)),
            Withholdings(two).AddWithholdingAsync(secondRequest, Principal(second)));
        Assert.Single(results, x => x.Succeeded); var loser = Assert.Single(results, x => !x.Succeeded);
        Assert.Contains("remaining source consideration", string.Join(" ", loser.Errors ?? []));
        schema.ChangeTracker.Clear();
        var assessment = Assert.Single(await schema.PaymentWithholdings.IgnoreQueryFilters().ToArrayAsync());
        Assert.Equal(100, assessment.ConsiderationAmount); Assert.Equal(2, assessment.Amount);
        Assert.Equal(2, await schema.Payments.IgnoreQueryFilters().SumAsync(x => x.WithholdingAmount));
        Assert.Empty(await schema.OpenItemSettlementEvents.IgnoreQueryFilters().ToArrayAsync()); Assert.Empty(await schema.JournalEntries.IgnoreQueryFilters().ToArrayAsync());
        var winner = results[0].Succeeded ? seed.User : second;
        Assert.Equal(winner.Id, assessment.CreatedBy);
        Assert.Single(await schema.AuditLogs.Where(x => x.Action == "ADD_WITHHOLDING" && x.ActorUserId == winner.Id).ToArrayAsync());
    }

    [Fact]
    public async Task Withholding_certificate_cancellation_cannot_predate_the_recorded_certificate()
    {
        await using var db = CreateDatabase();
        var (seed, code, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var payments = DomainIntegrationEventAssertions.Atomic<IPaymentService>(db, Service(db));
        var payment = await CreateWithholdingPaymentAsync(db, seed, payments, PaymentDirections.Inbound);
        var allocation = await db.PaymentAllocations.SingleAsync(); var taxes = Withholdings(db); var user = Principal(seed.User);
        Ok(await taxes.AddWithholdingAsync(new(allocation.Id, payment.Version, code.Id, new(2026, 7, 15), 50, "Imported invoice source verified", false, Guid.NewGuid()), user));
        var record = await db.PaymentWithholdings.SingleAsync();
        Ok(await taxes.RecordWithholdingCertificateAsync(new(record.Id, record.Version, "BUPOT-LATE-001", new(2026, 8, 20), null, Guid.NewGuid()), user));
        Ok(await payments.SubmitAsync(payment.Id, payment.Version, user)); Ok(await payments.ApproveAsync(payment.Id, payment.Version, user));
        Ok(await payments.PostAsync(payment.Id, payment.Version, user));
        Ok(await payments.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 10), "Correct payment accounting before certificate receipt"), user));
        Assert.False((await taxes.ConfirmWithholdingCancellationAsync(new(record.Id, record.Version, "CANCEL-001", new(2026, 8, 10), "External certificate cancellation evidence", Guid.NewGuid()), user)).Succeeded);
        Assert.Equal(2, await db.WithholdingCertificateEvents.CountAsync());
        Ok(await taxes.ConfirmWithholdingCancellationAsync(new(record.Id, record.Version, "CANCEL-001", new(2026, 8, 20), "External certificate cancellation evidence", Guid.NewGuid()), user));
        Assert.Equal(3, await db.WithholdingCertificateEvents.CountAsync());
    }

    [Fact]
    public async Task Withholding_demo_approval_routes_tax_evidence_to_admin_and_preserves_ordinary_and_running_workflows()
    {
        await using var db = CreateDatabase();
        var (seed, _, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var salesApprover = new ApplicationUser { UserName = "demo.user01", NormalizedUserName = "DEMO.USER01", Email = "demo.user01@example.co.id",
            NormalizedEmail = "DEMO.USER01@EXAMPLE.CO.ID", EmailCanonical = "demo.user01@example.co.id", FullName = "Sales Approver", Status = UserStatuses.Active };
        db.Users.Add(salesApprover);
        var definition = new SOPMODEL.Entities.Workflow.WorkflowDefinition { Code = "WF-DEMO-PAYMENT", Resource = "PAYMENT", EventCode = "SUBMIT", Name = "Payment approval", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var original = new SOPMODEL.Entities.Workflow.WorkflowVersion { WorkflowDefinitionId = definition.Id, VersionNumber = 1, Status = "Published", CreatedBy = seed.User.Id,
            TestedAt = DateTime.UtcNow, TestedBy = seed.User.Id, PublishedAt = DateTime.UtcNow, PublishedBy = seed.User.Id };
        var step = new SOPMODEL.Entities.Workflow.WorkflowStep { WorkflowVersionId = original.Id, Sequence = 1, Code = "APPROVAL", Name = "Manager approval",
            ApproverType = "User", ApproverReference = salesApprover.Id.ToString(), DecisionMethod = "AnyOne", DueMinutes = 1440 };
        var running = new SOPMODEL.Entities.Workflow.WorkflowInstance { WorkflowVersionId = original.Id, Resource = "PAYMENT", EntityId = Guid.NewGuid(),
            EventCode = "SUBMIT", CurrentStepId = step.Id, StartIdempotencyKey = "test-original-running", StartedBy = seed.User.Id };
        db.AddRange(definition, original, step, running); await db.SaveChangesAsync();
        await SOPDB.Seeding.DemoWithholdingSeedData.EnsureApprovalAsync(db);
        Assert.Equal("Retired", original.Status); Assert.Equal(original.Id, running.WorkflowVersionId); Assert.Equal("Running", running.Status);
        var published = await db.WorkflowVersions.Where(x => x.Status == "Published").ToArrayAsync(); Assert.Equal(2, published.Length);
        var ordinary = Assert.Single(published, x => SOPDB.Workflow.SafeConditionEvaluator.Evaluate(x.MatchConditionJson, "{\"withholdingAmount\":0}").IsMatch);
        var tax = Assert.Single(published, x => SOPDB.Workflow.SafeConditionEvaluator.Evaluate(x.MatchConditionJson, "{\"withholdingAmount\":2}").IsMatch);
        Assert.NotEqual(ordinary.Id, tax.Id);
        Assert.Equal(salesApprover.Id.ToString(), (await db.WorkflowSteps.SingleAsync(x => x.WorkflowVersionId == ordinary.Id)).ApproverReference);
        Assert.Equal(seed.User.Id.ToString(), (await db.WorkflowSteps.SingleAsync(x => x.WorkflowVersionId == tax.Id)).ApproverReference);
        await SOPDB.Seeding.DemoWithholdingSeedData.EnsureApprovalAsync(db);
        Assert.Equal(3, await db.WorkflowVersions.CountAsync()); Assert.Single(await db.AuditLogs.Where(x => x.Action == "DEMO_WITHHOLDING_APPROVAL").ToArrayAsync());
    }

    [Fact]
    public async Task Withholding_exports_require_payment_export_and_fingerprint_includes_tax_identity_and_exportability()
    {
        await using var db = CreateDatabase(); var (seed, _, _) = await SeedWithholdingAsync(db, PaymentDirections.Inbound);
        var user = Principal(seed.User);
        var report = new SOPDB.Reporting.FinancialReports(db, new DenyWithholdingExport());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => report.RunAsync(new("withholding", new(2026, 7, 1), new(2026, 8, 31)), user, export: true));
        var standard = await SOPDB.Reporting.ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, "FinancialLedger");
        var taxBefore = await SOPDB.Reporting.ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, "FinancialWithholding");
        db.FieldDefinitions.Add(new FieldDefinition { Resource = "TAX_CODE", FieldKey = "ratePercentage", Name = "Rate", IsExportable = false });
        await db.SaveChangesAsync();
        var taxAfter = await SOPDB.Reporting.ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, "FinancialWithholding");
        Assert.NotEqual(taxBefore, taxAfter);
        Assert.Equal(standard, await SOPDB.Reporting.ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, "FinancialLedger"));
    }

    private sealed class DenyWithholdingExport : SOPDB.Security.IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(System.Security.Claims.ClaimsPrincipal user, string resource, string action) =>
            Task.FromResult(resource != "PAYMENT" || action != "EXPORT");
    }

    private static IPaymentWithholdingService Withholdings(ApplicationDbContext db) => DomainIntegrationEventAssertions.Atomic<IPaymentWithholdingService>(db,
        new PaymentWithholdingService(db, new AllowAllPermissionChecker(), new MasterCodeService(db), new AuditService(db)));

    private static void Ok(PaymentResult result) => Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));

    private static async Task<Payment> CreateWithholdingPaymentAsync(ApplicationDbContext db, SeedState seed, IPaymentService payments, string direction)
    {
        var user = Principal(seed.User);
        var created = await payments.CreateAsync(new(direction, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id,
            null, new(2026, 8, 5), new(2026, 8, 5), 50, 1, null, "Partial payment with withholding", "wht-test-" + Guid.NewGuid().ToString("N")), user);
        Ok(created);
        Ok(await payments.AddAllocationAsync(new(created.Id!.Value, seed.OpenItem.Id, 50, 0, 0, 0, 1, null), user));
        return await db.Payments.SingleAsync(x => x.Id == created.Id);
    }

    private static async Task<(SeedState Seed, TaxCode Code, FinanceAccount Account)> SeedWithholdingAsync(ApplicationDbContext db, string direction)
    {
        var seed = await SeedReversalAsync(db);
        seed.User.IsBuiltinAdmin = true; seed.Partner.TaxId = "020000000000000"; seed.Partner.PartnerType = "Both";
        if (direction == PaymentDirections.Outbound) { seed.OpenItem.ItemType = OpenItemTypes.Payable; seed.OpenItem.SourceType = "SupplierInvoice"; }
        var assetType = seed.CashAccount.AccountTypeId;
        var liability = new FinanceAccountType { Code = "LIAB-WHT", Name = "Liability", SystemType = "Liability", NormalBalance = "Credit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.FinanceAccountTypes.Add(liability);
        var taxSubtype = new FinanceAccountSubtype { Code = "WHT-TAX", Name = "Withholding tax", AccountTypeId = direction == PaymentDirections.Inbound ? assetType : liability.Id,
            SystemBehaviorKey = "WITHHOLDING_TEST", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var account = new FinanceAccount { Code = "ACC-WHT", AccountNumber = "2301", Name = "Withholding tax", AccountTypeId = taxSubtype.AccountTypeId,
            AccountSubtypeId = taxSubtype.Id, NormalBalance = direction == PaymentDirections.Inbound ? "Debit" : "Credit", IsPostable = true, Status = "Active",
            CurrencyId = seed.Currency.Id, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(taxSubtype, account);
        var code = new TaxCode { Code = "WHT-PPh23", Name = "PPh 23 demo service", GovernmentCode = "24-104-24", TaxType = "PPh", AppliesTo = "Both", IsWithholding = true,
            RoundingLevel = "Document", ReceivableAccountId = direction == PaymentDirections.Inbound ? account.Id : null,
            PayableAccountId = direction == PaymentDirections.Outbound ? account.Id : null, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.TaxCodes.Add(code);
        db.TaxRateVersions.AddRange(new TaxRateVersion { TaxCodeId = code.Id, VersionNo = 1, RatePercentage = 2, ValidFrom = new(2026, 1, 1), ValidTo = new(2026, 7, 31),
            Status = TaxRateStatuses.Superseded, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id },
            new TaxRateVersion { TaxCodeId = code.Id, VersionNo = 2, RatePercentage = 3, ValidFrom = new(2026, 8, 1), Status = TaxRateStatuses.Published, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id });
        db.SystemSettings.Add(new SystemSetting { SettingKey = "setup.mode", Value = "Demo" });
        await db.SaveChangesAsync();
        return (seed, code, account);
    }
}
