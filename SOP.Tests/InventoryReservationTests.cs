using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task Manual_reservation_partial_release_retry_and_stale_update_preserve_available_stock()
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db);
        var service = Reservations(db); var user = Principal(seed.User);
        var command = new CreateManualReservationCommand(seed.Product.Id, seed.Warehouse.Id, null, "QA-MANUAL", 4, 4, null, Guid.NewGuid());
        var created = await service.CreateManualAsync(command, user);
        Assert.True(created.Succeeded, string.Join(";", created.Errors ?? []));
        Assert.Equal(6, (await db.StockBalances.SingleAsync()).AvailableQuantity);
        Assert.Equivalent(created, await service.CreateManualAsync(command with { ReservedQuantity = 4.000000m }, user));
        Assert.False((await service.CreateManualAsync(command with { ReservedQuantity = 3 }, user)).Succeeded);
        Assert.Single(await db.InventoryReservations.ToListAsync()); Assert.Single(await db.AuditLogs.ToListAsync());
        var release = new ReleaseInventoryReservationCommand(created.Id!.Value, 1, 1, "Partial release", Guid.NewGuid());
        var partial = await service.ReleaseAsync(release, user);
        Assert.True(partial.Succeeded); Assert.Equal(2, partial.Version);
        Assert.Equivalent(partial, await service.ReleaseAsync(release, user));
        Assert.False((await service.ReleaseAsync(release with { RequestId = Guid.NewGuid() }, user)).Succeeded);
        Assert.False((await service.ReleaseAsync(release with { BaseVersion = 2, Quantity = 4, RequestId = Guid.NewGuid() }, user)).Succeeded);
        var reservation = await db.InventoryReservations.SingleAsync();
        Assert.Equal("PartiallyReleased", reservation.Status); Assert.Equal(1, reservation.ReleasedQuantity);
        var final = await service.ReleaseAsync(new(created.Id.Value, 2, null, "Done", Guid.NewGuid()), user);
        Assert.True(final.Succeeded); Assert.Equal("Released", reservation.Status); Assert.Equal(3, reservation.Version);
        Assert.Equal(10, (await db.StockBalances.SingleAsync()).AvailableQuantity);
        Assert.Equal(3, await db.AuditLogs.CountAsync()); Assert.Equal(3, await db.IdempotencyKeys.CountAsync());
        Assert.Empty(await db.StockLedgerEntries.ToListAsync()); Assert.Empty(await db.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task Updating_manual_reservation_expiry_preserves_stock_and_rejects_stale_edits()
    {
        await using var db = CreateDatabase();
        var seed = await ReservationSeedAsync(db);
        var user = Principal(seed.User);
        var service = Reservations(db);
        var created = await service.CreateManualAsync(
            new(seed.Product.Id, seed.Warehouse.Id, null, "QA-EXPIRY-EDIT", 2, 2, null, Guid.NewGuid()), user);
        Assert.True(created.Succeeded);
        var id = created.Id!.Value;

        var expires = DateTime.UtcNow.AddDays(2);
        var updated = await service.UpdateExpiryAsync(id, 1, expires, user);
        Assert.True(updated.Succeeded, string.Join(", ", updated.Errors ?? []));
        Assert.Equal(2, updated.Version);
        Assert.False((await service.UpdateExpiryAsync(id, 1, null, user)).Succeeded);

        db.ChangeTracker.Clear();
        Assert.NotNull((await db.InventoryReservations.SingleAsync()).ExpiresAt);
        Assert.Equal(8, (await db.StockBalances.SingleAsync()).AvailableQuantity);
        Assert.Empty(await db.StockLedgerEntries.ToListAsync());
    }

    [Theory]
    [InlineData(11, 11)] [InlineData(0, 0)] [InlineData(1, 2)] [InlineData(1, 0.0000001)]
    public async Task Invalid_or_excess_reservation_does_not_change_balance_or_audit(decimal requested, decimal reserved)
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db);
        var result = await Reservations(db).CreateManualAsync(new(seed.Product.Id, seed.Warehouse.Id, null, "QA-INVALID", requested, reserved, null, Guid.NewGuid()), Principal(seed.User));
        Assert.False(result.Succeeded); Assert.Empty(await db.InventoryReservations.ToListAsync());
        Assert.Equal(0, (await db.StockBalances.SingleAsync()).ReservedQuantity); Assert.Empty(await db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Reservation_requires_matching_scope_and_reconciled_balance()
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db); seed.User.IsBuiltinAdmin = false; await db.SaveChangesAsync();
        var command = new CreateManualReservationCommand(seed.Product.Id, seed.Warehouse.Id, null, "QA-SCOPE", 1, 1, null, Guid.NewGuid());
        Assert.False((await Reservations(db).CreateManualAsync(command, Principal(seed.User))).Succeeded);
        seed.User.IsBuiltinAdmin = true; (await db.StockBalances.SingleAsync()).ReservedQuantity = 1; await db.SaveChangesAsync();
        Assert.False((await Reservations(db).CreateManualAsync(command, Principal(seed.User))).Succeeded);
        Assert.Empty(await db.InventoryReservations.ToListAsync()); Assert.Empty(await db.IdempotencyKeys.ToListAsync());
    }

    [Fact]
    public async Task Serial_reservation_holds_unit_until_final_release()
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db); seed.Product.TrackingType = "Serial";
        var unit = new StockLotSerial { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, Number = "QA-SERIAL", TrackingType = "Serial", Quantity = 1 };
        db.StockLotSerials.Add(unit); await db.SaveChangesAsync(); var service = Reservations(db); var user = Principal(seed.User);
        var command = new CreateManualReservationCommand(seed.Product.Id, seed.Warehouse.Id, unit.Id, "QA-SERIAL", 1, 1, null, Guid.NewGuid());
        var result = await service.CreateManualAsync(command, user); Assert.True(result.Succeeded); Assert.Equal("Reserved", unit.Status);
        Assert.False((await service.CreateManualAsync(command with { RequestId = Guid.NewGuid() }, user)).Succeeded);
        Assert.True((await service.ReleaseAsync(new(result.Id!.Value, 1, null, "Release unit", Guid.NewGuid()), user)).Succeeded);
        Assert.Equal("Available", unit.Status); Assert.Equal(3, unit.Version);
    }

    [Fact]
    public async Task Expiry_releases_manual_and_sales_source_atomically_without_physical_posting()
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db);
        var order = new SalesOrder { Number = "QA-SO-EXPIRY", Status = SalesOrderStatuses.Confirmed,
            SubmittedAt = DateTime.UtcNow, SubmittedBy = seed.User.Id, ConfirmedAt = DateTime.UtcNow, ConfirmedBy = seed.User.Id };
        var line = new SalesOrderLine { SalesOrderId = order.Id, ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, LineNumber = 1, Description = "Expiry source", Quantity = 4, ReservedQuantity = 2, FulfillmentStatus = "PartiallyReserved" };
        var source = new InventoryReservation { Number = "QA-SOURCE", ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceType = "SalesOrder", SourceNumber = order.Number + "/001", RequestedQuantity = 4, ReservedQuantity = 2, ExpiresAt = DateTime.UtcNow.AddMinutes(-2) };
        var manual = new InventoryReservation { Number = "QA-MANUAL-EXP", ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceType = "Manual", SourceNumber = "QA-MANUAL", RequestedQuantity = 1, ReservedQuantity = 1, ExpiresAt = DateTime.UtcNow.AddMinutes(-1) };
        db.AddRange(order, line, source, manual); (await db.StockBalances.SingleAsync()).ReservedQuantity = 3; await db.SaveChangesAsync();
        var result = await Reservations(db).ExpireDueAsync(DateTime.UtcNow);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? [])); Assert.Equal(2, result.Version);
        Assert.Equal(0, line.ReservedQuantity); Assert.Equal(2, line.Version); Assert.Equal(2, order.Version);
        Assert.All(await db.InventoryReservations.ToListAsync(), x => { Assert.Equal("Expired", x.Status); Assert.Equal(x.ReservedQuantity, x.ReleasedQuantity); Assert.Equal(2, x.Version); });
        Assert.Equal(10, (await db.StockBalances.SingleAsync()).AvailableQuantity); Assert.Equal(2, await db.AuditLogs.CountAsync());
        Assert.Equal(0, (await Reservations(db).ExpireDueAsync(DateTime.UtcNow)).Version);
        Assert.Empty(await db.StockLedgerEntries.ToListAsync()); Assert.Empty(await db.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task Expiry_refuses_inconsistent_legacy_data_until_administrator_reconciles()
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db);
        var order = new SalesOrder { Number = "QA-ORPHAN", Status = SalesOrderStatuses.Confirmed,
            SubmittedAt = DateTime.UtcNow, SubmittedBy = seed.User.Id, ConfirmedAt = DateTime.UtcNow, ConfirmedBy = seed.User.Id };
        var line = new SalesOrderLine { SalesOrderId = order.Id, ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, LineNumber = 1, Description = "Legacy source", Quantity = 5, ReservedQuantity = 1, InvoicedQuantity = 1, FulfillmentStatus = "PartiallyInvoiced" };
        var legacy = new InventoryReservation { Number = "QA-LEGACY", ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, SourceType = "SalesOrder", SourceNumber = "SO-MISSING-LINE", RequestedQuantity = 4, ReservedQuantity = 3, ExpiresAt = DateTime.UtcNow.AddDays(-1) };
        db.AddRange(order, line, legacy); (await db.StockBalances.SingleAsync()).ReservedQuantity = 2; await db.SaveChangesAsync();
        var service = Reservations(db); var user = Principal(seed.User);
        Assert.False((await service.ExpireDueAsync(DateTime.UtcNow)).Succeeded); Assert.Equal(1, legacy.Version);
        var preview = await service.GetReconciliationAsync(user); Assert.Equal(1, preview.ExpiryPendingCount); Assert.Equal(1, preview.InvalidSourceCount);
        var request = Guid.NewGuid(); var reconciled = await service.ReconcileAsync("Repair legacy demo reservation", request, user);
        Assert.True(reconciled.Succeeded, string.Join(";", reconciled.Errors ?? []));
        Assert.Equivalent(reconciled, await service.ReconcileAsync("Repair legacy demo reservation", request, user));
        Assert.Equal("Expired", legacy.Status); Assert.Equal("SO-MISSING-LINE", legacy.SourceNumber);
        Assert.Equal(0, line.ReservedQuantity); Assert.Equal(2, line.Version); Assert.Equal(2, order.Version);
        var balance = await db.StockBalances.SingleAsync(); Assert.Equal(10, balance.OnHandQuantity); Assert.Equal(0, balance.ReservedQuantity);
        Assert.Equal("PartiallyInvoiced", line.FulfillmentStatus); Assert.Equal(1, line.InvoicedQuantity);
        Assert.Equal(3, await db.AuditLogs.CountAsync()); Assert.Single(await db.IdempotencyKeys.ToListAsync());
        var final = await service.GetReconciliationAsync(user); Assert.Equal(0, final.ExpiryPendingCount); Assert.Equal(0, final.InvalidSourceCount);
        Assert.All(final.Rows, x => { Assert.Equal(x.BalanceReserved, x.DocumentReserved); Assert.Equal(x.SourceReserved, x.SourceDocumentReserved); });
        seed.User.IsBuiltinAdmin = false; await db.SaveChangesAsync();
        Assert.False((await service.ReconcileAsync("Denied", Guid.NewGuid(), user)).Succeeded);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetReconciliationAsync(user));
    }

    [Fact]
    public async Task Reservation_original_source_and_history_cannot_be_rewritten_or_deleted()
    {
        await using var db = CreateDatabase(); var seed = await ReservationSeedAsync(db);
        var result = await Reservations(db).CreateManualAsync(new(seed.Product.Id, seed.Warehouse.Id, null, "QA-HISTORY", 1, 1, null, Guid.NewGuid()), Principal(seed.User));
        Assert.True(result.Succeeded); var row = await db.InventoryReservations.SingleAsync(); row.SourceNumber = "REWRITE"; row.Version++;
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear(); row = await db.InventoryReservations.SingleAsync(); db.InventoryReservations.Remove(row);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private static InventoryReservationService Reservations(ApplicationDbContext db) => new(db, new AllowAllPermissionChecker(), new TransactionNumberService(db), new AuditService(db));
    private static async Task<SeedState> ReservationSeedAsync(ApplicationDbContext db)
    {
        var seed = await SeedAsync(db, false); seed.User.IsBuiltinAdmin = true;
        db.StockBalances.Add(new StockBalance { ProductId = seed.Product.Id, WarehouseId = seed.Warehouse.Id, OnHandQuantity = 10 });
        await db.SaveChangesAsync(); return seed;
    }
    private static IInventoryReservationService AtomicReservations(ApplicationDbContext db)
    {
        var proxy = DispatchProxy.Create<IInventoryReservationService, AtomicDomainService<IInventoryReservationService>>();
        var adapter = (AtomicDomainService<IInventoryReservationService>)(object)proxy; adapter.Database = db; adapter.Target = Reservations(db); return proxy;
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Competing_reservations_do_not_over_allocate_last_available_unit()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); var balance = await db.StockBalances.SingleAsync(); balance.OnHandQuantity = 1; await db.SaveChangesAsync();
            var otherUser = new ApplicationUser { UserName = "inventory-race", NormalizedUserName = "INVENTORY-RACE",
                Email = "inventory-race@example.test", NormalizedEmail = "INVENTORY-RACE@EXAMPLE.TEST", EmailCanonical = "inventory-race@example.test",
                FullName = "Second inventory account", Status = UserStatuses.Active, IsBuiltinAdmin = true };
            db.Users.Add(otherUser); await db.SaveChangesAsync();
            await using var first = SspRelationalTestDatabase.OpenExisting(db); await using var second = SspRelationalTestDatabase.OpenExisting(db);
            var user = Principal(seed.User); var command = new CreateManualReservationCommand(seed.Product.Id, seed.Warehouse.Id, null, "QA-COMPETE", 1, 1, null, Guid.NewGuid());
            var results = await Task.WhenAll(AtomicReservations(first).CreateManualAsync(command, user), AtomicReservations(second).CreateManualAsync(command with { RequestId = Guid.NewGuid() }, Principal(otherUser)));
            Assert.Single(results.Where(x => x.Succeeded)); db.ChangeTracker.Clear();
            Assert.Equal(1, (await db.StockBalances.SingleAsync()).ReservedQuantity); Assert.Equal(0, (await db.StockBalances.SingleAsync()).AvailableQuantity);
            Assert.Single(await db.InventoryReservations.ToListAsync()); Assert.Single(await db.IdempotencyKeys.ToListAsync()); Assert.Single(await db.AuditLogs.ToListAsync());
            var winner = results.Single(x => x.Succeeded);
            Assert.Equal(results[0].Succeeded ? seed.User.Id : otherUser.Id, (await db.AuditLogs.SingleAsync()).ActorUserId);
            var released = await AtomicReservations(db).ReleaseAsync(new(winner.Id!.Value, 1, null, new string('x', 500), Guid.NewGuid()), user);
            Assert.True(released.Succeeded, string.Join(";", released.Errors ?? []));
            db.ChangeTracker.Clear(); Assert.Equal(0, (await db.StockBalances.SingleAsync()).ReservedQuantity); Assert.Equal(2, await db.AuditLogs.CountAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Reservation_audit_failure_rolls_back_balance_document_number_and_idempotency()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); await using var failure = SspRelationalTestDatabase.OpenExisting(db, new RejectReservationAudit());
            await Assert.ThrowsAsync<InvalidOperationException>(() => AtomicReservations(failure).CreateManualAsync(new(seed.Product.Id, seed.Warehouse.Id, null, "QA-ROLLBACK", 1, 1, null, Guid.NewGuid()), Principal(seed.User)));
            db.ChangeTracker.Clear(); Assert.Equal(0, (await db.StockBalances.SingleAsync()).ReservedQuantity);
            Assert.Empty(await db.InventoryReservations.ToListAsync()); Assert.Empty(await db.IdempotencyKeys.ToListAsync()); Assert.Empty(await db.AuditLogs.ToListAsync()); Assert.Empty(await db.TransactionSequences.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Simultaneous_retry_of_same_reservation_request_returns_one_document_and_audit()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); await using var first = SspRelationalTestDatabase.OpenExisting(db); await using var second = SspRelationalTestDatabase.OpenExisting(db);
            var command = new CreateManualReservationCommand(seed.Product.Id, seed.Warehouse.Id, null, "QA-SAME-REQUEST", 1, 1, null, Guid.NewGuid());
            var result = await Task.WhenAll(AtomicReservations(first).CreateManualAsync(command, Principal(seed.User)), AtomicReservations(second).CreateManualAsync(command, Principal(seed.User)));
            Assert.All(result, x => Assert.True(x.Succeeded, string.Join(";", x.Errors ?? []))); Assert.Equal(result[0].Id, result[1].Id);
            db.ChangeTracker.Clear(); Assert.Single(await db.InventoryReservations.ToListAsync()); Assert.Single(await db.IdempotencyKeys.ToListAsync()); Assert.Single(await db.AuditLogs.ToListAsync());
            Assert.Equal(1, (await db.StockBalances.SingleAsync()).ReservedQuantity);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Expiry_audit_failure_keeps_original_reservation_and_balance_until_retry()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await ReservationSeedAsync(db); var user = Principal(seed.User); var expiry = DateTime.UtcNow.AddMinutes(1);
            var created = await AtomicReservations(db).CreateManualAsync(new(seed.Product.Id, seed.Warehouse.Id, null, "QA-EXPIRY-ROLLBACK", 1, 1, expiry, Guid.NewGuid()), user);
            Assert.True(created.Succeeded); await using var failure = SspRelationalTestDatabase.OpenExisting(db, new RejectReservationAudit());
            await Assert.ThrowsAsync<InvalidOperationException>(() => AtomicReservations(failure).ExpireDueAsync(expiry.AddMinutes(1)));
            db.ChangeTracker.Clear(); Assert.Equal("Active", (await db.InventoryReservations.SingleAsync()).Status); Assert.Equal(1, (await db.StockBalances.SingleAsync()).ReservedQuantity); Assert.Single(await db.AuditLogs.ToListAsync());
            Assert.True((await AtomicReservations(db).ExpireDueAsync(expiry.AddMinutes(1))).Succeeded);
            db.ChangeTracker.Clear(); Assert.Equal("Expired", (await db.InventoryReservations.SingleAsync()).Status); Assert.Equal(0, (await db.StockBalances.SingleAsync()).ReservedQuantity); Assert.Equal(2, await db.AuditLogs.CountAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class RejectReservationAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Resource == "INVENTORY")) throw new InvalidOperationException("Injected reservation audit failure.");
            return ValueTask.FromResult(result);
        }
    }
}
