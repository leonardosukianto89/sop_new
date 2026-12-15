using System.Reflection;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Theory]
    [InlineData(PaymentDirections.Inbound)]
    [InlineData(PaymentDirections.Outbound)]
    public async Task Payment_reversal_restores_only_its_settlement_and_exact_original_journal(string direction)
    {
        await using var db = CreateDatabase();
        var seed = await SeedReversalAsync(db);
        seed.OpenItem.ItemType = direction == PaymentDirections.Inbound ? OpenItemTypes.Receivable : OpenItemTypes.Payable;
        seed.Partner.PartnerType = direction == PaymentDirections.Inbound ? "Customer" : "Supplier";
        seed.OpenItem.SettledAmount = 10; seed.OpenItem.NonCashSettledAmount = 10; seed.OpenItem.Status = OpenItemStatuses.PartiallySettled;
        await db.SaveChangesAsync();
        var user = Principal(seed.User); var service = Service(db);
        var payment = await PostReversalFixtureAsync(db, seed, direction, 40, 35, 3, 2, 1);
        Assert.Equal(50m, seed.OpenItem.SettledAmount);
        Assert.Equal(35m, payment.AppliedAmount);
        Assert.Equal(5m, payment.UnappliedAmount);
        var original = await db.JournalEntries.SingleAsync();
        var originalLines = await db.JournalEntryLines.AsNoTracking().ToListAsync();
        var advance = await db.OpenItems.SingleAsync(x => x.SourceType == "PaymentAdvance");
        Assert.Equal(5m, advance.OriginalAmount);
        // Later mapping changes must not change the accounts or rates being reversed.
        var mapping = await db.OperationalAccountMappings.SingleAsync(x => x.Role == "AR");
        mapping.FinanceAccountId = seed.CashAccount.Id; mapping.Version++;
        await db.SaveChangesAsync();

        var version = payment.Version;
        var command = new ReversePaymentCommand(payment.Id, version, new(2026, 8, 1), "Wrong bank reference");
        var reversed = await service.ReverseAsync(command, user);
        Assert.True(reversed.Succeeded, string.Join("; ", reversed.Errors ?? []));
        Assert.True((await service.ReverseAsync(command, user)).Succeeded);
        Assert.Equal(PaymentStatuses.Reversed, payment.Status);
        Assert.Equal(version + 1, payment.Version);
        Assert.Equal(new DateOnly(2026, 8, 1), payment.ReversalDate);
        Assert.Equal(seed.User.Id, payment.ReversedBy);
        Assert.Equal(10m, seed.OpenItem.SettledAmount);
        Assert.Equal(10m, seed.OpenItem.NonCashSettledAmount);
        Assert.Equal(90m, seed.OpenItem.OutstandingAmount);
        Assert.Equal(OpenItemStatuses.Cancelled, advance.Status);
        Assert.Equal(JournalEntryStatuses.Reversed, original.Status);
        var correction = await db.JournalEntries.SingleAsync(x => x.Id == payment.ReversalJournalEntryId);
        Assert.Equal(original.Id, correction.ReversalOfJournalEntryId);
        Assert.Equal(correction.Id, original.ReversalJournalEntryId);
        var correctionLines = await db.JournalEntryLines.Where(x => x.JournalEntryId == correction.Id).ToListAsync();
        Assert.Equal(originalLines.Count, correctionLines.Count);
        foreach (var line in originalLines)
        {
            var opposite = Assert.Single(correctionLines.Where(x => x.SourceLineId == line.Id));
            Assert.Equal(line.FinanceAccountId, opposite.FinanceAccountId);
            Assert.Equal(line.BaseDebitAmount, opposite.BaseCreditAmount);
            Assert.Equal(line.BaseCreditAmount, opposite.BaseDebitAmount);
            Assert.Equal(line.ExchangeRateSnapshot, opposite.ExchangeRateSnapshot);
        }
        Assert.Equal(2, await db.JournalEntries.CountAsync());
        Assert.Equal(40m, await db.OpenItemSettlementEvents.Where(x => x.OpenItemId == seed.OpenItem.Id && x.EffectiveDate <= new DateOnly(2026, 7, 31)).SumAsync(x => x.Amount));
        Assert.Equal(0m, await db.OpenItemSettlementEvents.Where(x => x.OpenItemId == seed.OpenItem.Id).SumAsync(x => x.Amount));
        Assert.Single(await db.AuditLogs.Where(x => x.Resource == PermissionResources.Payment && x.Action == "REVERSE").ToListAsync());
        Assert.Single(await db.AuditLogs.Where(x => x.Resource == PermissionResources.GeneralJournal && x.Action == "REVERSE").ToListAsync());
        Assert.Equal(0m, await db.JournalEntryLines.SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Supplier")]
    public async Task Unused_advance_can_be_reversed_but_a_reserved_refund_blocks_it(string side)
    {
        await using var db = CreateDatabase(); var seed = await SeedReversalAsync(db);
        seed.Partner.PartnerType = side; await db.SaveChangesAsync();
        var service = Service(db); var user = Principal(seed.User);
        var created = await service.CreateAsync(new(PaymentDirections.Advance, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id,
            seed.Method.Id, seed.CashAccount.Id, null, new(2026, 7, 29), new(2026, 7, 29), 40, 1, null, null, null, BalanceSide: side), user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var payment = await db.Payments.SingleAsync(x => x.Id == created.Id);
        Assert.True((await service.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await service.ApproveAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
        var advance = await db.OpenItems.SingleAsync(x => x.SourceId == payment.Id);
        var refund = await service.CreateAsync(new(PaymentDirections.Refund, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id,
            seed.Method.Id, seed.CashAccount.Id, null, new(2026, 7, 30), new(2026, 7, 30), 10, 1, null, null, null, BalanceSide: side), user);
        Assert.True(refund.Succeeded);
        Assert.True((await service.AddAllocationAsync(new(refund.Id!.Value, advance.Id, 10, 0, 0, 0, 1, null), user)).Succeeded);
        var blocked = await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Duplicate advance"), user);
        Assert.False(blocked.Succeeded);
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        Assert.Equal(OpenItemStatuses.Open, advance.Status);
        var refundPayment = await db.Payments.SingleAsync(x => x.Id == refund.Id);
        Assert.True((await service.CancelAsync(refundPayment.Id, refundPayment.Version, user)).Succeeded);
        Assert.True((await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Duplicate advance"), user)).Succeeded);
        Assert.Equal(OpenItemStatuses.Cancelled, advance.Status);
        // A later reversal must not erase the advance from an earlier as-of report.
        seed.User.IsBuiltinAdmin = true;
        foreach (var field in new[] { "openItem.number", "openItem.outstanding" })
            db.FieldDefinitions.Add(new SOPMODEL.Entities.FieldDefinition { Resource = PermissionResources.Payment, FieldKey = field, Name = field });
        await db.SaveChangesAsync();
        var reports = new SOPDB.Reporting.OperationalReports(db, new AllowAllPermissionChecker());
        var before = await reports.RunAsync(new("balances", new(2026, 7, 1), new(2026, 8, 31), new(2026, 7, 31)), user);
        Assert.Equal(40m, Convert.ToDecimal(Assert.Single(before.Rows.Where(x => Equals(x["Number"], payment.Number)))["Outstanding"]));
        var after = await reports.RunAsync(new("balances", new(2026, 7, 1), new(2026, 8, 31), new(2026, 8, 1)), user);
        Assert.DoesNotContain(after.Rows, x => Equals(x["Number"], payment.Number));
    }

    [Theory]
    [InlineData(PaymentDirections.Inbound)]
    [InlineData(PaymentDirections.Outbound)]
    public async Task Cash_allocation_excludes_discount_and_writeoff_while_settlement_includes_them(string direction)
    {
        await using var db = CreateDatabase(); var seed = await SeedReversalAsync(db);
        seed.OpenItem.ItemType = direction == PaymentDirections.Inbound ? OpenItemTypes.Receivable : OpenItemTypes.Payable;
        seed.Partner.PartnerType = direction == PaymentDirections.Inbound ? "Customer" : "Supplier";
        await db.SaveChangesAsync();
        var payment = await PostReversalFixtureAsync(db, seed, direction, amount: 95, allocation: 95, discount: 3, writeoff: 2);
        Assert.Equal(95m, payment.AppliedAmount);
        Assert.Equal(0m, payment.UnappliedAmount);
        Assert.Equal(100m, seed.OpenItem.SettledAmount);
        Assert.Equal(OpenItemStatuses.Settled, seed.OpenItem.Status);
        Assert.Empty(await db.OpenItems.Where(x => x.SourceType == "PaymentAdvance").ToListAsync());
        var reversal = await Service(db).ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Cash settlement correction"), Principal(seed.User));
        Assert.True(reversal.Succeeded, string.Join("; ", reversal.Errors ?? []));
        Assert.Equal(0m, seed.OpenItem.SettledAmount);
        Assert.Equal(OpenItemStatuses.Open, seed.OpenItem.Status);
    }

    [Fact]
    public async Task Payment_reversal_rejects_stale_date_closed_period_and_missing_permission_without_changes()
    {
        await using var db = CreateDatabase(); var seed = await SeedReversalAsync(db);
        var payment = await PostReversalFixtureAsync(db, seed);
        var service = Service(db); var user = Principal(seed.User);
        Assert.False((await service.ReverseAsync(new(payment.Id, payment.Version - 1, new(2026, 8, 1), "Stale"), user)).Succeeded);
        Assert.False((await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 7, 28), "Backdated"), user)).Succeeded);
        Assert.False((await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), " "), user)).Succeeded);
        var denied = new PaymentService(db, new DenyReversalPermissionChecker(), new MasterCodeService(db), new TransactionNumberService(db), new AuditService(db));
        Assert.False((await denied.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Denied"), user)).Succeeded);
        var period = await db.FiscalPeriods.SingleAsync(x => x.PeriodNo == 8);
        db.FiscalPeriodModuleLocks.Add(new FiscalPeriodModuleLock { FiscalPeriodId = period.Id, Module = FiscalModules.Finance, Status = FiscalPeriodStatuses.HardClosed, UpdatedBy = seed.User.Id });
        await db.SaveChangesAsync();
        Assert.False((await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Closed"), user)).Succeeded);
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        Assert.Equal(40m, seed.OpenItem.SettledAmount);
        Assert.Single(await db.JournalEntries.ToListAsync());
        Assert.Single(await db.OpenItemSettlementEvents.ToListAsync());
    }

    [Fact]
    public async Task Operational_payment_journal_cannot_be_reversed_independently_of_payment()
    {
        await using var db = CreateDatabase(); var seed = await SeedReversalAsync(db);
        var payment = await PostReversalFixtureAsync(db, seed);
        var journal = await db.JournalEntries.SingleAsync();
        var journals = new GeneralJournalService(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
        var result = await journals.ReverseAsync(new(journal.Id, journal.Version, new(2026, 8, 1), "Direct GL reversal"), Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        Assert.Equal(40m, seed.OpenItem.SettledAmount);
        payment.ReversalReason = "Cannot edit a posted record";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Payment_reversal_respects_field_access_and_preserves_posted_balances()
    {
        await using var db = CreateDatabase(); var seed = await SeedReversalAsync(db);
        var payment = await PostReversalFixtureAsync(db, seed);
        db.FieldDefinitions.Add(new SOPMODEL.Entities.FieldDefinition { Resource = PermissionResources.Payment, FieldKey = "reversalDate", Name = "Reversal date" });
        await db.SaveChangesAsync();
        var result = await Service(db).ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Denied field"), Principal(seed.User));
        Assert.False(result.Succeeded);
        Assert.Contains("Field Access", string.Join("; ", result.Errors ?? []));
        Assert.Equal(PaymentStatuses.Posted, payment.Status);
        Assert.Equal(40m, seed.OpenItem.SettledAmount);
        Assert.Single(await db.JournalEntries.ToListAsync());
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Payment_reversal_rolls_back_on_audit_failure_and_concurrent_retries_create_one_correction()
    {
        await using var schema = SspRelationalTestDatabase.TryCreate()!;
        var seed = await SeedReversalAsync(schema);
        var payment = await PostReversalFixtureAsync(schema, seed);
        var command = new ReversePaymentCommand(payment.Id, payment.Version, new(2026, 8, 1), "Atomic reversal");
        var user = Principal(seed.User);
        IPaymentService Wrap(ApplicationDbContext context)
        {
            var proxy = DispatchProxy.Create<IPaymentService, AtomicDomainService<IPaymentService>>();
            var adapter = (AtomicDomainService<IPaymentService>)(object)proxy;
            adapter.Database = context; adapter.Target = Service(context); return proxy;
        }
        await using (var failing = SspRelationalTestDatabase.OpenExisting(schema, new FailReversalAuditInterceptor()))
            await Assert.ThrowsAsync<InvalidOperationException>(() => Wrap(failing).ReverseAsync(command, user));
        schema.ChangeTracker.Clear();
        Assert.Equal(PaymentStatuses.Posted, (await schema.Payments.SingleAsync()).Status);
        Assert.Equal(40m, (await schema.OpenItems.SingleAsync()).SettledAmount);
        Assert.Single(await schema.JournalEntries.ToListAsync());
        Assert.Single(await schema.OpenItemSettlementEvents.ToListAsync());
        Assert.Empty(await schema.AuditLogs.Where(x => x.Action == "REVERSE").ToListAsync());
        await using var one = SspRelationalTestDatabase.OpenExisting(schema);
        await using var two = SspRelationalTestDatabase.OpenExisting(schema);
        var results = await Task.WhenAll(Wrap(one).ReverseAsync(command, user), Wrap(two).ReverseAsync(command, user));
        Assert.All(results, result => Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? [])));
        schema.ChangeTracker.Clear();
        Assert.Equal(PaymentStatuses.Reversed, (await schema.Payments.SingleAsync()).Status);
        Assert.Equal(0m, (await schema.OpenItems.SingleAsync()).SettledAmount);
        Assert.Equal(2, await schema.JournalEntries.CountAsync());
        Assert.Equal(2, await schema.OpenItemSettlementEvents.CountAsync());
        Assert.Single(await schema.AuditLogs.Where(x => x.Action == "REVERSE" && x.Resource == PermissionResources.Payment).ToListAsync());
    }

    private sealed class FailReversalAuditInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<SOPMODEL.Entities.AuditLog>().Any(x => x.State == EntityState.Added &&
                x.Entity.Resource == PermissionResources.Payment && x.Entity.Action == "REVERSE"))
                throw new InvalidOperationException("Injected payment audit failure");
            return ValueTask.FromResult(result);
        }
    }

    private static async Task<SeedState> SeedReversalAsync(ApplicationDbContext db)
    {
        var seed = await SeedAsync(db);
        var counterpart = new FinanceAccount { Code = "ACC00002", AccountNumber = "1200", Name = "Receivables", AccountTypeId = seed.CashAccount.AccountTypeId,
            AccountSubtypeId = seed.CashAccount.AccountSubtypeId, NormalBalance = seed.CashAccount.NormalBalance,
            CurrencyId = seed.Currency.Id, IsPostable = true, Status = FinanceAccountStatuses.Active, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.FinanceAccounts.Add(counterpart);
        foreach (var role in new[] { "CASH", "AR", "AP", "ADJUSTMENT", "ADVANCE_RECEIVED", "ADVANCE_PAID" })
            db.OperationalAccountMappings.Add(new OperationalAccountMapping { Role = role, FinanceAccountId = counterpart.Id });
        var year = new FiscalYear { Code = "FY2026", Name = "2026", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Status = FiscalYearStatuses.Open, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.FiscalYears.Add(year);
        foreach (var month in new[] { 7, 8 })
            db.FiscalPeriods.Add(new FiscalPeriod { FiscalYearId = year.Id, PeriodNo = month, Name = $"2026-{month}",
                StartDate = new(2026, month, 1), EndDate = new(2026, month, DateTime.DaysInMonth(2026, month)), Status = FiscalPeriodStatuses.Open, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id });
        await db.SaveChangesAsync();
        return seed;
    }

    private static async Task<Payment> PostReversalFixtureAsync(ApplicationDbContext db, SeedState seed, string direction = PaymentDirections.Inbound,
        decimal amount = 40, decimal allocation = 40, decimal discount = 0, decimal writeoff = 0, decimal fee = 0)
    {
        var user = Principal(seed.User); var service = Service(db);
        var created = await service.CreateAsync(new(direction, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id,
            seed.CashAccount.Id, null, new(2026, 7, 29), new(2026, 7, 29), amount, 1, null, null, null), user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        var payment = await db.Payments.SingleAsync(x => x.Id == created.Id);
        var allocated = await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, allocation, discount, writeoff, 0, 1, null, FeeAmount: fee), user);
        Assert.True(allocated.Succeeded, string.Join("; ", allocated.Errors ?? []));
        db.PaymentInstruments.Add(new PaymentInstrument { PaymentId = payment.Id, InstrumentType = PaymentMethodTypes.Cash,
            InstrumentNumber = "CASH-REFERENCE", Amount = amount, IssueDate = new(2026, 7, 29), DueDate = new(2026, 7, 29), CreatedBy = seed.User.Id });
        await db.SaveChangesAsync();
        Assert.True((await service.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await service.ApproveAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Contains(await db.JournalEntryLines.ToListAsync(), x => x.Description == "CASH" && x.FinanceAccountId == seed.CashAccount.Id);
        return payment;
    }

    private sealed class DenyReversalPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) => Task.FromResult(action != PermissionActions.Reverse);
    }
}
