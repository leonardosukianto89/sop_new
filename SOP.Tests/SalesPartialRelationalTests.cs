using System.Data.Common;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Sales;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Sales;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Sales;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_PostgreSql_two_orders_share_one_quotation_with_pair_uniqueness()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var (quote,line)=await PartialQuotationAsync(db,seed);
            var service=PartialSales(db);var command=PartialCommand(seed,quote,line,2,"split-first");
            Assert.True((await service.CreateFromQuotationAsync(command,Principal(seed.User))).Succeeded);
            Assert.True((await service.CreateFromQuotationAsync(command with { Quantities=new Dictionary<Guid,decimal>{{line.Id,1}},IdempotencyKey="split-second" },Principal(seed.User))).Succeeded);
            Assert.Equal(2,await db.SalesOrders.CountAsync());Assert.Equal(2,await db.SalesOrderQuotations.CountAsync());Assert.Equal(3,await db.SalesOrderLines.SumAsync(x=>x.Quantity));
            var existing=await db.SalesOrderQuotations.AsNoTracking().FirstAsync();db.SalesOrderQuotations.Add(new SalesOrderQuotation { SalesOrderId=existing.SalesOrderId,QuotationId=quote.Id,LinkedBy=seed.User.Id });
            var conflict=await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());Assert.True(DatabaseFailure.IsUniqueViolation(conflict));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_PostgreSql_two_accounts_cannot_over_order_same_accepted_quantity()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var (quote,line)=await PartialQuotationAsync(db,seed);
            var other=new ApplicationUser { UserName="second-sales",Email="second-sales@example.test",FullName="Second sales",Status=UserStatuses.Active,IsBuiltinAdmin=true };db.Users.Add(other);await db.SaveChangesAsync();
            var gate=new PartialSourceReadBarrier();await using var first=SspRelationalTestDatabase.OpenExisting(db,gate);await using var second=SspRelationalTestDatabase.OpenExisting(db,gate);
            var command=PartialCommand(seed,quote,line,3,"compete-first");var results=await Task.WhenAll(PartialSales(first).CreateFromQuotationAsync(command,Principal(seed.User)),PartialSales(second).CreateFromQuotationAsync(command with { IdempotencyKey="compete-second" },Principal(other)));
            Assert.Single(results.Where(x=>x.Succeeded));db.ChangeTracker.Clear();Assert.Single(await db.SalesOrders.ToListAsync());Assert.Equal(3,await db.SalesOrderLines.SumAsync(x=>x.Quantity));Assert.Single(await db.SalesOrderQuotations.ToListAsync());
            var audit=await db.AuditLogs.SingleAsync(x=>x.Action=="CREATE_FROM_QUOTATION");Assert.Equal(results[0].Succeeded?seed.User.Id:other.Id,audit.ActorUserId);
            Assert.Equal(0,await db.StockBalances.SumAsync(x=>x.ReservedQuantity));Assert.Empty(await db.StockLedgerEntries.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_PostgreSql_identical_concurrent_retry_creates_one_header_line_link_and_audit()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var (quote,line)=await PartialQuotationAsync(db,seed);var gate=new PartialSourceReadBarrier();
            await using var first=SspRelationalTestDatabase.OpenExisting(db,gate);await using var second=SspRelationalTestDatabase.OpenExisting(db,gate);var command=PartialCommand(seed,quote,line,1,"same-key");
            var results=await Task.WhenAll(PartialSales(first).CreateFromQuotationAsync(command,Principal(seed.User)),PartialSales(second).CreateFromQuotationAsync(command,Principal(seed.User)));
            Assert.All(results,x=>Assert.True(x.Succeeded,string.Join(";",x.Errors??[])));Assert.Equal(results[0].Id,results[1].Id);db.ChangeTracker.Clear();
            Assert.Single(await db.SalesOrders.ToListAsync());Assert.Single(await db.SalesOrderLines.ToListAsync());Assert.Single(await db.SalesOrderQuotations.ToListAsync());Assert.Single(await db.AuditLogs.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_PostgreSql_audit_failure_rolls_back_order_lines_links_and_number()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var (quote,line)=await PartialQuotationAsync(db,seed);await using var failed=SspRelationalTestDatabase.OpenExisting(db,new RejectPartialSalesAudit());
            await Assert.ThrowsAsync<InvalidOperationException>(()=>PartialSales(failed).CreateFromQuotationAsync(PartialCommand(seed,quote,line,1,"audit-rollback"),Principal(seed.User)));
            db.ChangeTracker.Clear();Assert.Empty(await db.SalesOrders.ToListAsync());Assert.Empty(await db.SalesOrderLines.ToListAsync());Assert.Empty(await db.SalesOrderQuotations.ToListAsync());Assert.Empty(await db.AuditLogs.ToListAsync());
            var retry=await PartialSales(db).CreateFromQuotationAsync(PartialCommand(seed,quote,line,1,"audit-rollback"),Principal(seed.User));Assert.True(retry.Succeeded);Assert.Equal("SO0001",retry.Number);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_PostgreSql_api_read_failure_rolls_back_business_and_finalizes_failed_key()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var (quote,line)=await PartialQuotationAsync(db,seed);var integration=PartialIntegration(db);
            var reservationCommand=new IdempotencyReservationCommand(IntegrationOwnerTypes.ApiClient,Guid.NewGuid().ToString(),"failed-api-create","POST","/api/v1/transactions/sales-orders","BODY-HASH");var reserved=await integration.ReserveIdempotencyKeyAsync(reservationCommand);Assert.True(reserved.Succeeded);
            var reader=DispatchProxy.Create<IIntegrationTransactionReadService,PartialFailingReader>();
            var creator=WrapSalesPartial<IIntegrationTransactionCreateService>(db,new IntegrationTransactionCreateService(db,null!,null!,null!,PartialSales(db),null!,reader));
            var command=new IntegrationTransactionCreateCommand("sales-orders",reservationCommand.Key,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,null,
                QuotationId:quote.Id,OrderDate:DateTime.UtcNow.Date,Quantities:new Dictionary<Guid,decimal>{{line.Id,1}});
            var result=await creator.CreateAsync(command,Principal(seed.User));Assert.False(result.Succeeded);Assert.Equal(500,result.StatusCode);
            await integration.CompleteIdempotencyKeyAsync(new(reserved.Id!.Value,result.StatusCode,"{\"error\":\"transaction_failed\"}",false));var replay=await integration.ReserveIdempotencyKeyAsync(reservationCommand);Assert.True(replay.IsReplay);Assert.Equal(500,replay.ResponseStatusCode);
            Assert.Empty(await db.SalesOrders.ToListAsync());Assert.Empty(await db.SalesOrderLines.ToListAsync());Assert.Empty(await db.SalesOrderQuotations.ToListAsync());Assert.Empty(await db.AuditLogs.ToListAsync());
            var key=await db.IdempotencyKeys.SingleAsync();Assert.Equal(IdempotencyKeyStatuses.Failed,key.Status);Assert.NotNull(key.CompletedAt);
            var retry=await PartialSales(db).CreateFromQuotationAsync(PartialCommand(seed,quote,line,1,"after-read-rollback"),Principal(seed.User));Assert.True(retry.Succeeded);Assert.Equal("SO0001",retry.Number);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_partial_PostgreSql_concurrent_api_key_reservation_returns_pending_or_replay_without_500()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var gate=new PartialIdempotencySaveBarrier();await using var first=SspRelationalTestDatabase.OpenExisting(db,gate);await using var second=SspRelationalTestDatabase.OpenExisting(db,gate);
            var command=new IdempotencyReservationCommand(IntegrationOwnerTypes.ApiClient,Guid.NewGuid().ToString(),"api-race","POST","/api/v1/transactions/sales-orders","SAME-BODY");
            var results=await Task.WhenAll(PartialIntegration(first).ReserveIdempotencyKeyAsync(command),PartialIntegration(second).ReserveIdempotencyKeyAsync(command));var winner=Assert.Single(results.Where(x=>x.Succeeded));Assert.Equal("idempotency_in_progress",Assert.Single(results.Where(x=>!x.Succeeded)).ErrorCode);Assert.Single(await db.IdempotencyKeys.ToListAsync());
            await PartialIntegration(db).CompleteIdempotencyKeyAsync(new(winner.Id!.Value,201,"{\"id\":\"one-order\"}",true));var replay=await PartialIntegration(second).ReserveIdempotencyKeyAsync(command);Assert.True(replay.IsReplay);Assert.Equal(201,replay.ResponseStatusCode);
            Assert.Equal("idempotency_conflict",(await PartialIntegration(second).ReserveIdempotencyKeyAsync(command with { RequestPath="/api/v1/transactions/quotations" })).ErrorCode);Assert.Single(await db.IdempotencyKeys.ToListAsync());
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static ISalesOrderService PartialSales(ApplicationDbContext db)=>WrapSalesPartial<ISalesOrderService>(db,new SalesOrderService(db,new AllowAllPermissionChecker(),new TransactionNumberService(db),new AuditService(db)));
    private static IntegrationApiService PartialIntegration(ApplicationDbContext db)=>new(db,new AllowAllPermissionChecker(),new AuditService(db),null!);
    private static T WrapSalesPartial<T>(ApplicationDbContext db,T target) where T:class
    {
        var proxy=DispatchProxy.Create<T,AtomicDomainService<T>>();var adapter=(AtomicDomainService<T>)(object)proxy;adapter.Database=db;adapter.Target=target;return proxy;
    }
    private static CreateSalesOrderFromQuotationCommand PartialCommand(SeedState seed,Quotation quotation,QuotationLine line,decimal quantity,string key)=>new(quotation.Id,DateTime.UtcNow.Date,seed.Warehouse.Id,new Dictionary<Guid,decimal>{{line.Id,quantity}},"Partial test",key);
    private static async Task<(Quotation,QuotationLine)> PartialQuotationAsync(ApplicationDbContext db,SeedState seed)
    {
        var currency=await db.Currencies.SingleAsync();var partner=new BusinessPartner { Code="BP-PARTIAL",Name="Partial customer",PartnerType="Customer" };db.BusinessPartners.Add(partner);
        var opportunity=new Opportunity { Number="OP-PARTIAL",Title="Partial opportunity",BusinessPartnerId=partner.Id,CurrencyId=currency.Id,OwnerUserId=seed.User.Id,CreatedBy=seed.User.Id,ExpectedCloseDate=DateTime.UtcNow.AddDays(30) };db.Opportunities.Add(opportunity);
        var now=DateTime.UtcNow;var quote=new Quotation { Number="QT-PARTIAL",OpportunityId=opportunity.Id,CustomerId=partner.Id,CurrencyId=currency.Id,CreatedBy=seed.User.Id,
            Status=QuotationStatuses.Accepted,QuotationDate=now.Date,ValidUntil=now.Date.AddYears(1),Subtotal=300,TaxAmount=33,GrandTotal=333,
            SubmittedAt=now,SubmittedBy=seed.User.Id,ApprovedAt=now,ApprovedBy=seed.User.Id,AcceptedAt=now,AcceptedBy=seed.User.Id };
        var line=new QuotationLine { QuotationId=quote.Id,ProductId=seed.Product.Id,LineNumber=1,Description=seed.Product.Name,Quantity=3,AcceptedQuantity=3,BaseUnitPrice=100,UnitPrice=100,TaxPercent=11,TaxAmount=33,LineTotal=333 };db.Quotations.Add(quote);db.QuotationLines.Add(line);await db.SaveChangesAsync();return(quote,line);
    }
    private sealed class PartialSourceReadBarrier:DbCommandInterceptor
    {
        private int entered;private readonly TaskCompletionSource gate=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken token=default)
        {
            if(command.CommandText.Contains("SalesOrderLines")&&command.CommandText.Contains("GROUP BY"))
            { var n=Interlocked.Increment(ref entered);if(n==2)gate.TrySetResult();if(n<=2)await gate.Task.WaitAsync(TimeSpan.FromSeconds(20),token); }
            return result;
        }
    }
    private sealed class PartialIdempotencySaveBarrier:SaveChangesInterceptor
    {
        private int entered;private readonly TaskCompletionSource gate=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default)
        {
            if(data.Context!.ChangeTracker.Entries<IdempotencyKey>().Any(x=>x.State==EntityState.Added))
            {var n=Interlocked.Increment(ref entered);if(n==2)gate.TrySetResult();if(n<=2)await gate.Task.WaitAsync(TimeSpan.FromSeconds(20),token);}return result;
        }
    }
    private sealed class RejectPartialSalesAudit:SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default)
        {
            if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action=="CREATE_FROM_QUOTATION"))throw new InvalidOperationException("Simulated Sales Order audit failure");return ValueTask.FromResult(result);
        }
    }
    public class PartialFailingReader:DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method,object?[]? args)
        {
            if(method?.Name!=nameof(IIntegrationTransactionReadService.GetAsync))throw new NotSupportedException();return Task.FromException<IntegrationTransactionReadResult>(new InvalidOperationException("Simulated response read failure"));
        }
    }
}
