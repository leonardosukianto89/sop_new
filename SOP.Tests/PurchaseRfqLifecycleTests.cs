using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Purchasing;
using SOPAPPLICATION.Workflow;
using SOPDB.Persistence;
using SOPDB.Purchasing;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Workflow;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;

namespace SOP.Tests;

public sealed partial class PurchasingServiceTests
{
    [Fact]
    public void Rfq_bid_page_exposes_a_single_get_handler()
    {
        Assert.Single(typeof(SOP.Pages.Purchasing.Rfqs.BidModel).GetMethods(), method => method.Name == "OnGetAsync");
    }

    [Fact]
    public async Task Rfq_two_requests_two_currencies_approval_and_split_orders_preserve_award_and_source_quantities()
    {
        await using var db=CreateDatabase();await VerifyRfqLifecycleAsync(db);
    }

    [Fact]
    public async Task Rfq_item_awards_create_supplier_specific_orders_and_charge_each_freight_once()
    {
        await using var db = CreateDatabase();
        await VerifyRfqLifecycleAsync(db, splitAwards: true);
    }

    internal static ServiceProvider RfqServices(ApplicationDbContext db)
    {
        var services=new ServiceCollection();services.AddSingleton(db);services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddScoped<IPermissionChecker,PermissionChecker>();services.AddScoped<AuditService>();services.AddScoped<MasterCodeService>();services.AddScoped<TransactionNumberService>();
        services.AddScoped<DocumentWorkflowBridge>();services.AddScoped<IWorkflowConfigurationService,WorkflowConfigurationService>();
        services.AddAtomicDomain<ISupplierQualificationService,SupplierQualificationService>();services.AddAtomicDomain<IWorkflowRuntimeService,WorkflowRuntimeService>();
        services.AddAtomicDomain<IPurchasingService,PurchasingService>();services.AddAtomicDomain<IPurchaseRfqService,PurchaseRfqService>();
        return services.BuildServiceProvider();
    }

    internal static async Task VerifyRfqLifecycleAsync(ApplicationDbContext db,
        Func<IServiceProvider,ApplicationDbContext,PurchaseRfq,System.Security.Claims.ClaimsPrincipal,IReadOnlyList<PurchaseRequestLine>,Task>? afterAward=null, bool splitAwards=false)
    {
        var seed=await SeedAsync(db);var admin=await db.Users.SingleAsync(x=>x.IsBuiltinAdmin);var user=SupplierQualificationTestSupport.Principal(admin);
        var today=await BusinessDateClock.CompanyTodayAsync(db);
        var supplier2=new BusinessPartner {Code="BP0002",Name="RFQ supplier two",PartnerType="Supplier",BranchId=seed.Branch.Id};
        var category=new UomCategory {Code="RFQ-COUNT",Name="Count"};
        var piece=new UnitOfMeasure {Code="PCS",Name="Piece",Symbol="pc",UomCategoryId=category.Id,DecimalPrecision=0,IsReferenceUom=true};
        var box=new UnitOfMeasure {Code="BOX",Name="Box of ten",Symbol="box",UomCategoryId=category.Id,DecimalPrecision=0};
        var dollar=new Currency {Code="RFQ-USD",CurrencyCode="USD",IsoCode="USD",IsoNumericCode="840",Name="US Dollar",Symbol="$",MinorUnitDigits=2,
            RoundingIncrement=.01m,IsIsoCurrency=true,IsPurchaseEnabled=true,IsSalesEnabled=true,CreatedBy=admin.Id,UpdatedBy=admin.Id};
        var rate=new ExchangeRate {CurrencyId=dollar.Id,BaseCurrencyId=seed.Currency.Id,RateDate=today,Rate=16000,IsCurrent=true,CurrentKey="RFQ-USD-IDR",CreatedBy=admin.Id};
        db.AddRange(supplier2,category,piece,box,dollar,rate);
        db.ProductUoms.AddRange(new ProductUom {ProductId=seed.Product.Id,UnitOfMeasureId=piece.Id,IsBaseUom=true,IsPurchaseUom=true,ConversionFactorToBase=1,EffectiveFrom=DateTime.UtcNow.AddDays(-30)},
            new ProductUom {ProductId=seed.Product.Id,UnitOfMeasureId=box.Id,IsPurchaseUom=true,ConversionFactorToBase=10,EffectiveFrom=DateTime.UtcNow.AddDays(-30)});
        var requests=new List<PurchaseRequest>();var sources=new List<PurchaseRequestLine>();
        for(var index=1;index<=2;index++)
        {
            var request=new PurchaseRequest{Number="RFQ-PR-"+index,BranchId=seed.Branch.Id,DepartmentId=seed.Department.Id,WarehouseId=seed.Warehouse.Id,CurrencyId=seed.Currency.Id,
                RequestDate=today,RequiredDate=today.AddDays(14),RequesterUserId=seed.User.Id,SourceType="Manual",Status="Approved",EstimatedTotal=150000,CreatedBy=admin.Id,UpdatedBy=admin.Id};
            var line=new PurchaseRequestLine{PurchaseRequestId=request.Id,LineNumber=1,ProductId=seed.Product.Id,NeedType="Stock",Uom="PCS",RequestedQuantity=10,
                EstimatedUnitPrice=15000,RequiredDate=request.RequiredDate,CreatedBy=admin.Id};
            requests.Add(request);sources.Add(line);db.AddRange(request,line);
        }
        await db.SaveChangesAsync();await SupplierQualificationTestSupport.PrepareDefaultAsync(db);
        await using var provider=RfqServices(db);using var scope=provider.CreateScope();var sp=scope.ServiceProvider;
        var configuration=sp.GetRequiredService<IWorkflowConfigurationService>();
        var createdWorkflow=await configuration.CreateAsync(user,new("RFQ supplier selection",PermissionResources.PurchaseRfq,"SUBMIT",null,"{}",null,null,false,
            [new("Procurement approval","{}","User",admin.Id.ToString(),"AnyOne",null,null,null,null,null,null,false)]));
        Assert.True(createdWorkflow.Succeeded,createdWorkflow.Error);
        var tested=await configuration.MoveToTestAsync(user,createdWorkflow.VersionId!.Value,createdWorkflow.Version!.Value);Assert.True(tested.Succeeded,tested.Error);
        Assert.True((await configuration.PublishAsync(user,tested.VersionId!.Value,tested.Version!.Value)).Succeeded);
        var rfqs=sp.GetRequiredService<IPurchaseRfqService>();
        var create=new CreatePurchaseRfqCommand("Two PR sourcing",today,today.AddDays(7),sources.Select(x=>new RfqSourceQuantity(x.Id,10,x.Version)).ToArray(),[seed.Supplier.Id,supplier2.Id],null,"create-rfq");
        var created=await rfqs.CreateAsync(create,user);Assert.True(created.Succeeded,string.Join("; ",created.Errors??[]));
        Assert.Equal(created.Id,(await rfqs.CreateAsync(create,user)).Id);Assert.Equal(1,await db.PurchaseRfqs.CountAsync());
        var rfq=await db.PurchaseRfqs.SingleAsync();var lines=await db.PurchaseRfqLines.OrderBy(x=>x.LineNumber).ToListAsync();
        Assert.Equal(2,lines.Count);Assert.All(sources,x=>Assert.Equal(0,x.SourcedQuantity));
        var issued=await rfqs.IssueAsync(new(rfq.Id,rfq.Version,"issue-rfq"),user);Assert.True(issued.Succeeded,string.Join("; ",issued.Errors??[]));
        var firstBidCommand=new RecordSupplierBidCommand(rfq.Id,seed.Supplier.Id,"IDR-OFFER",seed.Currency.Id,today,today.AddDays(30),seed.PaymentTerm.Id,5,1000,[],
            lines.Select(x=>new SupplierBidLineInput(x.Id,piece.Id,10,15000,0,5,null)).ToArray(),null,rfq.Version,"bid-idr");
        var firstBid=await rfqs.RecordBidAsync(firstBidCommand,user);Assert.True(firstBid.Succeeded,string.Join("; ",firstBid.Errors??[]));
        var dollarCommand=new RecordSupplierBidCommand(rfq.Id,supplier2.Id,"USD-OFFER",dollar.Id,today,today.AddDays(30),seed.PaymentTerm.Id,2,.1m,[],
            lines.Select(x=>new SupplierBidLineInput(x.Id,box.Id,1,10,0,2,null)).ToArray(),null,rfq.Version,"bid-usd");
        var secondBid=await rfqs.RecordBidAsync(dollarCommand,user);Assert.True(secondBid.Succeeded,string.Join("; ",secondBid.Errors??[]));
        Assert.Equal(secondBid.Id,(await rfqs.RecordBidAsync(dollarCommand,user)).Id);Assert.Equal(2,await db.SupplierBids.CountAsync());
        var compared=await rfqs.CompareAsync(rfq.Id,user);Assert.Equal(firstBid.Id,compared.LowestComparableBidId);Assert.All(compared.Bids,x=>Assert.True(x.Comparable));
        Assert.Equal(321600,compared.Bids.Single(x=>x.BidId==secondBid.Id).TotalBaseAmount);
        var selection=await rfqs.SelectBidAsync(new(rfq.Id,secondBid.Id!.Value,rfq.Version,"Faster delivery is worth the higher normalized cost.","select-usd", splitAwards ? [new(lines[0].Id, firstBid.Id!.Value, "Lowest price"), new(lines[1].Id, secondBid.Id!.Value, "Fast delivery")] : null),user);
        Assert.True(selection.Succeeded,string.Join("; ",selection.Errors??[]));Assert.Equal("PendingApproval",rfq.Status);
        var workflow=await db.WorkflowInstances.SingleAsync(x=>x.Resource==PermissionResources.PurchaseRfq&&x.EntityId==rfq.Id);
        var approvalCommand=new DecideRfqCommand(rfq.Id,rfq.Version,workflow.Version,"Approved","Approved delivery tradeoff","approve-rfq");
        var approved=await rfqs.DecideAsync(approvalCommand,user);
        Assert.True(approved.Succeeded,string.Join("; ",approved.Errors??[]));Assert.Equal("Awarded",rfq.Status);
        var repeatedApproval=await rfqs.DecideAsync(approvalCommand,user);Assert.True(repeatedApproval.Succeeded,string.Join("; ",repeatedApproval.Errors??[]));
        if (splitAwards)
        {
            var context = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = user, RequestServices = sp };
            var page = new SOP.Pages.Purchasing.Rfqs.OverviewModel(db, sp.GetRequiredService<IPermissionChecker>(), rfqs, sp.GetRequiredService<AuditService>())
            { Id = rfq.Id, PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext { HttpContext = context } };
            Assert.IsType<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>(await page.OnGetAsync());
            Assert.Equal(2, page.Awards.Count);
            Assert.Single(page.OrderLines);
            Assert.Equal(page.OrderBidId, page.AwardBid(lines.Single(x => x.PurchaseRequestLineId == page.OrderLines[0].SourceId).Id));
            var detail = new SOP.Pages.Purchasing.Rfqs.BidModel(db, sp.GetRequiredService<IPermissionChecker>(), rfqs, sp.GetRequiredService<AuditService>())
            { Id = rfq.Id, SupplierBidId = firstBid.Id!.Value, PageContext = new Microsoft.AspNetCore.Mvc.RazorPages.PageContext { HttpContext = context } };
            Assert.IsType<Microsoft.AspNetCore.Mvc.RazorPages.PageResult>(await detail.OnGetAsync());
            Assert.Equal(2, detail.Bid.Comparison.Lines.Count);
            detail.SupplierBidId = Guid.NewGuid();
            Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await detail.OnGetAsync());
            var mixed = await rfqs.CreateOrderAsync(new(rfq.Id, rfq.Version, today, today.AddDays(10),
                sources.Select(x => new RfqSourceQuantity(x.Id, 10, x.Version)).ToArray(), "mixed-suppliers"), user);
            Assert.False(mixed.Succeeded);
            Assert.Empty(await db.PurchaseOrders.ToListAsync());
            var left = sources.Single(x => x.Id == lines[0].PurchaseRequestLineId);
            var right = sources.Single(x => x.Id == lines[1].PurchaseRequestLineId);
            async Task<PurchaseRfqResult> Order(PurchaseRequestLine source, decimal qty, string key)
                => await rfqs.CreateOrderAsync(new(rfq.Id, rfq.Version, today, today.AddDays(10), [new(source.Id, qty, source.Version)], key), user);
            var part = await Order(left, 4, "split-first");
            Assert.True(part.Succeeded, string.Join("; ", part.Errors ?? []));
            var retry = await Order(left, 6, "split-rest");
            Assert.True(retry.Succeeded, string.Join("; ", retry.Errors ?? []));
            var last = await Order(right, 10, "split-other");
            Assert.True(last.Succeeded, string.Join("; ", last.Errors ?? []));
            Assert.Equal("Completed", rfq.Status);
            var orders = await db.PurchaseOrders.ToListAsync();
            Assert.Equal(1000m, orders.Where(x => x.SupplierId == seed.Supplier.Id).Sum(x => x.FreightAmount));
            Assert.Equal(.1m, orders.Single(x => x.SupplierId == supplier2.Id).FreightAmount);
            Assert.Equal(151000m, orders.Where(x => x.SupplierId == seed.Supplier.Id).Sum(x => x.TotalAmount));
            Assert.Equal(10.1m, orders.Single(x => x.SupplierId == supplier2.Id).TotalAmount);
            Assert.All(sources, x => Assert.Equal(10m, x.SourcedQuantity));
            Assert.Empty(await db.StockLedgerEntries.ToListAsync());
            return;
        }
        if(afterAward is not null){await afterAward(sp,db,rfq,user,sources);return;}
        var firstSource=sources[0];var secondSource=sources[1];
        var firstCommand=new CreateRfqOrderCommand(rfq.Id,rfq.Version,today,today.AddDays(10),[new(firstSource.Id,4,firstSource.Version)],"rfq-po-first");
        var firstOrder=await rfqs.CreateOrderAsync(firstCommand,user);Assert.True(firstOrder.Succeeded,string.Join("; ",firstOrder.Errors??[]));
        var po=await db.PurchaseOrders.SingleAsync(x=>x.Id==firstOrder.Id);Assert.Equal(dollar.Id,po.CurrencyId);Assert.Equal(supplier2.Id,po.SupplierId);Assert.Equal(16000,po.ExchangeRateSnapshot);Assert.Equal(4.1m,po.TotalAmount);
        Assert.Equal("PartiallyOrdered",rfq.Status);Assert.Equal(4,firstSource.SourcedQuantity);Assert.Equal(0,secondSource.SourcedQuantity);
        Assert.Equal(firstOrder.Id,(await rfqs.CreateOrderAsync(firstCommand,user)).Id);Assert.Equal(1,await db.PurchaseOrders.CountAsync());
        var remaining=new CreateRfqOrderCommand(rfq.Id,rfq.Version,today,today.AddDays(10),[new(firstSource.Id,6,firstSource.Version),new(secondSource.Id,10,secondSource.Version)],"rfq-po-final");
        var finalOrder=await rfqs.CreateOrderAsync(remaining,user);Assert.True(finalOrder.Succeeded,string.Join("; ",finalOrder.Errors??[]));
        Assert.Equal("Completed",rfq.Status);Assert.Equal(2,await db.PurchaseOrders.CountAsync());Assert.Equal(3,await db.PurchaseRequestPurchaseOrders.CountAsync());
        Assert.All(await db.PurchaseRequestLines.ToListAsync(),x=>Assert.Equal(10,x.SourcedQuantity));Assert.All(await db.PurchaseRequests.ToListAsync(),x=>Assert.Equal("FullySourced",x.Status));
        Assert.Equal(20.1m,await db.PurchaseOrders.SumAsync(x=>x.TotalAmount));Assert.Equal(.1m,await db.PurchaseOrders.SumAsync(x=>x.FreightAmount));
        Assert.All(await db.PurchaseOrderLines.ToListAsync(),x=>Assert.Equal(1,x.UnitPrice));
        Assert.Equal(2,await db.RfqPurchaseOrderLinks.CountAsync());Assert.Equal(1,await db.PurchaseRfqDecisions.CountAsync(x=>x.Action=="RFQ_APPROVE"));
        var impossible=await rfqs.CreateOrderAsync(new(rfq.Id,rfq.Version,today,today.AddDays(10),[new(firstSource.Id,1,firstSource.Version)],"over-order"),user);
        Assert.False(impossible.Succeeded);Assert.Equal(2,await db.PurchaseOrders.CountAsync());
        Assert.Empty(await db.StockLedgerEntries.IgnoreQueryFilters().ToListAsync());Assert.Empty(await db.JournalEntries.IgnoreQueryFilters().ToListAsync());
        var old=await db.SupplierBids.FirstAsync();old.TotalAmount+=1;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
    }
}

public sealed class PurchaseRfqRelationalTests
{
    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Competing_accounts_cannot_order_the_same_awarded_source_quantity_twice()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            await PurchasingServiceTests.VerifyRfqLifecycleAsync(db,async (_,context,rfq,user,sources)=>
            {
                var other=SupplierQualificationTestSupport.Person("rfq.competing-admin",true);context.Users.Add(other);await context.SaveChangesAsync();
                var second=SupplierQualificationTestSupport.Principal(other);var source=sources[0];
                async Task<PurchaseRfqResult> Order(System.Security.Claims.ClaimsPrincipal actor,string key)
                {
                    await using var connection=SspRelationalTestDatabase.OpenExisting(context);
                    await using var provider=PurchasingServiceTests.RfqServices(connection);using var scope=provider.CreateScope();
                    return await scope.ServiceProvider.GetRequiredService<IPurchaseRfqService>().CreateOrderAsync(new(rfq.Id,rfq.Version,
                        await BusinessDateClock.CompanyTodayAsync(connection),(await BusinessDateClock.CompanyTodayAsync(connection)).AddDays(7),[new(source.Id,10,source.Version)],key),actor);
                }
                var results=await Task.WhenAll(Order(user,"competing-first"),Order(second,"competing-second"));
                Assert.Single(results.Where(x=>x.Succeeded));Assert.Single(results.Where(x=>!x.Succeeded));
                Assert.Equal(1,await context.PurchaseOrders.CountAsync());Assert.Equal(1,await context.RfqPurchaseOrderLinks.CountAsync());
                Assert.Equal(10,await context.PurchaseRequestLines.AsNoTracking().Where(x=>x.Id==source.Id).Select(x=>x.SourcedQuantity).SingleAsync());
                Assert.Equal(10,await context.PurchaseRfqLines.AsNoTracking().Where(x=>x.PurchaseRequestLineId==source.Id).Select(x=>x.OrderedQuantity).SingleAsync());
            });
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Concurrent_retries_return_one_purchase_order_and_one_freight_charge()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            await PurchasingServiceTests.VerifyRfqLifecycleAsync(db,async (_,context,rfq,user,sources)=>
            {
                var source=sources[0];var today=await BusinessDateClock.CompanyTodayAsync(context);
                var command=new CreateRfqOrderCommand(rfq.Id,rfq.Version,today,today.AddDays(7),[new(source.Id,4,source.Version)],"concurrent-same-order");
                async Task<PurchaseRfqResult> Order()
                {
                    await using var connection=SspRelationalTestDatabase.OpenExisting(context);
                    await using var provider=PurchasingServiceTests.RfqServices(connection);using var scope=provider.CreateScope();
                    return await scope.ServiceProvider.GetRequiredService<IPurchaseRfqService>().CreateOrderAsync(command,user);
                }
                var results=await Task.WhenAll(Order(),Order());Assert.All(results,x=>Assert.True(x.Succeeded,string.Join("; ",x.Errors??[])));
                Assert.Equal(results[0].Id,results[1].Id);Assert.Equal(1,await context.PurchaseOrders.CountAsync());
                Assert.Equal(.1m,await context.PurchaseOrders.SumAsync(x=>x.FreightAmount));Assert.Equal(1,await context.RfqPurchaseOrderLinks.CountAsync());
            });
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }
    [ScratchDatabaseFact,Trait("Category","Relational")]
    public async Task Native_rfq_award_and_multi_request_split_order_preserve_source_balances_and_immutable_responses()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try{await PurchasingServiceTests.VerifyRfqLifecycleAsync(db);}finally{await db.Database.EnsureDeletedAsync();}
    }
}
