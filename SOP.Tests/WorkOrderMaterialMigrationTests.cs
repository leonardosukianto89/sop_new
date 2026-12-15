using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOP.Tests;

// Identifier interpolation below uses only fixed names in the loopback-only,
// randomly created scratch database; no application/user SQL is accepted.
#pragma warning disable EF1002

public sealed partial class InventoryPostingServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Work_order_material_additive_migration_preserves_legacy_completion_and_enables_new_posting()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");var postgres=db.Database.IsNpgsql();await db.Database.OpenConnectionAsync();
            var quote=postgres?'"':'`';string Q(string name)=>quote+name+quote;
            var table=Q("WorkOrderLineItems");
            foreach(var constraint in new[]{"FK_WorkOrderLineItems_StockLedgerEntries_MaterialLedgerId","FK_WorkOrderLineItems_StockLotSerials_MaterialStockLotSerialId","FK_WorkOrderLineItems_Warehouses_MaterialWarehouseId"})
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE {table} DROP {(postgres?"CONSTRAINT":"FOREIGN KEY")} {Q(constraint)};");
            foreach(var column in new[]{"MaterialActualUnitCost","MaterialLedgerId","MaterialPostingDate","MaterialShelf","MaterialStockLotSerialId","MaterialWarehouseId"})
                await db.Database.ExecuteSqlRawAsync($"ALTER TABLE {table} DROP COLUMN {Q(column)};");
            // This models a completion made by the old release. The additive migration
            // must preserve it, including the missing posting link, rather than invent history.
            await db.Database.ExecuteSqlRawAsync($"UPDATE {table} SET {Q("Status")}='Completed',{Q("ActualQuantity")}=1,{Q("ActualCost")}=999,{Q("OutcomeNote")}='Legacy completion preserved',{Q("ActualEnd")}=CURRENT_TIMESTAMP WHERE {Q("LineNumber")}=1;");
            if(postgres)
            {
                await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS infra;");
                await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS infra.\"__EFMigrationsHistory\" (\"MigrationId\" varchar(150) NOT NULL PRIMARY KEY,\"ProductVersion\" varchar(32) NOT NULL);");
            }
            else await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS __EFMigrationsHistory (MigrationId varchar(150) NOT NULL PRIMARY KEY,ProductVersion varchar(32) NOT NULL);");
            var name=postgres?"postgresql":"mysql";var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../artifacts/chrome-audit-20261029/work-material-"+name+"-migration.sql"));
            var sql=await File.ReadAllTextAsync(path);Assert.Contains("WorkOrderMaterial20261102",sql);
            foreach(var statement in sql.Split(';',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))await db.Database.ExecuteSqlRawAsync(statement);
            db.ChangeTracker.Clear();var legacy=await db.WorkOrderLineItems.SingleAsync();Assert.Equal("Completed",legacy.Status);Assert.Equal(999,legacy.ActualCost);Assert.Equal(1,legacy.Version);Assert.Null(legacy.MaterialLedgerId);
            var next=new SOPMODEL.Entities.Service.WorkOrderLineItem{WorkOrderId=legacy.WorkOrderId,ProductId=legacy.ProductId,LineNumber=2,ItemType="Material",Status="In Progress",Description="New post-migration material",Uom=legacy.Uom,PlannedQuantity=1,UnitCost=999,PlannedCost=999,ActualStart=legacy.ActualStart,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};db.Add(next);await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(Principal(seed.User));
            var result=await AtomicMaterialService(db).ChangeStatusAsync(MaterialCompletion(next,seed,unit),Principal(seed.User));Assert.True(result.Succeeded,string.Join(";",result.Errors??[]));Assert.Equal(100,next.ActualCost);Assert.NotNull(next.MaterialLedgerId);Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Single(await db.JournalEntries.ToListAsync());
            var retained=await db.WorkOrderLineItems.AsNoTracking().SingleAsync(x=>x.Id==legacy.Id);Assert.Equal(999,retained.ActualCost);Assert.Null(retained.MaterialLedgerId);
        }
        finally{await db.Database.CloseConnectionAsync();await db.Database.EnsureDeletedAsync();}
    }
}
