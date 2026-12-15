using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

[Collection("ScratchRelational")]
public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Posting_preserves_opening_settlement_and_repeated_click_does_not_settle_twice()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        seed.OpenItem.SettledAmount = 20; seed.OpenItem.Status = OpenItemStatuses.PartiallySettled; await db.SaveChangesAsync();
        var service = Service(db); var user = Principal(seed.User);
        var created = await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id,
            seed.CashAccount.Id, null, new(2026, 7, 29), new(2026, 7, 29), 40, 1, null, null, "opening-partial"), user);
        Assert.True(created.Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 40, 0, 0, 0, 1, null), user)).Succeeded);
        Assert.True((await service.SubmitAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.True((await service.ApproveAsync(payment.Id, payment.Version, user)).Succeeded);
        Assert.Equal(20m, seed.OpenItem.SettledAmount);
        var version = payment.Version;
        Assert.True((await service.PostAsync(payment.Id, version, user)).Succeeded);
        Assert.True((await service.PostAsync(payment.Id, version, user)).Succeeded);
        Assert.Equal(60m, seed.OpenItem.SettledAmount);
        Assert.Single(await db.OpenItemSettlementEvents.ToListAsync());
        Assert.Equal(40m, (await db.OpenItemSettlementEvents.SingleAsync()).Amount);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Concurrent_allocations_cannot_reserve_more_than_the_same_outstanding()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        var seed = await SeedAsync(db); var user = Principal(seed.User); var service = Service(db);
        var first = await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id,
            seed.CashAccount.Id, null, new(2026, 7, 29), new(2026, 7, 29), 80, 1, null, null, "race-a"), user);
        var second = await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id,
            seed.CashAccount.Id, null, new(2026, 7, 29), new(2026, 7, 29), 80, 1, null, null, "race-b"), user);
        Assert.True(first.Succeeded); Assert.True(second.Succeeded);
        await using var one = SspRelationalTestDatabase.OpenExisting(db);
        await using var two = SspRelationalTestDatabase.OpenExisting(db);
        IPaymentService Wrap(ApplicationDbContext context)
        {
            var proxy = DispatchProxy.Create<IPaymentService, AtomicDomainService<IPaymentService>>();
            var adapter = (AtomicDomainService<IPaymentService>)(object)proxy;
            adapter.Database = context; adapter.Target = Service(context); return proxy;
        }
        var results = await Task.WhenAll(Wrap(one).AddAllocationAsync(new(first.Id!.Value, seed.OpenItem.Id, 80, 0, 0, 0, 1, null), user),
            Wrap(two).AddAllocationAsync(new(second.Id!.Value, seed.OpenItem.Id, 80, 0, 0, 0, 1, null), user));
        Assert.Single(results.Where(x => x.Succeeded));
        Assert.Equal(80m, await db.PaymentAllocations.SumAsync(x => x.Amount));
        await db.Entry(seed.OpenItem).ReloadAsync();
        Assert.Equal(0m, seed.OpenItem.SettledAmount);
    }
}
