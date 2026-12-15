using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Finance;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Allocation_scope_composes_parent_access_with_archive_filter()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db); var service = Service(db); var user = Principal(seed.User);
        Assert.True((await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id,
            seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28),
            100, 1, null, null, null), user)).Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 80, 0, 0, 0, 1, null,
            BaseVersion: payment.Version), user)).Succeeded);
        var role = new SOPMODEL.Entities.ApplicationRole { Id = Guid.NewGuid(), Code = "ALLOCATION-SCOPE", Name = "Allocation scope" };
        db.Add(role);
        db.UserRoles.Add(new() { RoleId = role.Id, UserId = seed.User.Id });
        db.RolePermissions.Add(new SOPMODEL.Entities.RolePermission { RoleId = role.Id, Resource = "PAYMENT", Action = "VIEW", IsAllowed = true });
        SOPMODEL.Entities.UserRoleScopeValue? selected = null;
        foreach (var dimension in SOPMODEL.Entities.ScopeDimensions.All)
        {
            var policy = new SOPMODEL.Entities.UserRoleScopePolicy { RoleId = role.Id, UserId = seed.User.Id,
                DimensionType = dimension, ScopeMode = dimension == "BRANCH" ? "SELECTED" : "ALL" };
            db.Add(policy);
            if (dimension == "BRANCH") { selected = new() { ScopePolicyId = policy.Id, ScopeId = seed.Branch.Id }; db.Add(selected); }
        }
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(user);
        Assert.Single(await db.PaymentAllocations.ToListAsync());
        selected!.ScopeId = Guid.NewGuid();
        await db.SaveChangesAsync();
        Assert.Empty(await db.Payments.ToListAsync());
        Assert.Empty(await db.PaymentAllocations.ToListAsync());
        Assert.Single(await db.PaymentAllocations.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Allocation_archive_releases_reservation_and_replacement_alone_is_posted()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db); var service = Service(db); var user = Principal(seed.User);
        var create = new SOPAPPLICATION.Finance.CreatePaymentCommand(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28), 100, 1, null, null, null);
        Assert.True((await service.CreateAsync(create, user)).Succeeded);
        var first = await db.Payments.SingleAsync();
        Assert.True((await service.AddAllocationAsync(new(first.Id, seed.OpenItem.Id, 80, 0, 0, 0, 1, null, FeeAmount: 5, BaseVersion: first.Version), user)).Succeeded);
        var old = await db.PaymentAllocations.SingleAsync(); var oldVersion = old.Version;
        Assert.False((await service.RemoveAllocationAsync(old.Id, first.Version + 1, user)).Succeeded);
        Assert.True((await service.RemoveAllocationAsync(old.Id, first.Version, user)).Succeeded);
        Assert.Empty(await db.PaymentAllocations.ToListAsync());
        var retained = await db.PaymentAllocations.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(old.Id, retained.Id); Assert.True(retained.IsDeleted); Assert.NotNull(retained.DeletedAt);
        Assert.Equal(seed.User.Id, retained.DeletedBy); Assert.Equal(retained.Id, retained.ArchiveKey);
        Assert.Equal(oldVersion + 1, retained.Version); Assert.Equal(80, retained.Amount); Assert.Equal(5, retained.FeeAmount);
        Assert.Equal(0, first.AppliedAmount); Assert.Equal(0, first.FeeAmount); Assert.Equal(0, seed.OpenItem.SettledAmount);
        Assert.False((await service.RemoveAllocationAsync(old.Id, first.Version, user)).Succeeded);
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "DELETE_ALLOCATION").ToListAsync());

        // A separate Draft can reserve the released outstanding in full.
        Assert.True((await service.CreateAsync(create, user)).Succeeded);
        var second = await db.Payments.SingleAsync(x => x.Id != first.Id);
        Assert.True((await service.AddAllocationAsync(new(second.Id, seed.OpenItem.Id, 100, 0, 0, 0, 1, null, BaseVersion: second.Version), user)).Succeeded);
        Assert.False((await service.AddAllocationAsync(new(first.Id, seed.OpenItem.Id, 10, 0, 0, 0, 1, null, BaseVersion: first.Version), user)).Succeeded);
        var secondLine = await db.PaymentAllocations.SingleAsync();
        Assert.True((await service.RemoveAllocationAsync(secondLine.Id, second.Version, user)).Succeeded);
        Assert.True((await service.AddAllocationAsync(new(first.Id, seed.OpenItem.Id, 90, 0, 0, 0, 1, null, BaseVersion: first.Version), user)).Succeeded);
        var replacement = await db.PaymentAllocations.SingleAsync();
        Assert.NotEqual(old.Id, replacement.Id); Assert.Equal(2, replacement.LineNumber); Assert.Equal(Guid.Empty, replacement.ArchiveKey);
        Assert.Equal(3, await db.PaymentAllocations.IgnoreQueryFilters().CountAsync());
        Assert.True((await service.SubmitAsync(first.Id, first.Version, user)).Succeeded);
        Assert.True((await service.ApproveAsync(first.Id, first.Version, user)).Succeeded);
        Assert.True((await service.PostAsync(first.Id, first.Version, user)).Succeeded);
        Assert.Equal(90, seed.OpenItem.SettledAmount);
        Assert.Equal(90, (await db.OpenItemSettlementEvents.SingleAsync(x => x.OpenItemId == seed.OpenItem.Id)).Amount);
        Assert.False((await service.RemoveAllocationAsync(replacement.Id, first.Version, user)).Succeeded);
        Assert.Equal(2, await db.PaymentAllocations.IgnoreQueryFilters().CountAsync(x => x.IsDeleted));
    }

    [Theory]
    [InlineData("physical")]
    [InlineData("restore")]
    [InlineData("archive_content")]
    [InlineData("archive_key_bypass")]
    [InlineData("archive_actor_missing")]
    public async Task Allocation_archive_guards_preserve_financial_history(string mutation)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db); var service = Service(db); var user = Principal(seed.User);
        Assert.True((await service.CreateAsync(new(PaymentDirections.Inbound, seed.Branch.Id, seed.Partner.Id, seed.Currency.Id, seed.Method.Id, seed.CashAccount.Id, null, new(2026, 10, 28), new(2026, 10, 28), 100, 1, null, null, null), user)).Succeeded);
        var payment = await db.Payments.SingleAsync();
        Assert.True((await service.AddAllocationAsync(new(payment.Id, seed.OpenItem.Id, 80, 0, 0, 0, 1, null, BaseVersion: payment.Version), user)).Succeeded);
        var line = await db.PaymentAllocations.SingleAsync();
        if (mutation == "physical") db.PaymentAllocations.Remove(line);
        else if (mutation == "restore")
        {
            Assert.True((await service.RemoveAllocationAsync(line.Id, payment.Version, user)).Succeeded);
            line.IsDeleted = false; line.ArchiveKey = Guid.Empty;
        }
        else if (mutation == "archive_key_bypass") line.ArchiveKey = Guid.NewGuid();
        else
        {
            line.IsDeleted = true; line.ArchiveKey = line.Id; line.DeletedAt = DateTime.UtcNow;
            if (mutation == "archive_content") { line.DeletedBy = seed.User.Id; line.Amount = 99; }
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
