using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Inventory;
using SOPDB.Finance;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData("FIFO",100)]
    [InlineData("MovingAverage",200)]
    [InlineData("SpecificIdentification",100)]
    public async Task Serial_transfer_with_posting_preserves_carrying_value_and_rejects_stale_retry(string method,decimal expectedCost)
    {
        await using var db=CreateDatabase();var (seed,unit)=await SerialTransferSeedAsync(db,method);var user=Principal(seed.User);
        var service=UnitOperations(db);var source=seed.Warehouse.Id;var target=seed.DestinationWarehouse.Id;
        var first=await service.ExecuteAsync(new(unit.Id,1,"Transfer",new(2026,11,2),"Transfer financial test",target),user);Assert.True(first.Succeeded,first.Error);
        Assert.Equal(target,unit.WarehouseId);Assert.Equal(expectedCost,unit.UnitCost);Assert.Equal(600,await db.InventoryCostLayers.SumAsync(x=>x.UnitCost*x.RemainingQuantity));
        Assert.All(await db.StockLedgerEntries.ToListAsync(),x=>Assert.Equal(expectedCost,x.UnitCost));Assert.Equal(2,await db.JournalEntries.CountAsync());
        Assert.False((await service.ExecuteAsync(new(unit.Id,1,"Transfer",new(2026,11,2),"Stale transfer",target),user)).Succeeded);
        var back=await service.ExecuteAsync(new(unit.Id,unit.Version,"Transfer",new(2026,11,2),"Return financial test",source),user);Assert.True(back.Succeeded,back.Error);
        Assert.Equal(source,unit.WarehouseId);Assert.Equal(3,(await db.StockBalances.SingleAsync(x=>x.WarehouseId==source)).OnHandQuantity);Assert.Equal(0,(await db.StockBalances.SingleAsync(x=>x.WarehouseId==target)).OnHandQuantity);
        Assert.Equal(600,await db.InventoryCostLayers.SumAsync(x=>x.UnitCost*x.RemainingQuantity));Assert.Equal(3,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity));
        Assert.Equal(4,await db.StockLedgerEntries.CountAsync());Assert.Equal(4,await db.JournalEntries.CountAsync());Assert.Equal(2,await db.InventoryCostAllocations.CountAsync());
        Assert.Equal(expectedCost*4,await db.JournalEntries.SumAsync(x=>x.TotalDebit));Assert.Equal(expectedCost*4,await db.JournalEntries.SumAsync(x=>x.TotalCredit));
        var inventory=await db.OperationalAccountMappings.SingleAsync(x=>x.Role=="INVENTORY");Assert.Equal(0,await db.JournalEntryLines.Where(x=>x.FinanceAccountId==inventory.FinanceAccountId).SumAsync(x=>x.DebitAmount-x.CreditAmount));
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Serial_transfer_PostgreSql_creates_destination_balance_and_rolls_back_missing_valuation_and_audit_failure()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit)=await SerialTransferSeedAsync(db,"FIFO");var user=Principal(seed.User);
            await db.ConfigureRecordScopeAsync(user);
            await using(var failed=SspRelationalTestDatabase.OpenExisting(db,new RejectSerialTransferAudit()))
            {
                await failed.ConfigureRecordScopeAsync(user);
                await Assert.ThrowsAsync<InvalidOperationException>(()=>AtomicUnitOperations(failed).ExecuteAsync(new(unit.Id,1,"Transfer",new(2026,11,2),"Injected audit failure",seed.DestinationWarehouse.Id),user));
            }
            db.ChangeTracker.Clear();Assert.Single(await db.StockBalances.ToListAsync());Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());Assert.Empty(await db.TransactionSequences.ToListAsync());
            var moved=await AtomicUnitOperations(db).ExecuteAsync(new(unit.Id,1,"Transfer",new(2026,11,2),"Transfer to a new balance",seed.DestinationWarehouse.Id),user);Assert.True(moved.Succeeded,moved.Error);
            db.ChangeTracker.Clear();Assert.Equal(2,await db.StockBalances.CountAsync());Assert.Equal(2,await db.JournalEntries.CountAsync());Assert.Equal(600,await db.InventoryCostLayers.SumAsync(x=>x.UnitCost*x.RemainingQuantity));
            var missing=await db.StockLotSerials.SingleAsync();missing.Version++;missing.WarehouseId=seed.Warehouse.Id;await db.SaveChangesAsync();
            // The physical identity has no remaining matching cost layer in this warehouse;
            // a domain rejection must roll back the attempted second transfer completely.
            var version=missing.Version;var ledgerCount=await db.StockLedgerEntries.CountAsync();
            var rejected=await AtomicUnitOperations(db).ExecuteAsync(new(unit.Id,version,"Transfer",new(2026,11,2),"Missing cost must fail",seed.DestinationWarehouse.Id),user);
            Assert.False(rejected.Succeeded);Assert.Contains("allocate opening valuation",rejected.Error);Assert.Equal(ledgerCount,await db.StockLedgerEntries.CountAsync());Assert.Equal(version,(await db.StockLotSerials.SingleAsync()).Version);
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Competing_serial_transfers_commit_one_movement_pair_and_one_unit_audit()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit)=await SerialTransferSeedAsync(db,"FIFO");var user=Principal(seed.User);
            var other=new ApplicationUser {UserName="serial-other",NormalizedUserName="SERIAL-OTHER",Email="serial-other@example.test",EmailCanonical="serial-other@example.test",FullName="Second transfer actor",Status=UserStatuses.Active,IsBuiltinAdmin=true};
            db.Users.Add(other);await db.SaveChangesAsync();var otherPrincipal=Principal(other);
            await using var one=SspRelationalTestDatabase.OpenExisting(db);await using var two=SspRelationalTestDatabase.OpenExisting(db);await one.ConfigureRecordScopeAsync(user);await two.ConfigureRecordScopeAsync(otherPrincipal);
            var command=new StockUnitOperation(unit.Id,1,"Transfer",new(2026,11,2),"Competing serial transfer",seed.DestinationWarehouse.Id);
            var results=await Task.WhenAll(AtomicUnitOperations(one).ExecuteAsync(command,user),AtomicUnitOperations(two).ExecuteAsync(command,otherPrincipal));
            Assert.Single(results.Where(x=>x.Succeeded));Assert.Equal(2,await db.StockLedgerEntries.CountAsync());Assert.Equal(2,await db.JournalEntries.CountAsync());Assert.Single(await db.AuditLogs.Where(x=>x.Action=="UNIT_TRANSFER").ToListAsync());
            var winner=results[0].Succeeded?seed.User.Id:other.Id;Assert.Equal(winner,(await db.AuditLogs.SingleAsync(x=>x.Action=="UNIT_TRANSFER")).ActorUserId);Assert.All(await db.JournalEntries.ToListAsync(),x=>Assert.Equal(winner,x.CreatedBy));
            Assert.Equal(600,await db.InventoryCostLayers.SumAsync(x=>x.UnitCost*x.RemainingQuantity));Assert.Equal(3,await db.StockBalances.SumAsync(x=>x.OnHandQuantity));
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    private static StockUnitOperationsService UnitOperations(ApplicationDbContext db)=>new(db,new AllowAllPermissionChecker(),new TransactionNumberService(db),new AuditService(db));
    private static IStockUnitOperationsService AtomicUnitOperations(ApplicationDbContext db)
    {var proxy=DispatchProxy.Create<IStockUnitOperationsService,AtomicDomainService<IStockUnitOperationsService>>();var adapter=(AtomicDomainService<IStockUnitOperationsService>)(object)proxy;adapter.Database=db;adapter.Target=UnitOperations(db);return proxy;}
    private static async Task<(SeedState,StockLotSerial)> SerialTransferSeedAsync(ApplicationDbContext db,string method)
    {
        var seed=await SeedAsync(db,false);seed.User.IsBuiltinAdmin=true;seed.Product.TrackingType="Serial";seed.Product.ValuationMethod=method;
        var unit=new StockLotSerial {ProductId=seed.Product.Id,WarehouseId=seed.Warehouse.Id,Number="SN-PR0001-001",TrackingType="Serial",Quantity=1,UnitCost=999,ReceivedAt=new(2026,11,1,0,0,0,DateTimeKind.Utc)};
        db.Add(unit);SeedBalance(db,seed,3);db.WarehouseProductLocations.AddRange(new WarehouseProductLocation {WarehouseId=seed.Warehouse.Id,ProductId=seed.Product.Id,Shelf="SRC"},new WarehouseProductLocation {WarehouseId=seed.DestinationWarehouse.Id,ProductId=seed.Product.Id,Shelf="DST"});
        var type=new FinanceAccountType {Code="ST-AST",Name="Assets",SystemType="Asset",NormalBalance="Debit",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var subtype=new FinanceAccountSubtype {Code="ST-ASSET",Name="Stock",AccountTypeId=type.Id,SystemBehaviorKey="STOCK",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.AddRange(type,subtype);
        foreach(var role in new[]{"INVENTORY","IN_TRANSIT"}){var account=new FinanceAccount {Code=role,AccountNumber=role,Name=role,AccountTypeId=type.Id,AccountSubtypeId=subtype.Id,IsPostable=true,Status="Active",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.Add(account);db.OperationalAccountMappings.Add(new OperationalAccountMapping {Role=role,FinanceAccountId=account.Id});}
        var year=new FiscalYear {Code="ST-FY",Name="Transfer year",StartDate=new(2026,1,1),EndDate=new(2026,12,31),Status="Open",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        db.AddRange(year,new FiscalPeriod {FiscalYearId=year.Id,PeriodNo=11,Name="November",StartDate=new(2026,11,1),EndDate=new(2026,11,30),CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id});
        db.InventoryCostLayers.AddRange(new InventoryCostLayer {ProductId=seed.Product.Id,WarehouseId=seed.Warehouse.Id,StockLotSerialId=unit.Id,SourceKey="serial-opening",ReceivedQuantity=1,RemainingQuantity=1,UnitCost=100,ReceivedAt=unit.ReceivedAt.Value},
            new InventoryCostLayer {ProductId=seed.Product.Id,WarehouseId=seed.Warehouse.Id,SourceKey="other-opening",ReceivedQuantity=2,RemainingQuantity=2,UnitCost=250,ReceivedAt=unit.ReceivedAt.Value});
        await db.SaveChangesAsync();return(seed,unit);
    }
    private sealed class RejectSerialTransferAudit:SaveChangesInterceptor
    {public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default){if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action=="UNIT_TRANSFER"))throw new InvalidOperationException("Injected serial transfer audit failure.");return ValueTask.FromResult(result);}}
}
