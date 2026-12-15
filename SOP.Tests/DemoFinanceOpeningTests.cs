using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMIGRATOR;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Demo_finance_opening_corrects_unposted_recognition_and_reconciles_before_after_cash_posting_and_reversal()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await FinanceOpeningFixtureAsync(db); var actor = fixture.Seed.User.Id;
            var before = await new FinanceControlReconciliationService(db, new PermissionChecker(db)).ReadAsync(new(2026, 7, 31), Principal(fixture.Seed.User));
            Assert.False(before.Reconciled);
            // Maintenance uses its own unscoped migrator context.
            await using var maintenance = SspRelationalTestDatabase.OpenExisting(db);
            var preview = await DemoFinanceOpeningMaintenance.PreviewAsync(maintenance, actor, fixture.Company, fixture.Equity, new(2026, 8, 31));
            Assert.Equal(2, preview.Openings.Length); Assert.Single(preview.Corrections); Assert.All(preview.Predicted, x => Assert.True(x.Reconciled));
            var result = await DemoFinanceOpeningMaintenance.ApplyAsync(maintenance, actor, fixture.Company, fixture.Equity, new(2026, 8, 31), preview.Hash, "Reconcile imported demo AR AP evidence", true);
            Assert.True(result.Changed); Assert.Equal(2, result.JournalIds.Length);
            Assert.False((await DemoFinanceOpeningMaintenance.ApplyAsync(maintenance, actor, fixture.Company, fixture.Equity, new(2026, 8, 31), preview.Hash, "Idempotent opening import retry", true)).Changed);
            Assert.False((await DemoFinanceOpeningMaintenance.PreviewAsync(maintenance, actor, fixture.Company, fixture.Equity, new(2026, 8, 31))).HasChanges);
            db.ChangeTracker.Clear();
            Assert.Equal(0, (await db.OpenItems.SingleAsync(x => x.Id == fixture.Seed.OpenItem.Id)).SettledAmount);
            Assert.Equal(2, await db.OpenItemSettlementEvents.CountAsync()); Assert.Equal(0, await db.OpenItemSettlementEvents.SumAsync(x => x.Amount));
            var payment = await db.Payments.SingleAsync(); Assert.Equal(PaymentStatuses.Approved, payment.Status); Assert.Null(payment.PostedAt);
            var instrument = await db.PaymentInstruments.SingleAsync(); Assert.Equal(PaymentInstrumentStatuses.Received, instrument.Status);
            var service = Service(db); var user = Principal(fixture.Seed.User);
            Assert.False((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
            Assert.True((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, PaymentInstrumentStatuses.Deposited, new(2026, 7, 29), "Deposit corrected demo receipt", user)).Succeeded);
            Assert.True((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, PaymentInstrumentStatuses.Cleared, new(2026, 7, 29), "Clear corrected demo receipt", user)).Succeeded);
            Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
            Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
            Assert.Equal(60, (await db.OpenItems.SingleAsync(x => x.Id == fixture.Seed.OpenItem.Id)).SettledAmount);
            Assert.Equal(3, await db.OpenItemSettlementEvents.CountAsync()); Assert.Equal(3, await db.JournalEntries.CountAsync());
            var report = new FinanceControlReconciliationService(db, new PermissionChecker(db));
            var july = await report.ReadAsync(new(2026, 7, 31), user); Assert.True(july.Reconciled);
            Assert.Equal(40, july.Rows.Single(x => x.Balance.Side == "AR").Balance.SubledgerAmount);
            Assert.Equal(80, july.Rows.Single(x => x.Balance.Side == "AP").Balance.SubledgerAmount);
            Assert.True((await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Reverse normally posted imported receipt"), user)).Succeeded);
            Assert.True((await report.ReadAsync(new(2026, 8, 31), user)).Reconciled);
            Assert.Equal(100, (await report.ReadAsync(new(2026, 8, 31), user)).Rows.Single(x => x.Balance.Side == "AR").Balance.SubledgerAmount);
            Assert.Equal(40, (await report.ReadAsync(new(2026, 7, 31), user)).Rows.Single(x => x.Balance.Side == "AR").Balance.SubledgerAmount);
            Assert.Equal(0, await db.JournalEntryLines.SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
            Assert.Single(await db.AuditLogs.Where(x => x.Action == DemoFinanceOpeningMaintenance.RecognitionAction).ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Corrected_approved_receipt_still_reserves_its_gross_allocation_and_can_be_cancelled_without_changing_prior_period_balances()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await FinanceOpeningFixtureAsync(db); var actor = fixture.Seed.User.Id;
            var preview = await DemoFinanceOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31));
            await DemoFinanceOpeningMaintenance.ApplyAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31), preview.Hash, "Correct the imported demo recognition", true);
            db.ChangeTracker.Clear(); var payment = await db.Payments.SingleAsync(); var user = Principal(fixture.Seed.User); var service = Service(db);
            var draft = await service.CreateAsync(new(PaymentDirections.Inbound, fixture.Seed.Branch.Id, fixture.Seed.Partner.Id, fixture.Seed.Currency.Id,
                fixture.Seed.Method.Id, fixture.Seed.CashAccount.Id, null, new(2026, 7, 30), new(2026, 7, 30), 50, 1, null, null, null), user);
            Assert.True(draft.Succeeded);
            var page = new SOP.Pages.Payments.AddAllocationModel(db, service, new AllowAllPermissionChecker())
            { PaymentId = draft.Id!.Value, PageContext = new() { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = user } } };
            Assert.IsType<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>(await page.OnGetAsync());
            Assert.Equal(40, page.OpenItems.Single(x => x.Id == fixture.Seed.OpenItem.Id).Remaining);
            Assert.False((await service.AddAllocationAsync(new(draft.Id.Value, fixture.Seed.OpenItem.Id, 41, 0, 0, 0, 1, null), user)).Succeeded);
            Assert.True((await service.AddAllocationAsync(new(draft.Id.Value, fixture.Seed.OpenItem.Id, 40, 0, 0, 0, 1, null), user)).Succeeded);
            Assert.True((await service.CancelAsync(payment.Id, payment.Version, user)).Succeeded);
            Assert.Equal(0, (await db.OpenItems.SingleAsync(x => x.Id == fixture.Seed.OpenItem.Id)).SettledAmount);
            Assert.Equal(2, await db.OpenItemSettlementEvents.CountAsync()); Assert.Equal(2, await db.JournalEntries.CountAsync());
            Assert.True((await new FinanceControlReconciliationService(db, new PermissionChecker(db)).ReadAsync(new(2026, 7, 31), user)).Reconciled);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Finance_opening_rejects_stale_closed_and_unexplained_sources_and_rolls_back_a_late_audit_failure()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await FinanceOpeningFixtureAsync(db); var actor = fixture.Seed.User.Id;
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => DemoFinanceOpeningMaintenance.PreviewAsync(db, Guid.NewGuid(), fixture.Company, fixture.Equity, new(2026, 8, 31)));
            var plan = await DemoFinanceOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31));
            fixture.Seed.OpenItem.Note = "Changed after preview"; await db.SaveChangesAsync();
            var stale = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoFinanceOpeningMaintenance.ApplyAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31), plan.Hash, "Reject stale opening preview", true));
            Assert.Contains("VERSION_CONFLICT", stale.Message);
            plan = await DemoFinanceOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31));
            await using (var failing = SspRelationalTestDatabase.OpenExisting(db, new FailFinanceOpeningAuditInterceptor()))
                await Assert.ThrowsAsync<InvalidOperationException>(() => DemoFinanceOpeningMaintenance.ApplyAsync(failing, actor, fixture.Company, fixture.Equity, new(2026, 8, 31), plan.Hash, "Prove late failure rolls back opening", true));
            db.ChangeTracker.Clear(); Assert.Empty(await db.JournalEntries.ToListAsync()); Assert.Single(await db.OpenItemSettlementEvents.ToListAsync());
            Assert.Equal(60, (await db.OpenItems.SingleAsync(x => x.Id == fixture.Seed.OpenItem.Id)).SettledAmount);
            Assert.Empty(await db.AuditLogs.Where(x => x.Action == DemoFinanceOpeningMaintenance.RecognitionAction).ToListAsync());
            var period = await db.FiscalPeriods.SingleAsync(x => x.PeriodNo == 7); period.Status = FiscalPeriodStatuses.HardClosed; await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => DemoFinanceOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31)));
            period.Status = FiscalPeriodStatuses.Open;
            db.OpenItems.Add(new() { Number = "UNEXPLAINED-OPENING", ItemType = OpenItemTypes.Receivable, SourceType = "SalesInvoice", SourceNumber = "UNKNOWN-UNSUPPORTED",
                BranchId = fixture.Seed.Branch.Id, BusinessPartnerId = fixture.Seed.Partner.Id, CurrencyId = fixture.Seed.Currency.Id,
                DocumentDate = new(2026, 7, 2), DueDate = new(2026, 7, 31), OriginalAmount = 1 });
            await db.SaveChangesAsync();
            var unexplained = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoFinanceOpeningMaintenance.PreviewAsync(db, actor, fixture.Company, fixture.Equity, new(2026, 8, 31)));
            Assert.Contains("recognized imported opening reference", unexplained.Message);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Corrected_approved_receipt_cannot_be_overallocated_by_two_concurrent_payments()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var fixture = await FinanceOpeningFixtureAsync(db);
            var preview = await DemoFinanceOpeningMaintenance.PreviewAsync(db, fixture.Seed.User.Id, fixture.Company, fixture.Equity, new(2026, 8, 31));
            await DemoFinanceOpeningMaintenance.ApplyAsync(db, fixture.Seed.User.Id, fixture.Company, fixture.Equity, new(2026, 8, 31), preview.Hash, "Prepare concurrent reservation proof", true);
            var user = Principal(fixture.Seed.User); var service = Service(db);
            var first = await service.CreateAsync(new(PaymentDirections.Inbound, fixture.Seed.Branch.Id, fixture.Seed.Partner.Id, fixture.Seed.Currency.Id,
                fixture.Seed.Method.Id, fixture.Seed.CashAccount.Id, null, new(2026, 7, 30), new(2026, 7, 30), 40, 1, null, null, null), user);
            var second = await service.CreateAsync(new(PaymentDirections.Inbound, fixture.Seed.Branch.Id, fixture.Seed.Partner.Id, fixture.Seed.Currency.Id,
                fixture.Seed.Method.Id, fixture.Seed.CashAccount.Id, null, new(2026, 7, 30), new(2026, 7, 30), 40, 1, null, null, null), user);
            Assert.True(first.Succeeded); Assert.True(second.Succeeded);
            await using var left = SspRelationalTestDatabase.OpenExisting(db); await using var right = SspRelationalTestDatabase.OpenExisting(db);
            // Use the same serializable adapter registered for UI/API/socket commands.
            var leftService = DomainIntegrationEventAssertions.Atomic<IPaymentService>(left, Service(left));
            var rightService = DomainIntegrationEventAssertions.Atomic<IPaymentService>(right, Service(right));
            var results = await Task.WhenAll(leftService.AddAllocationAsync(new(first.Id!.Value, fixture.Seed.OpenItem.Id, 40, 0, 0, 0, 1, null), user),
                rightService.AddAllocationAsync(new(second.Id!.Value, fixture.Seed.OpenItem.Id, 40, 0, 0, 0, 1, null), user));
            Assert.Single(results.Where(x => x.Succeeded));
            db.ChangeTracker.Clear();
            Assert.Equal(100, await db.PaymentAllocations.Where(x => x.OpenItemId == fixture.Seed.OpenItem.Id).SumAsync(x => x.Amount));
            Assert.Equal(0, (await db.OpenItems.SingleAsync(x => x.Id == fixture.Seed.OpenItem.Id)).SettledAmount);
            Assert.True((await new FinanceControlReconciliationService(db, new PermissionChecker(db)).ReadAsync(new(2026, 7, 31), user)).Reconciled);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class FailFinanceOpeningAuditInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "IMPORT_DEMO_FINANCE_OPENING"))
                throw new InvalidOperationException("Injected late finance opening audit failure");
            return ValueTask.FromResult(result);
        }
    }

    private static async Task<(SeedState Seed, Guid Company, Guid Equity)> FinanceOpeningFixtureAsync(ApplicationDbContext db)
    {
        var (seed, _, _, company) = await LegacyReceiptAsync(db);
        var history = await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company);
        await DemoPaymentHistoryMaintenance.ApplyAsync(db, seed.User.Id, company, history.Hash, "Import original legacy receipt evidence", true);
        var equityType = new FinanceAccountType { Code = "EQ", Name = "Equity", SystemType = "Equity", NormalBalance = "Credit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var liability = new FinanceAccountType { Code = "LI", Name = "Liabilities", SystemType = "Liability", NormalBalance = "Credit", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var equitySubtype = new FinanceAccountSubtype { Code = "OPEN-EQ", Name = "Imported opening", AccountTypeId = equityType.Id, SystemBehaviorKey = "OPENING_EQUITY", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var liabilitySubtype = new FinanceAccountSubtype { Code = "TRADE-AP", Name = "Trade payable", AccountTypeId = liability.Id, SystemBehaviorKey = "ACCOUNTS_PAYABLE", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var equity = new FinanceAccount { Code = "OPEN-EQ", AccountNumber = "3100", Name = "Opening equity", AccountTypeId = equityType.Id, AccountSubtypeId = equitySubtype.Id,
            NormalBalance = "Credit", IsPostable = true, Status = "Active", CurrencyId = seed.Currency.Id, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        var payable = new FinanceAccount { Code = "OPEN-AP", AccountNumber = "2100", Name = "AP control", AccountTypeId = liability.Id, AccountSubtypeId = liabilitySubtype.Id,
            NormalBalance = "Credit", IsPostable = true, IsControlAccount = true, AllowManualJournal = false, Status = "Active", CurrencyId = seed.Currency.Id, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(equityType, liability, equitySubtype, liabilitySubtype, equity, payable);
        (await db.OperationalAccountMappings.SingleAsync(x => x.Role == "AP")).FinanceAccountId = payable.Id;
        db.OpenItems.Add(new() { Number = "OI-AP-OPEN", ItemType = OpenItemTypes.Payable, SourceType = "SupplierInvoice", SourceNumber = "BILL-DEMO-0004",
            BranchId = seed.Branch.Id, BusinessPartnerId = seed.Partner.Id, CurrencyId = seed.Currency.Id, DocumentDate = new(2026, 7, 2), DueDate = new(2026, 7, 31), OriginalAmount = 80 });
        await db.SaveChangesAsync(); return (seed, company, equity.Id);
    }
}
