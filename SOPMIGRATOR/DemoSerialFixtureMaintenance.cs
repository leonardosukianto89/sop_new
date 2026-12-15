using System.Data;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;

namespace SOPMIGRATOR;

public static class DemoSerialFixtureMaintenance
{
    private static async Task<ClaimsPrincipal> AdministratorAsync(ApplicationDbContext db,Guid actorId,string reason,bool confirmed,CancellationToken token)
    {
        if(!confirmed||string.IsNullOrWhiteSpace(reason)||reason.Trim().Length is <8 or >400||!db.Database.IsRelational())throw new InvalidOperationException("Confirmed demo maintenance and an 8–400 character reason are required.");
        if(!await db.SystemSettings.AnyAsync(x=>x.SettingKey=="setup.mode"&&x.Value=="Demo",token))throw new InvalidOperationException("Only an explicitly configured demo database may be repaired.");
        var admin=await db.Users.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==actorId&&x.IsBuiltinAdmin&&!x.IsDeleted&&x.Status==UserStatuses.Active,token)
            ??throw new InvalidOperationException("An active built-in administrator is required.");
        return new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,admin.Id.ToString()),new(ClaimTypes.Name,admin.UserName??admin.FullName)],"DemoMaintenance"));
    }

    public static async Task<int> RepairIdentifiersAsync(ApplicationDbContext db,Guid actorId,string reason,bool confirmed,CancellationToken token=default)
    {
        await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,token);
        var actor=await AdministratorAsync(db,actorId,reason,confirmed,token);var audit=new AuditService(db);
        var candidates=await (from identifier in db.StockSerialIdentifiers.AsNoTracking() join unit in db.StockLotSerials.IgnoreQueryFilters().AsNoTracking() on identifier.StockLotSerialId equals unit.Id
            where identifier.IdentifierType=="IMEI"&&identifier.Value.Length==13&&unit.TrackingType=="Serial"&&unit.PurchaseReceiptLineId==null
            select new {Identifier=identifier,Unit=unit}).ToListAsync(token);
        var changed=0;
        foreach(var candidate in candidates)
        {
            var match=Regex.Match(candidate.Unit.Number,@"^SN-PR\d{4}-(\d{3})$");var row=candidate.Identifier;
            if(!match.Success||!int.TryParse(match.Groups[1].Value,out var sequence)||sequence is <1 or >10||row.SlotNo is not 1 and not 2)continue;
            var expected=$"86{sequence:02}{row.SlotNo+1:02}1234567";if(row.Value!=expected)continue;
            if(candidate.Unit.Quantity!=1||candidate.Unit.Status is "Sold" or "Returned")throw new InvalidOperationException("A seed identity is no longer an unsold stock unit; use a correction document.");
            if(await db.StockUnitSales.AnyAsync(x=>x.StockLotSerialId==candidate.Unit.Id,token))throw new InvalidOperationException("A seed unit already has sales history; its identifiers need a correction document.");
            var replacement=$"999{sequence:D6}{row.SlotNo:D1}00000";
            if(await db.StockSerialIdentifiers.AnyAsync(x=>x.Value==replacement,token))throw new InvalidOperationException("Synthetic replacement identifier is already in use.");
            // Normal identifiers remain immutable. This compare-and-set is restricted
            // to the exact malformed legacy seed pattern, and its signed audit shares this transaction.
            var affected=await db.StockSerialIdentifiers.Where(x=>x.Id==row.Id&&x.Value==expected).ExecuteUpdateAsync(setters=>setters.SetProperty(x=>x.Value,replacement),token);
            if(affected!=1)throw new InvalidOperationException("Identifier changed during maintenance.");
            await audit.WriteAsync(actor,"REPAIR_DEMO_SERIAL_IDENTIFIER","INVENTORY",candidate.Unit.Id.ToString(),"Corrected malformed synthetic demo identifier: "+reason.Trim(),
                new {row.Id,row.Value,row.SlotNo},new {row.Id,Value=replacement,row.SlotNo},cancellationToken:token);changed++;
        }
        await transaction.CommitAsync(token);return changed;
    }

    public static async Task<bool> AllocateOpeningAsync(ApplicationDbContext db,Guid actorId,Guid unitId,long unitVersion,Guid layerId,long layerVersion,string reason,bool confirmed,CancellationToken token=default)
    {
        await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,token);
        var actor=await AdministratorAsync(db,actorId,reason,confirmed,token);var sourceKey="demo-unit-opening:"+unitId.ToString("N");
        if(await db.InventoryCostLayers.AnyAsync(x=>x.SourceKey==sourceKey&&x.StockLotSerialId==unitId,token)){await transaction.CommitAsync(token);return false;}
        var unit=await db.StockLotSerials.IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.Id==unitId,token)
            ??throw new InvalidOperationException("Unit not found.");
        var layer=await db.InventoryCostLayers.SingleOrDefaultAsync(x=>x.Id==layerId,token)
            ??throw new InvalidOperationException("Opening layer not found.");
        var balance=await db.StockBalances.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x=>x.ProductId==unit.ProductId&&x.WarehouseId==unit.WarehouseId,token);
        if(unit.Version!=unitVersion||layer.Version!=layerVersion||unit.TrackingType!="Serial"||unit.Quantity!=1||unit.Status is not "Available" and not "Blocked"||
            unit.PurchaseReceiptLineId.HasValue||!Regex.IsMatch(unit.Number,@"^SN-PR\d{4}-\d{3}$")||layer.StockLotSerialId.HasValue||layer.SourceLedgerId.HasValue||
            balance is null||balance.OnHandQuantity<1||layer.SourceKey!="opening:"+balance.Id.ToString("N")||layer.ProductId!=unit.ProductId||layer.WarehouseId!=unit.WarehouseId||
            layer.RemainingQuantity<1||layer.RemainingQuantity!=layer.ReceivedQuantity||layer.UnitCost<=0||
            unit.UnitCost>0&&unit.UnitCost!=layer.UnitCost||
            await db.InventoryCostAllocations.AnyAsync(x=>x.CostLayerId==layer.Id,token)||await db.InventoryCostLayers.AnyAsync(x=>x.StockLotSerialId==unit.Id&&x.RemainingQuantity>0,token)||
            await db.StockUnitSales.AnyAsync(x=>x.StockLotSerialId==unit.Id,token))throw new InvalidOperationException("Only an unchanged, unconsumed anonymous demo opening layer may be allocated to an unsold seed serial.");
        var before=new {layer.Id,layer.ReceivedQuantity,layer.RemainingQuantity,layer.UnitCost,layer.Version,UnitStoredCost=unit.UnitCost,UnitVersion=unit.Version};
        layer.ReceivedQuantity--;layer.RemainingQuantity--;layer.Version++;
        var allocated=new InventoryCostLayer {ProductId=layer.ProductId,WarehouseId=layer.WarehouseId,StockLotSerialId=unit.Id,SourceKey=sourceKey,ReceivedQuantity=1,RemainingQuantity=1,UnitCost=layer.UnitCost,ReceivedAt=layer.ReceivedAt};
        db.InventoryCostLayers.Add(allocated);unit.UnitCost=layer.UnitCost;unit.Version++;
        await new AuditService(db).WriteAsync(actor,"ALLOCATE_DEMO_SERIAL_OPENING","INVENTORY",unit.Id.ToString(),"Allocated existing opening cost without changing stock quantity or total value: "+reason.Trim(),before,
            new {layer.Id,layer.ReceivedQuantity,layer.RemainingQuantity,layer.Version,AllocatedLayerId=allocated.Id,allocated.SourceKey,allocated.UnitCost,UnitVersion=unit.Version},cancellationToken:token);
        await transaction.CommitAsync(token);return true;
    }
}
