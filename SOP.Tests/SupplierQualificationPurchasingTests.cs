using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Purchasing;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Fact]
    public async Task Purchase_order_create_and_approve_enforce_blacklist_and_current_qualification()
    {
        await using var db=CreateDatabase();await VerifyQualificationGuardAsync(db);
    }

    internal static async Task VerifyQualificationGuardAsync(ApplicationDbContext db)
    {
        var seed=await CreateDraftOrderAsync(db);var service=Service(db);var principal=Principal(seed.User);
        var supplier=await db.BusinessPartners.SingleAsync(x=>x.Id==seed.Order.SupplierId);
        var source=await db.PurchaseRequests.SingleAsync();
        var request=new PurchaseRequest{Number="PRQ-ELIGIBILITY",RequestDate=source.RequestDate,RequiredDate=source.RequiredDate,
            RequesterUserId=seed.User.Id,BranchId=source.BranchId,DepartmentId=source.DepartmentId,WarehouseId=source.WarehouseId,
            CurrencyId=source.CurrencyId,EstimatedTotal=100,Status="Approved",SourceType="Manual",CreatedBy=seed.User.Id,UpdatedBy=seed.User.Id};
        var line=new PurchaseRequestLine{PurchaseRequestId=request.Id,LineNumber=1,ProductId=seed.OrderLine.ProductId,NeedType="Stock",Uom="PCS",
            RequestedQuantity=1,EstimatedUnitPrice=100,RequiredDate=request.RequiredDate,CreatedBy=seed.User.Id};
        db.AddRange(request,line);supplier.IsBlacklisted=true;supplier.BlacklistReason="QA procurement hold";await db.SaveChangesAsync();
        var blockedCreate=await service.CreatePurchaseOrderFromRequestAsync(new(request.Id,supplier.Id,null,seed.Order.OrderDate,seed.Order.RequiredDate,1,0,null,"blocked-po",[new(line.Id,1,100,0,0,null)]),principal);
        Assert.False(blockedCreate.Succeeded);Assert.Contains(blockedCreate.Errors??[],x=>x.Contains("blocked",StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1,await db.PurchaseOrders.CountAsync());Assert.Equal(0,line.SourcedQuantity);
        var blockedApproval=await service.ApprovePurchaseOrderAsync(seed.Order.Id,seed.Order.Version,principal);Assert.False(blockedApproval.Succeeded);
        Assert.Equal("Draft",seed.Order.Status);
        supplier.IsBlacklisted=false;supplier.BlacklistReason=null;await db.SaveChangesAsync();
        await using var provider=SupplierQualificationTestSupport.Services(db);using var scope=provider.CreateScope();
        var admin=await db.Users.SingleAsync(x=>x.IsBuiltinAdmin);var adminUser=SupplierQualificationTestSupport.Principal(admin);
        admin.DefaultBranchId = seed.Order.BranchId;
        admin.DefaultCompanyId = seed.Order.CompanyId;
        await db.SaveChangesAsync();
        var qualification=scope.ServiceProvider.GetRequiredService<ISupplierQualificationService>();
        var state=await db.SupplierQualifications.SingleAsync(x=>x.SupplierId==supplier.Id);
        Assert.True((await qualification.SuspendAsync(new(supplier.Id,state.Version,"QA qualification hold","po-suspend"),adminUser)).Succeeded);
        var heldApproval=await service.ApprovePurchaseOrderAsync(seed.Order.Id,seed.Order.Version,principal);Assert.False(heldApproval.Succeeded);
        Assert.Contains(heldApproval.Errors??[],x=>x.Contains("suspended",StringComparison.OrdinalIgnoreCase));
        var today=await BusinessDateClock.CompanyTodayAsync(db);
        var created=await qualification.CreateReviewAsync(new(supplier.Id,today.AddYears(-1),today.AddYears(1),state.Version,"po-renew"),adminUser);Assert.True(created.Succeeded,string.Join("; ",created.Errors??[]));
        var review=await db.SupplierQualificationReviews.SingleAsync(x=>x.Id==created.Id);
        Assert.True((await qualification.SubmitAsync(new(review.Id,review.Version,"po-renew-submit"),adminUser)).Succeeded);
        var workflow=await db.WorkflowInstances.SingleAsync(x=>x.EntityId==review.Id&&x.Status=="Running");
        Assert.True((await qualification.DecideAsync(new(review.Id,review.Version,"Approved","QA renewal","po-renew-approve",workflow.Version),adminUser)).Succeeded);
        var approved=await service.ApprovePurchaseOrderAsync(seed.Order.Id,seed.Order.Version,principal);Assert.True(approved.Succeeded,string.Join("; ",approved.Errors??[]));
        Assert.Equal("Approved",seed.Order.Status);
        Assert.Empty(await db.StockLedgerEntries.IgnoreQueryFilters().ToListAsync());Assert.Empty(await db.JournalEntries.IgnoreQueryFilters().ToListAsync());
    }
}
