using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPMIGRATOR;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Imported_history_preserves_balances_and_uncleared_cheques_then_posts_and_reverses_without_double_settlement()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, payment, instrument, company) = await LegacyReceiptAsync(db);
            var preview = await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company);
            Assert.Equal(preview.Hash, (await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company)).Hash);
            Assert.Single(preview.Receipts); Assert.Single(preview.Settlements);
            var result = await DemoPaymentHistoryMaintenance.ApplyAsync(db, seed.User.Id, company, preview.Hash, "Recover documented imported demo receipt", true);
            Assert.True(result.Changed); Assert.Equal(1, result.SettlementEvents);
            db.ChangeTracker.Clear();
            Assert.Equal(60, (await db.OpenItems.SingleAsync()).SettledAmount);
            Assert.Equal(PaymentStatuses.Approved, (await db.Payments.SingleAsync()).Status);
            Assert.Equal(PaymentInstrumentStatuses.Received, (await db.PaymentInstruments.SingleAsync()).Status);
            Assert.Empty(await db.JournalEntries.ToListAsync());
            Assert.Equal(0, await db.OpenItemSettlementEvents.Where(x => x.EffectiveDate < new DateOnly(2026, 7, 29)).SumAsync(x => x.Amount));
            Assert.Equal(60, await db.OpenItemSettlementEvents.Where(x => x.EffectiveDate <= new DateOnly(2026, 7, 29)).SumAsync(x => x.Amount));
            Assert.False((await DemoPaymentHistoryMaintenance.ApplyAsync(db, seed.User.Id, company, preview.Hash, "Retry the same recorded recovery", true)).Changed);
            Assert.False((await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company)).HasChanges);
            var user = Principal(seed.User); var service = Service(db); payment = await db.Payments.SingleAsync();
            var uncleared = await service.PostAsync(payment.Id, payment.Version, user);
            Assert.False(uncleared.Succeeded); Assert.Contains("giro", string.Join("; ", uncleared.Errors ?? []));
            Assert.True((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, PaymentInstrumentStatuses.Deposited, new(2026, 7, 29), "Deposit demo cheque", user)).Succeeded);
            Assert.True((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, PaymentInstrumentStatuses.Cleared, new(2026, 7, 29), "Clear demo cheque", user)).Succeeded);
            Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
            Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
            Assert.Equal(60, (await db.OpenItems.SingleAsync()).SettledAmount);
            Assert.Single(await db.OpenItemSettlementEvents.ToListAsync()); Assert.Single(await db.JournalEntries.ToListAsync());
            Assert.Equal(60, (await db.JournalEntries.SingleAsync()).TotalDebit);
            Assert.True((await service.ReverseAsync(new(payment.Id, payment.Version, new(2026, 8, 1), "Reverse recovered demo receipt"), user)).Succeeded);
            Assert.Equal(0, (await db.OpenItems.SingleAsync()).SettledAmount);
            Assert.Equal(60, await db.OpenItemSettlementEvents.Where(x => x.EffectiveDate <= new DateOnly(2026, 7, 31)).SumAsync(x => x.Amount));
            Assert.Equal(0, await db.OpenItemSettlementEvents.SumAsync(x => x.Amount));
            Assert.Equal(2, await db.JournalEntries.CountAsync());
            Assert.Equal(0, await db.JournalEntryLines.SumAsync(x => x.BaseDebitAmount - x.BaseCreditAmount));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Imported_history_rejects_nonadministrator_stale_and_ambiguous_sources_and_rolls_back_late_audit_failure()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, payment, _, company) = await LegacyReceiptAsync(db);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => DemoPaymentHistoryMaintenance.PreviewAsync(db, Guid.NewGuid(), company));
            var preview = await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company);
            seed.OpenItem.Note = "Changed after preview"; await db.SaveChangesAsync();
            var stale = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoPaymentHistoryMaintenance.ApplyAsync(db, seed.User.Id, company, preview.Hash, "Reject stale recovery request", true));
            Assert.Contains("VERSION_CONFLICT", stale.Message);
            preview = await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company);
            await using (var failing = SspRelationalTestDatabase.OpenExisting(db, new FailHistoryCompletionInterceptor()))
                await Assert.ThrowsAsync<InvalidOperationException>(() => DemoPaymentHistoryMaintenance.ApplyAsync(failing, seed.User.Id, company, preview.Hash, "Prove rollback after staged history", true));
            db.ChangeTracker.Clear();
            Assert.Empty(await db.OpenItemSettlementEvents.ToListAsync()); Assert.Empty(await db.IdempotencyKeys.ToListAsync());
            Assert.Empty(await db.AuditLogs.Where(x => x.Action == "IMPORT_PAYMENT_SETTLEMENT").ToListAsync());
            Assert.Equal(PaymentStatuses.Approved, (await db.Payments.SingleAsync()).Status);
            db.OpenItemSettlementEvents.Add(new() { OpenItemId = seed.OpenItem.Id, SourceType = "Payment", SourceId = payment.Id,
                SourceNumber = payment.Number, EffectiveDate = payment.TransactionDate, Amount = 20, CreatedBy = seed.User.Id });
            await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company));
            var post = await Service(db).PostAsync(payment.Id, payment.Version, Principal(seed.User));
            Assert.False(post.Succeeded); Assert.Contains("existing settlement", string.Join("; ", post.Errors ?? []));
            db.AuditLogs.Add(new() { Action = "IMPORT_PAYMENT_SETTLEMENT", Resource = "PAYMENT", EntityId = payment.Id.ToString(), ActorUserId = seed.User.Id });
            await db.SaveChangesAsync();
            var incomplete = await Service(db).PostAsync(payment.Id, payment.Version, Principal(seed.User));
            Assert.False(incomplete.Succeeded); Assert.Contains("existing settlement", string.Join("; ", incomplete.Errors ?? []));
            Assert.Single(await db.OpenItemSettlementEvents.ToListAsync()); Assert.Empty(await db.JournalEntries.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Concurrent_import_retries_create_one_history_batch_and_one_completed_operation()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed, _, _, company) = await LegacyReceiptAsync(db);
            var preview = await DemoPaymentHistoryMaintenance.PreviewAsync(db, seed.User.Id, company);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<bool> Import()
            {
                await using var context = SspRelationalTestDatabase.OpenExisting(db);
                await gate.Task;
                try { return (await DemoPaymentHistoryMaintenance.ApplyAsync(context, seed.User.Id, company, preview.Hash, "Concurrent administrator history import", true)).Changed; }
                catch (Exception error) when (error.GetBaseException() is Npgsql.PostgresException { SqlState: "40001" or "40P01" } or
                    MySqlConnector.MySqlException { Number: 1213 or 1205 }) { return false; }
            }
            var first = Import(); var second = Import(); gate.SetResult(true);
            Assert.Equal(1, (await Task.WhenAll(first, second)).Count(x => x));
            db.ChangeTracker.Clear();
            Assert.Single(await db.OpenItemSettlementEvents.ToListAsync()); Assert.Single(await db.IdempotencyKeys.ToListAsync());
            Assert.Single(await db.AuditLogs.Where(x => x.Action == "RECOVER_DEMO_PAYMENT_HISTORY").ToListAsync());
            Assert.Equal(60, (await db.OpenItems.SingleAsync()).SettledAmount); Assert.Empty(await db.JournalEntries.ToListAsync());
            Assert.False((await DemoPaymentHistoryMaintenance.ApplyAsync(db, seed.User.Id, company, preview.Hash, "Retry after concurrent operation", true)).Changed);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class FailHistoryCompletionInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "RECOVER_DEMO_PAYMENT_HISTORY"))
                throw new InvalidOperationException("Injected late history audit failure");
            return ValueTask.FromResult(result);
        }
    }

    private static async Task<(SeedState Seed, Payment Payment, PaymentInstrument Instrument, Guid Company)> LegacyReceiptAsync(ApplicationDbContext db)
    {
        var seed = await SeedReversalAsync(db);
        seed.User.IsBuiltinAdmin = true;
        seed.OpenItem.SourceNumber = "INV-DEMO-0001";
        seed.OpenItem.SettledAmount = 60; seed.OpenItem.Status = OpenItemStatuses.PartiallySettled;
        seed.Method.MethodType = PaymentMethodTypes.ChequeGiro; seed.Method.RequiresInstrument = true;
        db.SystemSettings.Add(new() { SettingKey = "setup.mode", Value = "Demo" });
        var payment = new Payment { Number = "PAY00001", BranchId = seed.Branch.Id, BusinessPartnerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id, PaymentMethodId = seed.Method.Id, CashBankAccountId = seed.CashAccount.Id,
            TransactionDate = new(2026, 7, 29), ValueDate = new(2026, 7, 29), Amount = 60, AppliedAmount = 60,
            CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.Payments.Add(payment); await db.SaveChangesAsync();
        db.PaymentAllocations.Add(new() { PaymentId = payment.Id, OpenItemId = seed.OpenItem.Id, Amount = 60, LineNumber = 1, CreatedBy = seed.User.Id });
        var instrument = new PaymentInstrument { PaymentId = payment.Id, InstrumentNumber = "LEGACY-CHEQUE-1", Amount = 60,
            IssueDate = payment.TransactionDate, DueDate = payment.TransactionDate, CreatedBy = seed.User.Id };
        db.PaymentInstruments.Add(instrument); await db.SaveChangesAsync();
        payment.Status = PaymentStatuses.PendingApproval; await db.SaveChangesAsync();
        payment.Status = PaymentStatuses.Approved; payment.ApprovedAt = DateTime.UtcNow; payment.ApprovedBy = seed.User.Id;
        await db.SaveChangesAsync();
        return (seed, payment, instrument, seed.Branch.CompanyId);
    }
}
