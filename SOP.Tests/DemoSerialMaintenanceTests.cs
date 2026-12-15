using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMIGRATOR;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Demo_serial_identifier_repair_is_bounded_idempotent_and_retains_audited_original_values()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,layer)=await DemoSerialMaintenanceSeedAsync(db);
            db.StockSerialIdentifiers.AddRange(new StockSerialIdentifier {StockLotSerialId=unit.Id,IdentifierType="IMEI",SlotNo=1,Value="8612221234567"},
                new StockSerialIdentifier {StockLotSerialId=unit.Id,IdentifierType="IMEI",SlotNo=2,Value="8612321234567"});await db.SaveChangesAsync();
            Assert.Equal(2,await DemoSerialFixtureMaintenance.RepairIdentifiersAsync(db,seed.User.Id,"Repair malformed legacy seed",true));
            Assert.Equal(0,await DemoSerialFixtureMaintenance.RepairIdentifiersAsync(db,seed.User.Id,"Repeat safe seed repair",true));
            var rows=await db.StockSerialIdentifiers.AsNoTracking().ToListAsync();Assert.All(rows,x=>Assert.True(x.Value.Length==15&&x.Value.StartsWith("999")));Assert.Equal(2,rows.Select(x=>x.Value).Distinct().Count());
            var audits=await db.AuditLogs.Where(x=>x.Action=="REPAIR_DEMO_SERIAL_IDENTIFIER").ToListAsync();Assert.Equal(2,audits.Count);Assert.Contains(audits,x=>x.BeforeJson!.Contains("8612221234567"));Assert.All(audits,x=>Assert.Equal(seed.User.Id,x.ActorUserId));
            Assert.Equal(3,(await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Equal(300,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity*x.UnitCost));Assert.Empty(await db.StockLedgerEntries.ToListAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Demo_serial_opening_allocation_conserves_quantity_value_and_retries_without_extra_layer_or_audit()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,layer)=await DemoSerialMaintenanceSeedAsync(db);
            Assert.True(await DemoSerialFixtureMaintenance.AllocateOpeningAsync(db,seed.User.Id,unit.Id,1,layer.Id,1,"Explicit reviewed opening allocation",true));
            Assert.False(await DemoSerialFixtureMaintenance.AllocateOpeningAsync(db,seed.User.Id,unit.Id,1,layer.Id,1,"Retry opening allocation",true));
            Assert.Equal(3,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity));Assert.Equal(3,await db.InventoryCostLayers.SumAsync(x=>x.ReceivedQuantity));Assert.Equal(300,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity*x.UnitCost));
            Assert.Equal(1,(await db.InventoryCostLayers.SingleAsync(x=>x.StockLotSerialId==unit.Id)).RemainingQuantity);Assert.Equal(2,(await db.InventoryCostLayers.SingleAsync(x=>x.Id==layer.Id)).Version);
            var persisted=await db.StockLotSerials.AsNoTracking().SingleAsync();Assert.Equal(100,persisted.UnitCost);Assert.Equal(2,persisted.Version);Assert.Equal(1,persisted.Quantity);Assert.Equal(seed.Warehouse.Id,persisted.WarehouseId);
            Assert.Single(await db.AuditLogs.Where(x=>x.Action=="ALLOCATE_DEMO_SERIAL_OPENING").ToListAsync());Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Demo_serial_maintenance_refuses_missing_confirmation_non_admin_production_and_stale_layer()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,layer)=await DemoSerialMaintenanceSeedAsync(db);
            await Assert.ThrowsAsync<InvalidOperationException>(()=>DemoSerialFixtureMaintenance.RepairIdentifiersAsync(db,seed.User.Id,"No confirmation should fail",false));
            await Assert.ThrowsAsync<InvalidOperationException>(()=>DemoSerialFixtureMaintenance.RepairIdentifiersAsync(db,Guid.NewGuid(),"No administrator should fail",true));
            await Assert.ThrowsAsync<InvalidOperationException>(()=>DemoSerialFixtureMaintenance.AllocateOpeningAsync(db,seed.User.Id,unit.Id,1,layer.Id,9,"Stale layer should fail",true));
            var setting=await db.SystemSettings.SingleAsync();setting.Value="Production";setting.Version++;await db.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(()=>DemoSerialFixtureMaintenance.RepairIdentifiersAsync(db,seed.User.Id,"Production should fail",true));Assert.Empty(await db.AuditLogs.ToListAsync());Assert.Single(await db.InventoryCostLayers.ToListAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Demo_serial_repair_audit_fault_rolls_back_compare_and_set_and_opening_split()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,layer)=await DemoSerialMaintenanceSeedAsync(db);db.StockSerialIdentifiers.Add(new StockSerialIdentifier {StockLotSerialId=unit.Id,IdentifierType="IMEI",SlotNo=1,Value="8612221234567"});await db.SaveChangesAsync();
            await using var failed=SspRelationalTestDatabase.OpenExisting(db,new RejectDemoSerialMaintenanceAudit());
            await Assert.ThrowsAsync<InvalidOperationException>(()=>DemoSerialFixtureMaintenance.RepairIdentifiersAsync(failed,seed.User.Id,"Injected identifier audit fault",true));
            Assert.Equal("8612221234567",(await db.StockSerialIdentifiers.AsNoTracking().SingleAsync()).Value);failed.ChangeTracker.Clear();
            await Assert.ThrowsAsync<InvalidOperationException>(()=>DemoSerialFixtureMaintenance.AllocateOpeningAsync(failed,seed.User.Id,unit.Id,1,layer.Id,1,"Injected cost split audit fault",true));
            Assert.Single(await db.InventoryCostLayers.AsNoTracking().ToListAsync());Assert.Equal(3,(await db.InventoryCostLayers.AsNoTracking().SingleAsync()).RemainingQuantity);Assert.Equal(1,(await db.StockLotSerials.AsNoTracking().SingleAsync()).Version);Assert.Empty(await db.AuditLogs.ToListAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }
    private static async Task<(SeedState,StockLotSerial,InventoryCostLayer)> DemoSerialMaintenanceSeedAsync(ApplicationDbContext db)
    {
        var seed=await SeedAsync(db,false);seed.User.IsBuiltinAdmin=true;seed.Product.TrackingType="Serial";var balance=SeedBalance(db,seed,3);
        var unit=new StockLotSerial {ProductId=seed.Product.Id,WarehouseId=seed.Warehouse.Id,Number="SN-PR0001-001",TrackingType="Serial",Quantity=1};
        var layer=new InventoryCostLayer {ProductId=seed.Product.Id,WarehouseId=seed.Warehouse.Id,SourceKey="opening:"+balance.Id.ToString("N"),ReceivedQuantity=3,RemainingQuantity=3,UnitCost=100};
        db.AddRange(unit,layer,new SystemSetting {Module="Setup",SettingKey="setup.mode",Label="Mode",Value="Demo"});await db.SaveChangesAsync();return(seed,unit,layer);
    }
    private sealed class RejectDemoSerialMaintenanceAudit:SaveChangesInterceptor
    {public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default){if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action is "REPAIR_DEMO_SERIAL_IDENTIFIER" or "ALLOCATE_DEMO_SERIAL_OPENING"))throw new InvalidOperationException("Injected demo serial maintenance audit failure.");return ValueTask.FromResult(result);}}
}
