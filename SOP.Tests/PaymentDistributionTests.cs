using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Fees_are_separate_from_settlement_and_draft_changes_recalculate_totals()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var user = Principal(seed.User);
        var result = await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28), 100, 1, null, null, null), user);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
        var payment = await db.Payments.SingleAsync();
        var added = await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 80, 0, 0, 0, 1, null, FeeAmount: 5, BaseVersion: payment.Version), user);
        Assert.True(added.Succeeded, string.Join(";", added.Errors ?? []));
        Assert.Equal(80, payment.AppliedAmount);
        Assert.Equal(5, payment.FeeAmount);
        Assert.Equal(95, payment.CashAmount);
        var line = await db.PaymentAllocations.SingleAsync();
        var version = payment.Version;
        var stale = await service.EditAllocationAsync(new(line.Id, version - 1, 90, 7, 0, 0, null, null, null, null), user);
        Assert.False(stale.Succeeded);
        Assert.Equal(80, line.Amount);
        Assert.True((await service.EditAllocationAsync(new(line.Id, version, 90, 7, 0, 0, null, "OLD-1", "BANK", "REF-1"), user)).Succeeded);
        Assert.Equal(90, payment.AppliedAmount);
        Assert.Equal(7, payment.FeeAmount);
        Assert.True((await service.RemoveAllocationAsync(line.Id, payment.Version, user)).Succeeded);
        Assert.Empty(await db.PaymentAllocations.ToListAsync());
        Assert.Equal(0, payment.AppliedAmount);
        Assert.Equal(0, payment.FeeAmount);
        Assert.Equal(0, seed.OpenItem.SettledAmount);
    }

    [Fact]
    public async Task Negative_fees_are_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db); var service = Service(db); var user = Principal(seed.User);
        var result = await service.CreateAsync(new(PaymentDirections.Outbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28), 100, 1, null, null, null), user);
        Assert.True(result.Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.False((await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 80, 0, 0, 0, 1, null, FeeAmount: -1), user)).Succeeded);
        Assert.Empty(await db.PaymentAllocations.ToListAsync());
        Assert.Equal(100, payment.CashAmount);
    }

    [Fact]
    public async Task Giro_preserves_lifecycle_dates_and_rejects_invalid_transitions()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db); var service = Service(db); var user = Principal(seed.User);
        var result = await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28), 100, 1, null, null, null), user);
        Assert.True(result.Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await service.CreateInstrumentAsync(new(payment.Id, payment.Version, "GIRO-001", null, new(2026, 10, 1), new(2026, 10, 28), 100, null), user)).Succeeded);
        var instrument = await db.PaymentInstruments.SingleAsync();
        Assert.False((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, "Cleared", new(2026, 10, 28), null, user)).Succeeded);
        Assert.True((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, "Deposited", new(2026, 10, 27), null, user)).Succeeded);
        Assert.False((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, "Cleared", new(2026, 10, 26), null, user)).Succeeded);
        Assert.True((await service.ChangeInstrumentStatusAsync(instrument.Id, payment.Version, "Cleared", new(2026, 10, 28), null, user)).Succeeded);
        Assert.Equal(new DateOnly(2026, 10, 27), instrument.DepositedDate);
        Assert.Equal(new DateOnly(2026, 10, 28), instrument.ClearedDate);
    }

    [Fact]
    public async Task Approved_giro_reserves_invoice_and_only_cleared_posting_settles_it()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db); seed.Method.RequiresInstrument = true; await db.SaveChangesAsync();
        var service = Service(db); var user = Principal(seed.User);
        Assert.True((await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28), 100, 1, null, null, null), user)).Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 100, 0, 0, 0, 1, null), user)).Succeeded);
        Assert.True((await service.CreateInstrumentAsync(new(payment.Id, payment.Version, "GIRO-SETTLE", null, new(2026, 10, 28), new(2026, 10, 28), 100, null), user)).Succeeded);
        Assert.True((await service.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await service.ApproveAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Equal(0, seed.OpenItem.SettledAmount);
        Assert.False((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
        var giro = await db.PaymentInstruments.SingleAsync();
        Assert.True((await service.ChangeInstrumentStatusAsync(giro.Id, payment.Version, "Deposited", new(2026, 10, 28), null, user)).Succeeded);
        Assert.True((await service.ChangeInstrumentStatusAsync(giro.Id, payment.Version, "Cleared", new(2026, 10, 28), null, user)).Succeeded);
        Assert.True((await service.PostAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Equal(100, seed.OpenItem.SettledAmount);
        Assert.Equal(100, (await db.OpenItemSettlementEvents.SingleAsync()).Amount);
        var allocation = await db.PaymentAllocations.SingleAsync();
        Assert.False((await service.RemoveAllocationAsync(allocation.Id, payment.Version, user)).Succeeded);
    }
}
