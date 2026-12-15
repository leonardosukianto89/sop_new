using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Sales;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class SalesInvoiceServiceTests
{
    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Direct_lot_invoice_rechecks_remaining_lot_quantity_across_its_lines()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await DirectPostingSeedAsync(db);
            seed.ProductOne.TrackingType = "Lot";
            var lot = new StockLotSerial { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id,
                TrackingType = "Lot", Shelf = "DIRECT", Number = "DIRECT-LOT", Quantity = 3 };
            db.StockLotSerials.Add(lot);
            var balance = await db.StockBalances.SingleAsync(); balance.OnHandQuantity = 6;
            db.InventoryCostLayers.Add(new() { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id,
                SourceKey = "direct-other-lot", ReceivedAt = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
                ReceivedQuantity = 3, RemainingQuantity = 3, UnitCost = 40 });
            await db.SaveChangesAsync(); await db.ConfigureRecordScopeAsync(Principal(seed.User));
            var service = DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(db, Service(db));
            var command = DirectPostingCommand(seed) with { Lines = [new(seed.ProductOne.Id, null, 2, 0, 0, null, lot.Id), new(seed.ProductOne.Id, null, 2, 0, 0, null, lot.Id)] };
            var created = await service.CreateDirectAsync(command, Principal(seed.User)); Assert.True(created.Succeeded);
            var invoice = await db.SalesInvoices.SingleAsync();
            var approved = await service.ApproveAsync(new(invoice.Id, invoice.Version), Principal(seed.User));
            Assert.False(approved.Succeeded);
            Assert.Equal(3, (await db.StockLotSerials.AsNoTracking().SingleAsync()).Quantity);
            Assert.Equal(6, (await db.StockBalances.AsNoTracking().SingleAsync()).OnHandQuantity);
            Assert.Empty(db.StockLedgerEntries); Assert.Empty(db.OpenItems); Assert.Empty(db.JournalEntries);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Direct_serial_invoice_posts_unit_history_without_fabricating_delivery_or_order()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await DirectPostingSeedAsync(db);
            seed.ProductOne.TrackingType = "Serial";
            var units = Enumerable.Range(1, 2).Select(i => new StockLotSerial { ProductId = seed.ProductOne.Id,
                WarehouseId = seed.Warehouse.Id, TrackingType = "Serial", Shelf = "DIRECT", Number = "DIRECT-SN-" + i,
                Quantity = 1, UnitCost = 999, Status = "Available" }).ToArray();
            db.StockLotSerials.AddRange(units);
            var opening = await db.InventoryCostLayers.SingleAsync();
            opening.ReceivedQuantity = 1; opening.RemainingQuantity = 1;
            foreach (var unit in units) db.InventoryCostLayers.Add(new() { ProductId = seed.ProductOne.Id,
                WarehouseId = seed.Warehouse.Id, StockLotSerialId = unit.Id, SourceKey = "direct-serial:" + unit.Number,
                ReceivedAt = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), ReceivedQuantity = 1, RemainingQuantity = 1, UnitCost = 40 });
            await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(Principal(seed.User));
            var service = DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(db, Service(db));
            var command = DirectPostingCommand(seed) with { Lines = [new(seed.ProductOne.Id, null, 2, 0, 0, units.Select(x => x.Id).ToArray())] };
            var created = await service.CreateDirectAsync(command, Principal(seed.User));
            Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
            var invoice = await db.SalesInvoices.SingleAsync();
            var approved = await service.ApproveAsync(new(invoice.Id, invoice.Version), Principal(seed.User));
            Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
            Assert.Equal(2, await db.StockUnitSales.CountAsync());
            Assert.All(await db.StockUnitSales.ToListAsync(), x => { Assert.Null(x.SalesOrderLineId); Assert.Null(x.SalesGoodsIssueLineId); Assert.NotNull(x.SalesInvoiceLineId); });
            Assert.All(await db.StockLotSerials.ToListAsync(), x => { Assert.Equal("Sold", x.Status); Assert.Equal(40, x.UnitCost); });
            Assert.Equal(2, await db.StockUnitEvents.CountAsync()); Assert.Equal(3, await db.JournalEntries.CountAsync());
            Assert.Empty(db.SalesGoodsIssues);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Competing_direct_invoice_approvals_do_not_oversell_the_shared_stock()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await DirectPostingSeedAsync(db);
            var other = User("direct.invoice.second"); other.IsBuiltinAdmin = true;
            other.EmailCanonical = other.Email!.ToLowerInvariant();
            other.NormalizedEmail = other.Email.ToUpperInvariant();
            other.NormalizedUserName = other.UserName!.ToUpperInvariant();
            db.Users.Add(other); await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(Principal(seed.User));
            var service = DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(db, Service(db));
            var first = await service.CreateDirectAsync(DirectPostingCommand(seed), Principal(seed.User));
            var second = await service.CreateDirectAsync(DirectPostingCommand(seed) with { IdempotencyKey = "direct-native-second" }, Principal(seed.User));
            Assert.True(first.Succeeded); Assert.True(second.Succeeded);
            async Task<SalesInvoiceResult> Approve(Guid id, ApplicationUser actor)
            {
                await using var context = SspRelationalTestDatabase.OpenExisting(db);
                await context.ConfigureRecordScopeAsync(Principal(actor));
                return await DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(context, Service(context)).ApproveAsync(new(id, 1), Principal(actor));
            }
            var results = await Task.WhenAll(Task.Run(() => Approve(first.Id!.Value, seed.User)), Task.Run(() => Approve(second.Id!.Value, other)));
            Assert.Single(results.Where(x => x.Succeeded));
            Assert.Equal(1, (await db.StockBalances.AsNoTracking().SingleAsync()).OnHandQuantity);
            Assert.Single(await db.StockLedgerEntries.AsNoTracking().ToListAsync());
            Assert.Single(await db.OpenItems.AsNoTracking().ToListAsync());
            Assert.Equal(2, await db.JournalEntries.CountAsync()); Assert.Equal(1, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Direct_invoice_atomic_stock_cost_and_ar_journals_reconcile()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await DirectPostingSeedAsync(db);
            await db.ConfigureRecordScopeAsync(Principal(seed.User));
            var service = DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(db, Service(db));
            var principal = Principal(seed.User);
            var result = await service.CreateDirectAsync(DirectPostingCommand(seed), principal);
            Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
            var invoice = await db.SalesInvoices.SingleAsync();
            Assert.Empty(db.StockLedgerEntries); Assert.Empty(db.JournalEntries); Assert.Empty(db.OpenItems);
            var approved = await service.ApproveAsync(new(invoice.Id, invoice.Version), principal);
            Assert.True(approved.Succeeded, string.Join("; ", approved.Errors ?? []));
            Assert.Equal(1, (await db.StockBalances.SingleAsync()).OnHandQuantity);
            Assert.Equal(40, (await db.StockLedgerEntries.SingleAsync()).UnitCost);
            Assert.Equal(1, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
            Assert.Equal(2, await db.JournalEntries.CountAsync());
            Assert.All(await db.JournalEntries.ToListAsync(), x => Assert.Equal(x.TotalDebit, x.TotalCredit));
            Assert.Equal(200, (await db.OpenItems.SingleAsync()).OriginalAmount);
            Assert.False((await service.ApproveAsync(new(invoice.Id, invoice.Version), principal)).Succeeded);
            Assert.Equal(2, await db.JournalEntries.CountAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact, Trait("Category", "Relational")]
    public async Task Direct_invoice_approval_audit_failure_restores_stock_layers_ar_and_journals()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed = await DirectPostingSeedAsync(db);
            await db.ConfigureRecordScopeAsync(Principal(seed.User));
            var created = await DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(db, Service(db))
                .CreateDirectAsync(DirectPostingCommand(seed), Principal(seed.User));
            Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
            await using var failing = SspRelationalTestDatabase.OpenExisting(db, new RejectDirectInvoiceApprovalAudit());
            await failing.ConfigureRecordScopeAsync(Principal(seed.User));
            var service = DomainIntegrationEventAssertions.Atomic<ISalesInvoiceService>(failing, Service(failing));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApproveAsync(new(created.Id!.Value, 1), Principal(seed.User)));
            Assert.Equal(3, (await db.StockBalances.AsNoTracking().SingleAsync()).OnHandQuantity);
            Assert.Equal(3, await db.InventoryCostLayers.SumAsync(x => x.RemainingQuantity));
            Assert.Empty(db.StockLedgerEntries); Assert.Empty(db.InventoryCostAllocations); Assert.Empty(db.OpenItems); Assert.Empty(db.JournalEntries);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static CreateDirectSalesInvoiceCommand DirectPostingCommand(SeedState seed) => new(seed.Branch.Id,
        seed.Customer.Id, seed.Currency.Id, null, seed.PaymentTerm.Id, seed.Warehouse.Id, new(2026, 11, 6), new(2026, 12, 6),
        1, 0, null, "direct-posting-native", [new(seed.ProductOne.Id, null, 2, 0, 0)]);

    private static async Task<SeedState> DirectPostingSeedAsync(SOPDB.Persistence.ApplicationDbContext db)
    {
        var seed = await SeedAsync(db);
        db.WarehouseProductLocations.Add(new() { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, Shelf = "DIRECT", IsDefaultIssue = true });
        db.StockBalances.Add(new() { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, Shelf = "DIRECT", OnHandQuantity = 3 });
        db.InventoryCostLayers.Add(new() { ProductId = seed.ProductOne.Id, WarehouseId = seed.Warehouse.Id, SourceKey = "direct-opening",
            ReceivedAt = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), ReceivedQuantity = 3, RemainingQuantity = 3, UnitCost = 40 });
        var types = new Dictionary<string, FinanceAccountType>();
        foreach (var role in new[] { "AR", "REVENUE", "INVENTORY", "COGS" })
        {
            var systemType = role == "REVENUE" ? "Revenue" : role == "COGS" ? "Expense" : "Asset";
            var normal = systemType == "Revenue" ? "Credit" : "Debit";
            if (!types.TryGetValue(systemType, out var type))
            {
                type = new FinanceAccountType { Code = systemType + "-TYPE", Name = systemType, SystemType = systemType, NormalBalance = normal, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
                types.Add(systemType, type); db.Add(type);
            }
            var subtype = new FinanceAccountSubtype { Code = role + "-SUB", Name = role, AccountTypeId = type.Id, SystemBehaviorKey = "DIRECT_" + role, CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
            var account = new FinanceAccount { Code = role, AccountNumber = role, Name = role, AccountTypeId = type.Id, AccountSubtypeId = subtype.Id, NormalBalance = normal, IsPostable = true, Status = "Active", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
            db.AddRange(subtype, account, new OperationalAccountMapping { Role = role, FinanceAccountId = account.Id });
        }
        var year = new FiscalYear { Code = "DIRECT-YEAR", Name = "Direct year", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Status = "Open", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id };
        db.AddRange(year, new FiscalPeriod { FiscalYearId = year.Id, PeriodNo = 11, Name = "November", StartDate = new(2026, 11, 1), EndDate = new(2026, 11, 30), CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id });
        await db.SaveChangesAsync(); return seed;
    }

    private sealed class RejectDirectInvoiceApprovalAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "APPROVE" && x.Entity.Resource == "SALES_INVOICE"))
                throw new InvalidOperationException("Injected direct invoice approval audit failure.");
            return ValueTask.FromResult(result);
        }
    }
}
