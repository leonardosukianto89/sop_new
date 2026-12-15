using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using SOPDB.Services;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Transfer_create_ignores_empty_rows_but_rejects_quantity_without_product(bool partialExtraRow)
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db,false);
        if (!partialExtraRow)
        {
            db.InventoryTransfers.Add(new SOPMODEL.Entities.Inventory.InventoryTransfer
            { Number="TR00001", SourceWarehouseId=seed.Warehouse.Id, DestinationWarehouseId=seed.DestinationWarehouse.Id,
                TransferDate=new(2026,10,31), Status="Draft" });
            db.TransactionSequences.Add(new SOPMODEL.Entities.TransactionSequence
            { DocumentType="INVENTORY_TRANSFER", Prefix="TR", NumericLength=5, NextNumber=1 });
            await db.SaveChangesAsync();
        }
        seed.User.IsBuiltinAdmin = true; await db.SaveChangesAsync();
        var page=new SOP.Pages.Inventory.CreateModel(db,new AllowAllPermissionChecker(),new TransactionNumberService(db),new MasterCodeService(db),new AuditService(db),new SOPDB.Inventory.InventoryReservationService(db,new AllowAllPermissionChecker(),new TransactionNumberService(db),new AuditService(db)), Service(db),new SOPDB.Inventory.InventoryCountGuidanceService(db,new AllowAllPermissionChecker()))
        {
            Type="transfer",PageContext=new PageContext {HttpContext=new DefaultHttpContext {User=Principal(seed.User)}},
            TempData=new TempDataDictionary(new DefaultHttpContext(),new EmptyInventoryTemp()),
            Input=new() {WarehouseId=seed.Warehouse.Id,DestinationWarehouseId=seed.DestinationWarehouse.Id,DocumentDate=new(2026,10,31),
                Lines=[new() {ProductId=seed.Product.Id,Quantity=1},new() {Quantity=partialExtraRow?2:0},new()]}
        };
        var result=await page.OnPostAsync();
        if(partialExtraRow)
        {
            Assert.IsType<PageResult>(result);Assert.False(page.ModelState.IsValid);Assert.Empty(await db.InventoryTransfers.ToListAsync());
        }
        else
        {
            Assert.IsType<RedirectToPageResult>(result);Assert.Equal(2,await db.InventoryTransfers.CountAsync());
            Assert.True(await db.InventoryTransfers.AnyAsync(x=>x.Number=="TR00002"));
            var line=await db.InventoryTransferLines.SingleAsync();Assert.Equal(seed.Product.Id,line.ProductId);Assert.Equal(1,line.RequestedQuantity);
        }
    }
    [Fact]
    public async Task Add_transfer_line_persists_quantity_and_rejects_zero()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        var transfer = SeedTransfer(db, seed, "Draft", version: 1);
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext { User = Principal(seed.User) };
        SOP.Pages.Inventory.AddLineModel Page(decimal quantity) => new(db, new AllowAllPermissionChecker(), new AuditService(db))
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new EmptyInventoryTemp()),
            ParentType = "transfer",
            ParentId = transfer.Id,
            Input = new() { ProductId = seed.Product.Id, Quantity = quantity }
        };
        var invalid = Page(0m);
        Assert.IsType<PageResult>(await invalid.OnPostAsync());
        Assert.False(invalid.ModelState.IsValid);
        Assert.Empty(await db.InventoryTransferLines.ToListAsync());
        Assert.IsType<RedirectToPageResult>(await Page(2m).OnPostAsync());
        var line = await db.InventoryTransferLines.AsNoTracking().SingleAsync();
        Assert.Equal(transfer.Id, line.InventoryTransferId);
        Assert.Equal(seed.Product.Id, line.ProductId);
        Assert.Equal(2m, line.RequestedQuantity);
        await db.Entry(transfer).ReloadAsync();
        Assert.Equal(seed.Warehouse.Id, transfer.SourceWarehouseId);
        Assert.Equal(seed.DestinationWarehouse.Id, transfer.DestinationWarehouseId);
    }

    [Fact]
    public async Task Adjustment_requires_reason_and_saves_a_line_on_the_valid_draft()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        seed.User.IsBuiltinAdmin = true;
        await db.SaveChangesAsync();
        var actor = Principal(seed.User);
        var invalid = await Service(db).CreateDraftAsync(new(
            "adjustment", seed.Warehouse.Id, null, null, new(2026, 8, 1), null,
            "Spot", "Snapshot", false, [new(seed.Product.Id, 7m, 0m)], Guid.NewGuid()), actor);
        Assert.False(invalid.Succeeded);
        Assert.Contains(invalid.Errors ?? [], error => error.Contains("Adjustment reason"));
        Assert.Empty(await db.InventoryAdjustments.ToListAsync());

        var reason = SeedReason(db, "Decrease", true);
        var adjustment = SeedAdjustment(db, seed, reason, "Draft", version: 1);
        SeedBalance(db, seed, onHand: 10m);
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext { User = actor };
        var page = new SOP.Pages.Inventory.AddLineModel(db, new AllowAllPermissionChecker(), new AuditService(db))
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new EmptyInventoryTemp()),
            ParentType = "adjustment",
            ParentId = adjustment.Id,
            Input = new() { ProductId = seed.Product.Id, Quantity = 7m }
        };
        Assert.IsType<RedirectToPageResult>(await page.OnPostAsync());
        var line = await db.InventoryAdjustmentLines.AsNoTracking().SingleAsync();
        Assert.Equal(adjustment.Id, line.InventoryAdjustmentId);
        Assert.Equal(seed.Product.Id, line.ProductId);
        Assert.Equal(10m, line.SystemQuantity);
        Assert.Equal(7m, line.AdjustedQuantity);
    }

    private sealed class EmptyInventoryTemp:ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();
        public void SaveTempData(HttpContext context,IDictionary<string,object> values){}
    }
}
