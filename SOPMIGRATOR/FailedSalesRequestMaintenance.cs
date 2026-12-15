using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPMIGRATOR;

public sealed record FailedSalesRequestMaintenanceResult(bool Changed,Guid RequestId,string Status,long Version);

public static class FailedSalesRequestMaintenance
{
    public static async Task<FailedSalesRequestMaintenanceResult> FinalizeAsync(ApplicationDbContext db,Guid requestId,Guid actorId,string reason,bool confirmed,CancellationToken token=default)
    {
        if(!confirmed || requestId==Guid.Empty || actorId==Guid.Empty || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is <8 or >400)
            throw new InvalidOperationException("Konfirmasi, request ID, actor administrator dan alasan 8–400 karakter wajib diisi.");
        await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,token);
        var actor=await db.Users.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==actorId&&!x.IsDeleted&&x.Status==UserStatuses.Active&&x.IsBuiltinAdmin,token)
            ??throw new InvalidOperationException("Actor harus administrator aktif bawaan aplikasi.");
        var request=await db.IdempotencyKeys.SingleOrDefaultAsync(x=>x.Id==requestId,token)
            ??throw new InvalidOperationException("Request tidak ditemukan.");
        if(request.OwnerType!=IntegrationOwnerTypes.ApiClient || request.Method!="POST" ||
            request.RequestPath is not "/api/v1/transactions/sales-orders" and not "/api/v1/transactions/sales-order" ||
            !Guid.TryParse(request.OwnerId,out var clientId) || !await db.ApiClients.AnyAsync(x=>x.Id==clientId,token))
            throw new InvalidOperationException("Pemulihan ini hanya untuk request create Sales Order milik API Client yang tersimpan.");
        if((request.Status is IdempotencyKeyStatuses.Completed or IdempotencyKeyStatuses.Failed) && request.CompletedAt.HasValue)
        {await transaction.CommitAsync(token);return new(false,request.Id,request.Status,request.Version);}
        if(request.Status!=IdempotencyKeyStatuses.InProgress || request.EntityId is not null || request.CompletedAt.HasValue ||
            request.CreatedAt>DateTime.UtcNow.AddHours(-1) || request.LastSeenAt>DateTime.UtcNow.AddHours(-1))
            throw new InvalidOperationException("Hanya request InProgress lebih dari satu jam tanpa hasil dokumen yang dapat dipulihkan.");
        if(await db.SalesOrders.IgnoreQueryFilters().AnyAsync(x=>x.IdempotencyKey==request.Key,token))
            throw new InvalidOperationException("Sales Order dengan key ini sudah ada; tidak ada status yang diubah.");
        var before=new {request.Status,request.ResponseStatusCode,request.CompletedAt,request.Version};
        var audit=new AuditService(db);var integration=new IntegrationApiService(db,new PermissionChecker(db),audit,null!);
        var response=JsonSerializer.Serialize(new {error="previous_request_failed",detail="The earlier request failed without a Sales Order. Submit a new Idempotency-Key."});
        await integration.CompleteIdempotencyKeyAsync(new(request.Id,500,response,false,PermissionResources.SalesOrder,null),token);
        var principal=new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,actor.Id.ToString()),new(ClaimTypes.Name,actor.UserName??actor.FullName)],"AdministratorMaintenance"));
        await audit.WriteAsync(principal,"FINALIZE_FAILED_SALES_REQUEST",PermissionResources.IntegrationApi,request.Id.ToString(),
            "Memulihkan request Sales Order gagal: "+reason.Trim(),before,new {request.Status,request.ResponseStatusCode,request.CompletedAt,request.Version},cancellationToken:token);
        await transaction.CommitAsync(token);return new(true,request.Id,request.Status,request.Version);
    }
}
