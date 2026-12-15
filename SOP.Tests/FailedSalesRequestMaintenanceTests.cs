using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;
using SOPMIGRATOR;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_maintenance_finalizes_only_stale_request_and_appends_one_admin_audit()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var request=await MaintenanceRequestAsync(db,seed,"stale-maintenance");
            var before=await db.AuditLogs.AsNoTracking().OrderByDescending(x=>x.Id).FirstAsync();var count=await db.AuditLogs.CountAsync();
            var result=await FailedSalesRequestMaintenance.FinalizeAsync(db,request.Id,seed.User.Id,"QA-085 prior failure without order",true);Assert.True(result.Changed);Assert.Equal("Failed",result.Status);Assert.Equal(2,result.Version);
            var audit=await db.AuditLogs.AsNoTracking().OrderByDescending(x=>x.Id).FirstAsync();Assert.Equal(seed.User.Id,audit.ActorUserId);Assert.Equal("FINALIZE_FAILED_SALES_REQUEST",audit.Action);Assert.Equal(before.EventHash,audit.PreviousHash);Assert.Matches("^[A-F0-9]{64}$",audit.EventHash!);
            var repeated=await FailedSalesRequestMaintenance.FinalizeAsync(db,request.Id,seed.User.Id,"QA-085 identical maintenance retry",true);Assert.False(repeated.Changed);Assert.Equal(count+1,await db.AuditLogs.CountAsync());
            var replay=await PartialIntegration(db).ReserveIdempotencyKeyAsync(new(request.OwnerType,request.OwnerId,request.Key,request.Method,request.RequestPath,request.RequestHash));Assert.True(replay.IsReplay);Assert.Equal(500,replay.ResponseStatusCode);Assert.NotNull((await db.IdempotencyKeys.SingleAsync()).CompletedAt);
            Assert.Empty(await db.SalesOrders.ToListAsync());Assert.Equal(10,await db.StockBalances.SumAsync(x=>x.OnHandQuantity));Assert.Empty(await db.StockLedgerEntries.ToListAsync());
        }
        finally {await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_maintenance_rejects_non_admin_fresh_request_existing_document_and_missing_confirmation()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var request=await MaintenanceRequestAsync(db,seed,"protected-maintenance");
            await Assert.ThrowsAsync<InvalidOperationException>(()=>FailedSalesRequestMaintenance.FinalizeAsync(db,request.Id,seed.User.Id,"Missing confirmation",false));
            seed.User.IsBuiltinAdmin=false;await db.SaveChangesAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>FailedSalesRequestMaintenance.FinalizeAsync(db,request.Id,seed.User.Id,"Denied actor request",true));seed.User.IsBuiltinAdmin=true;await db.SaveChangesAsync();
            var fresh=await MaintenanceRequestAsync(db,seed,"fresh-maintenance",DateTime.UtcNow);await Assert.ThrowsAsync<InvalidOperationException>(()=>FailedSalesRequestMaintenance.FinalizeAsync(db,fresh.Id,seed.User.Id,"Fresh request denied",true));
            var (quote,line)=await PartialQuotationAsync(db,seed);var created=await PartialSales(db).CreateFromQuotationAsync(PartialCommand(seed,quote,line,1,request.Key),Principal(seed.User));Assert.True(created.Succeeded);
            await Assert.ThrowsAsync<InvalidOperationException>(()=>FailedSalesRequestMaintenance.FinalizeAsync(db,request.Id,seed.User.Id,"Existing order denied",true));
            Assert.All(await db.IdempotencyKeys.AsNoTracking().ToListAsync(),x=>Assert.Equal("InProgress",x.Status));Assert.Empty(await db.AuditLogs.Where(x=>x.Action=="FINALIZE_FAILED_SALES_REQUEST").ToListAsync());Assert.Single(await db.SalesOrders.ToListAsync());
        }
        finally {await db.Database.EnsureDeletedAsync();}
    }

    [ScratchDatabaseFact]
    [Trait("Category","Relational")]
    public async Task Sales_maintenance_audit_failure_rolls_back_status_and_retry_finishes_once()
    {
        await using var db=SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var seed=await ReservationSeedAsync(db);var request=await MaintenanceRequestAsync(db,seed,"rollback-maintenance");await using var failed=SspRelationalTestDatabase.OpenExisting(db,new RejectMaintenanceAudit());
            await Assert.ThrowsAsync<InvalidOperationException>(()=>FailedSalesRequestMaintenance.FinalizeAsync(failed,request.Id,seed.User.Id,"Simulated failed audit",true));
            var unchanged=await db.IdempotencyKeys.AsNoTracking().SingleAsync();Assert.Equal("InProgress",unchanged.Status);Assert.Equal(1,unchanged.Version);Assert.Null(unchanged.CompletedAt);Assert.Empty(await db.AuditLogs.Where(x=>x.Action=="FINALIZE_FAILED_SALES_REQUEST").ToListAsync());
            Assert.True((await FailedSalesRequestMaintenance.FinalizeAsync(db,request.Id,seed.User.Id,"Retry after audit failure",true)).Changed);Assert.Single(await db.AuditLogs.Where(x=>x.Action=="FINALIZE_FAILED_SALES_REQUEST").ToListAsync());
        }
        finally {await db.Database.EnsureDeletedAsync();}
    }

    private static async Task<IdempotencyKey> MaintenanceRequestAsync(ApplicationDbContext db,SeedState seed,string key,DateTime? createdAt=null)
    {
        var suffix=Guid.NewGuid().ToString("N");var roleName="Maintenance "+suffix;
        var role=new ApplicationRole {Code="OPS"+suffix[..8],Name=roleName,NormalizedName=roleName.ToUpperInvariant()};db.Roles.Add(role);await db.SaveChangesAsync();
        var client=await PartialIntegration(db).CreateApiClientAsync(new CreateApiClientCommand("Maintenance fixture",role.Id,["api:v1"],DateTime.UtcNow.AddDays(-1),DateTime.UtcNow.AddDays(30),60,1048576),Principal(seed.User));Assert.True(client.Succeeded,string.Join(";",client.Errors??[]));
        var request=new IdempotencyKey {OwnerType=IntegrationOwnerTypes.ApiClient,OwnerId=client.Id!.Value.ToString(),Key=key,Method="POST",RequestPath="/api/v1/transactions/sales-orders",RequestHash="PUBLIC-FIXTURE-HASH",Status="InProgress",CreatedAt=createdAt??DateTime.UtcNow.AddDays(-2),LastSeenAt=createdAt??DateTime.UtcNow.AddDays(-2),ExpiresAt=DateTime.UtcNow.AddDays(1)};db.IdempotencyKeys.Add(request);await db.SaveChangesAsync();return request;
    }
    private sealed class RejectMaintenanceAudit:SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken token=default)
        {
            if(data.Context!.ChangeTracker.Entries<AuditLog>().Any(x=>x.State==EntityState.Added&&x.Entity.Action=="FINALIZE_FAILED_SALES_REQUEST"))throw new InvalidOperationException("Simulated maintenance audit failure");return ValueTask.FromResult(result);
        }
    }
}
