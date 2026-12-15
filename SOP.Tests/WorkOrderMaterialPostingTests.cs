using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Service;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Service;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData("None","FIFO",100)]
    [InlineData("None","MovingAverage",200)]
    [InlineData("Serial","FIFO",100)]
    [InlineData("Serial","MovingAverage",200)]
    [InlineData("Serial","SpecificIdentification",100)]
    [InlineData("Lot","FIFO",100)]
    public async Task Work_order_material_completion_posts_actual_carrying_cost_once_and_keeps_planned_cost(string tracking,string method,decimal cost)
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,tracking,method);
        await db.ConfigureRecordScopeAsync(Principal(seed.User));var command=MaterialCompletion(line,seed,unit);
        var result=await AtomicMaterialService(db).ChangeStatusAsync(command,Principal(seed.User));Assert.True(result.Succeeded,string.Join(";",result.Errors??[]));
        Assert.Equal("Completed",line.Status);Assert.Equal(cost,line.ActualCost);Assert.Equal(cost,line.MaterialActualUnitCost);Assert.Equal(999,line.UnitCost);Assert.Equal(1998,line.PlannedCost);
        Assert.Equal(2,(await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Equal(600-cost,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity*x.UnitCost));
        var movement=await db.StockLedgerEntries.SingleAsync();Assert.Equal(-1,movement.Quantity);Assert.Equal(cost,movement.UnitCost);Assert.Equal(line.MaterialLedgerId,movement.Id);Assert.Equal("SRC",line.MaterialShelf);
        var journal=await db.JournalEntries.SingleAsync();Assert.Equal(cost,journal.TotalDebit);Assert.Equal(cost,journal.TotalCredit);Assert.Equal("Posted",journal.Status);Assert.Equal(seed.User.Id,journal.CreatedBy);
        var expense=await db.OperationalAccountMappings.SingleAsync(x=>x.Role=="SERVICE_MATERIAL");Assert.Equal(cost,(await db.JournalEntryLines.SingleAsync(x=>x.FinanceAccountId==expense.FinanceAccountId)).DebitAmount);
        if(unit is not null){Assert.Equal(0,unit.Quantity);Assert.Equal("Consumed",unit.Status);}Assert.Equal(tracking=="Serial"?1:0,await db.StockUnitEvents.CountAsync());
        var audit=await db.AuditLogs.SingleAsync(x=>x.Resource=="WORK_ORDER_LINE_ITEM");Assert.Contains("MaterialLedgerId",audit.AfterJson);Assert.Contains(cost.ToString(System.Globalization.CultureInfo.InvariantCulture),audit.AfterJson);
        Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command,Principal(seed.User))).Succeeded);Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Single(await db.JournalEntries.ToListAsync());
        line.Description="Attempted rewrite";line.Version++;await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }

    [Fact]
    public async Task Work_order_material_actual_total_uses_allocations_before_unit_cost_display_rounding()
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"None","FIFO");
        var layer=await db.InventoryCostLayers.OrderBy(x=>x.UnitCost).FirstAsync();layer.ReceivedQuantity=50000;layer.RemainingQuantity=50000;layer.UnitCost=1.00000049m;layer.ReceivedAt=new(2026,10,31,0,0,0,DateTimeKind.Utc);
        var balance=await db.StockBalances.SingleAsync();balance.OnHandQuantity=50002;await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(Principal(seed.User));
        var result=await AtomicMaterialService(db).ChangeStatusAsync(MaterialCompletion(line,seed,unit) with{ActualQuantity=50000},Principal(seed.User));Assert.True(result.Succeeded,string.Join(";",result.Errors??[]));
        Assert.Equal(50000.02m,line.ActualCost);Assert.Equal(1,line.MaterialActualUnitCost);Assert.Equal(50000.02m,(await db.JournalEntries.SingleAsync()).TotalDebit);Assert.Equal(500,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity*x.UnitCost));
    }

    [Theory]
    [InlineData("0.005","0.01")]
    [InlineData("0.015","0.02")]
    public async Task Work_order_material_journal_and_actual_cost_use_the_same_midpoint_rounding(string carrying,string total)
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"None","FIFO");
        var layer=await db.InventoryCostLayers.OrderBy(x=>x.UnitCost).FirstAsync();layer.UnitCost=decimal.Parse(carrying,System.Globalization.CultureInfo.InvariantCulture);layer.ReceivedAt=new(2026,10,31,0,0,0,DateTimeKind.Utc);await db.SaveChangesAsync();await db.ConfigureRecordScopeAsync(Principal(seed.User));
        var result=await AtomicMaterialService(db).ChangeStatusAsync(MaterialCompletion(line,seed,unit),Principal(seed.User));Assert.True(result.Succeeded,string.Join(";",result.Errors??[]));var expected=decimal.Parse(total,System.Globalization.CultureInfo.InvariantCulture);Assert.Equal(expected,line.ActualCost);Assert.Equal(expected,(await db.JournalEntries.SingleAsync()).TotalDebit);Assert.Equal(expected,(await db.JournalEntries.SingleAsync()).TotalCredit);
    }

    [Fact]
    public async Task Direct_stock_material_completion_without_a_posted_issue_is_rejected()
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"None","FIFO");line.Status="Completed";line.ActualQuantity=1;line.ActualCost=999;line.ActualEnd=DateTime.UtcNow;line.OutcomeNote="Attempted completion without stock issue";line.Version++;
        var error=await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());Assert.Contains("inventory consumption",error.Message);Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());
    }

    [Fact]
    public async Task Work_order_material_technician_can_consume_only_assigned_warehouse_without_global_inventory_access()
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");seed.User.IsBuiltinAdmin=false;
        var role=new ApplicationRole{Name="Material technician",NormalizedName="MATERIAL TECHNICIAN",Code="WO-TECH"};db.Roles.Add(role);db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=seed.User.Id,RoleId=role.Id});
        db.RolePermissions.AddRange(new RolePermission{RoleId=role.Id,Resource="WORK_ORDER_LINE_ITEM",Action="EDIT",IsAllowed=true},new RolePermission{RoleId=role.Id,Resource="WORK_ORDER",Action="VIEW",IsAllowed=true});
        var warehousePolicy=new UserRoleScopePolicy{UserId=seed.User.Id,RoleId=role.Id,DimensionType="WAREHOUSE",ScopeMode="SELECTED"};
        db.UserRoleScopePolicies.AddRange(warehousePolicy,new UserRoleScopePolicy{UserId=seed.User.Id,RoleId=role.Id,DimensionType="BRANCH",ScopeMode="ALL"},new UserRoleScopePolicy{UserId=seed.User.Id,RoleId=role.Id,DimensionType="OWNERSHIP",ScopeMode="OWN"});
        db.UserRoleScopeValues.Add(new UserRoleScopeValue{ScopePolicyId=warehousePolicy.Id,ScopeId=seed.Warehouse.Id});await db.SaveChangesAsync();var actor=Principal(seed.User);await db.ConfigureRecordScopeAsync(actor);
        var command=MaterialCompletion(line,seed,unit);Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command with{MaterialWarehouseId=seed.DestinationWarehouse.Id},actor)).Succeeded);
        var result=await AtomicMaterialService(db).ChangeStatusAsync(command,actor);Assert.True(result.Succeeded,string.Join(";",result.Errors??[]));Assert.Equal(2,(await db.StockBalances.IgnoreQueryFilters().SingleAsync()).OnHandQuantity);Assert.Equal(seed.User.Id,(await db.JournalEntries.IgnoreQueryFilters().SingleAsync()).CreatedBy);
        Assert.False(await db.RolePermissions.AnyAsync(x=>x.RoleId==role.Id&&x.Resource=="INVENTORY"&&x.IsAllowed));
    }

    [Fact]
    public async Task Work_order_material_prerequisites_refuse_missing_warehouse_scope_shelf_uom_stock_and_reserved_serial()
    {
        await using var db=CreateDatabase();var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");var actor=Principal(seed.User);var command=MaterialCompletion(line,seed,unit);
        Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command with{MaterialWarehouseId=null},actor)).Succeeded);
        Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command with{MaterialWarehouseId=seed.DestinationWarehouse.Id},actor)).Succeeded);
        var location=await db.WarehouseProductLocations.SingleAsync(x=>x.WarehouseId==seed.Warehouse.Id);location.IsDefaultIssue=false;await db.SaveChangesAsync();
        Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command,actor)).Succeeded);location.IsDefaultIssue=true;await db.SaveChangesAsync();
        line.Uom="BOX";await db.SaveChangesAsync();Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command,actor)).Succeeded);line.Uom=seed.Product.DefaultUom;await db.SaveChangesAsync();
        Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command with{ActualQuantity=4},actor)).Succeeded);
        var reservation=new InventoryReservation{Number="WO-HOLD",ProductId=seed.Product.Id,WarehouseId=seed.Warehouse.Id,StockLotSerialId=unit!.Id,SourceType="Manual",SourceNumber="WO hold",RequestedQuantity=1,ReservedQuantity=1,Status="Active"};db.Add(reservation);await db.SaveChangesAsync();
        Assert.False((await AtomicMaterialService(db).ChangeStatusAsync(command,actor)).Succeeded);Assert.Equal("In Progress",line.Status);Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());Assert.Equal(3,(await db.StockBalances.SingleAsync()).OnHandQuantity);
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Work_order_material_audit_fault_rolls_back_completion_stock_unit_layer_and_journal()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");var actor=Principal(seed.User);
            await using(var failed=SspRelationalTestDatabase.OpenExisting(db,new RejectMaterialAudit()))
            {await failed.ConfigureRecordScopeAsync(actor);await Assert.ThrowsAsync<InvalidOperationException>(()=>AtomicMaterialService(failed).ChangeStatusAsync(MaterialCompletion(line,seed,unit),actor));}
            db.ChangeTracker.Clear();var persisted=await db.WorkOrderLineItems.SingleAsync();Assert.Equal("In Progress",persisted.Status);Assert.Null(persisted.MaterialLedgerId);Assert.Equal(0,persisted.ActualCost);
            Assert.Equal(3,(await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Equal(1,(await db.StockLotSerials.SingleAsync()).Quantity);Assert.Equal(600,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity*x.UnitCost));
            Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Empty(await db.StockUnitEvents.ToListAsync());Assert.Empty(await db.InventoryCostAllocations.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());Assert.Empty(await db.AuditLogs.ToListAsync());
            await db.ConfigureRecordScopeAsync(actor);var result=await AtomicMaterialService(db).ChangeStatusAsync(MaterialCompletion(persisted,seed,unit),actor);Assert.True(result.Succeeded,string.Join(";",result.Errors??[]));
            Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Single(await db.JournalEntries.ToListAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Work_order_material_missing_mapping_and_layer_are_domain_failures_without_partial_completion()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");var actor=Principal(seed.User);await db.ConfigureRecordScopeAsync(actor);var command=MaterialCompletion(line,seed,unit);
            var mapping=await db.OperationalAccountMappings.SingleAsync(x=>x.Role=="SERVICE_MATERIAL");var account=mapping.FinanceAccountId;db.Remove(mapping);await db.SaveChangesAsync();
            var rejected=await AtomicMaterialService(db).ChangeStatusAsync(command,actor);Assert.False(rejected.Succeeded);Assert.Contains("SERVICE_MATERIAL",string.Join(";",rejected.Errors??[]));Assert.Equal(3,(await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Empty(await db.JournalEntries.ToListAsync());
            db.Add(new OperationalAccountMapping{Role="SERVICE_MATERIAL",FinanceAccountId=account});await db.SaveChangesAsync();var layer=await db.InventoryCostLayers.SingleAsync(x=>x.StockLotSerialId==unit!.Id);db.Remove(layer);await db.SaveChangesAsync();
            rejected=await AtomicMaterialService(db).ChangeStatusAsync(command,actor);Assert.False(rejected.Succeeded);Assert.Contains("Cost layers",string.Join(";",rejected.Errors??[]));Assert.Equal("In Progress",(await db.WorkOrderLineItems.SingleAsync()).Status);Assert.Equal(3,(await db.StockBalances.SingleAsync()).OnHandQuantity);Assert.Empty(await db.StockLedgerEntries.ToListAsync());Assert.Empty(await db.JournalEntries.ToListAsync());
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Competing_work_order_material_completions_consume_the_last_serial_once_for_two_accounts()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var (seed,unit,line)=await MaterialPostingSeedAsync(db,"Serial","FIFO");var balance=await db.StockBalances.SingleAsync();balance.OnHandQuantity=1;
            db.InventoryCostLayers.RemoveRange(await db.InventoryCostLayers.Where(x=>x.StockLotSerialId==null).ToListAsync());
            var other=new ApplicationUser{Id=Guid.NewGuid(),UserName="material-other",NormalizedUserName="MATERIAL-OTHER",Email="material-other@example.test",EmailCanonical="material-other@example.test",FullName="Second material actor",Status="Active",IsBuiltinAdmin=true};db.Users.Add(other);
            var second=new WorkOrderLineItem{WorkOrderId=line.WorkOrderId,ProductId=line.ProductId,LineNumber=2,ItemType="Material",Status="In Progress",Description="Competing replacement",Uom=line.Uom,PlannedQuantity=1,UnitCost=999,PlannedCost=999,ActualStart=line.ActualStart,CreatedBy=other.Id,UpdatedBy=other.Id};db.Add(second);await db.SaveChangesAsync();
            await using var one=SspRelationalTestDatabase.OpenExisting(db);await using var two=SspRelationalTestDatabase.OpenExisting(db);await one.ConfigureRecordScopeAsync(Principal(seed.User));await two.ConfigureRecordScopeAsync(Principal(other));
            var results=await Task.WhenAll(AtomicMaterialService(one).ChangeStatusAsync(MaterialCompletion(line,seed,unit),Principal(seed.User)),AtomicMaterialService(two).ChangeStatusAsync(MaterialCompletion(second,seed,unit),Principal(other)));
            Assert.Single(results.Where(x=>x.Succeeded));Assert.Equal(0,(await db.StockBalances.AsNoTracking().SingleAsync()).OnHandQuantity);Assert.Equal(0,(await db.StockLotSerials.AsNoTracking().SingleAsync()).Quantity);Assert.Equal(0,await db.InventoryCostLayers.SumAsync(x=>x.RemainingQuantity));
            Assert.Single(await db.StockLedgerEntries.ToListAsync());Assert.Single(await db.StockUnitEvents.ToListAsync());Assert.Single(await db.JournalEntries.ToListAsync());Assert.Single(await db.WorkOrderLineItems.Where(x=>x.Status=="Completed").ToListAsync());
            var winner=results[0].Succeeded?seed.User.Id:other.Id;Assert.Equal(winner,(await db.AuditLogs.SingleAsync(x=>x.Resource=="WORK_ORDER_LINE_ITEM")).ActorUserId);Assert.Equal(winner,(await db.JournalEntries.SingleAsync()).CreatedBy);
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    private static ChangeWorkOrderLineItemStatusCommand MaterialCompletion(WorkOrderLineItem line,SeedState seed,StockLotSerial? unit)=>new(line.Id,"Completed",1,"Material fitted and tested",line.Version,seed.Warehouse.Id,unit?.Id,new(2026,11,2));
    private static IWorkOrderLineItemService AtomicMaterialService(ApplicationDbContext db)
    {var proxy=DispatchProxy.Create<IWorkOrderLineItemService,AtomicDomainService<IWorkOrderLineItemService>>();var adapter=(AtomicDomainService<IWorkOrderLineItemService>)(object)proxy;adapter.Database=db;adapter.Target=new WorkOrderLineItemService(db,new PermissionChecker(db),new AuditService(db));return proxy;}
    private static async Task<(SeedState,StockLotSerial?,WorkOrderLineItem)> MaterialPostingSeedAsync(ApplicationDbContext db,string tracking,string method)
    {
        var (seed,unit)=await SerialTransferSeedAsync(db,method);seed.Product.TrackingType=tracking;StockLotSerial? selected=unit;
        if(tracking=="None"){foreach(var layer in await db.InventoryCostLayers.ToListAsync()){if(layer.StockLotSerialId==unit.Id)layer.ReceivedAt=new(2026,10,31,0,0,0,DateTimeKind.Utc);layer.StockLotSerialId=null;}db.Remove(unit);selected=null;}else{unit.TrackingType=tracking;unit.Shelf="SRC";}
        var expenseType=new FinanceAccountType{Code="WO-EXP",Name="Expense",SystemType="Expense",NormalBalance="Debit",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var expenseSubtype=new FinanceAccountSubtype{Code="WO-MAT",Name="Service materials",AccountTypeId=expenseType.Id,SystemBehaviorKey="EXPENSE",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var expense=new FinanceAccount{Code="WO-MATERIAL",AccountNumber="5200",Name="Service material expense",AccountTypeId=expenseType.Id,AccountSubtypeId=expenseSubtype.Id,NormalBalance="Debit",IsPostable=true,Status="Active",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var partner=new BusinessPartner{Code="WO-CUSTOMER",Name="Work order customer",PartnerType="Customer"};
        var serviceCase=new ServiceCase{Number="CASE-MATERIAL",BusinessPartnerId=partner.Id,OwnerUserId=seed.User.Id,Subject="Material repair",Description="Stock material completion",Status="In Progress",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var order=new WorkOrder{Number="WO-MATERIAL",ServiceCaseId=serviceCase.Id,BranchId=seed.Warehouse.BranchId,OwnerUserId=seed.User.Id,Subject="Replace material",Description="Issue stocked replacement",ServiceAddress="Jakarta",Status="In Progress",ActualStart=new(2026,11,1,0,0,0,DateTimeKind.Utc),CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var line=new WorkOrderLineItem{WorkOrderId=order.Id,ProductId=seed.Product.Id,LineNumber=1,ItemType="Material",Status="In Progress",Description="Stocked replacement",Uom=seed.Product.DefaultUom,PlannedQuantity=2,UnitCost=999,PlannedCost=1998,ActualStart=order.ActualStart,CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        db.AddRange(expenseType,expenseSubtype,expense,new OperationalAccountMapping{Role="SERVICE_MATERIAL",FinanceAccountId=expense.Id},partner,serviceCase,order,line);await db.SaveChangesAsync();return(seed,selected,line);
    }
    private sealed class RejectMaterialAudit:SaveChangesInterceptor
    {public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default){if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Resource=="WORK_ORDER_LINE_ITEM"&&x.Entity.Action=="CHANGE_STATUS"))throw new InvalidOperationException("Injected material audit failure.");return ValueTask.FromResult(result);}}
}
