using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SOP.Realtime;
using SOPAPPLICATION.Realtime;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class RealtimeBroadcastPrivacyTests
{
    [Theory]
    [InlineData("allowed")]
    [InlineData("revoked")]
    [InlineData("disabled")]
    [InlineData("missing_record")]
    [InlineData("api_identity")]
    public async Task Socket_peers_receive_only_authorized_invalidation_never_raw_field_values(string mode)
    {
        var services=new ServiceCollection();var database=Guid.NewGuid().ToString();
        services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase(database));
        services.AddScoped<IPermissionChecker,PermissionChecker>();
        services.AddSingleton<ICollaborationStore,InMemoryCollaborationStore>();
        services.AddSingleton<IRealtimeExtendedMutationService>(new RealtimeExtendedMutationService(null!,null!,null!,null!,null!,null!,null!,null!,null!,null!,null!,null!));
        ServiceProvider? provider=null;var actor=new ApplicationUser {UserName="Sender",Email="sender@example.test",FullName="Sender",Status=UserStatuses.Active,IsBuiltinAdmin=true};
        var role=new ApplicationRole {Name="Reader",NormalizedName="READER",Code="RL-READ"};
        var peer=new ApplicationUser {UserName="Reader",Email="reader@example.test",FullName="Reader",Status=UserStatuses.Active,PrimaryRoleId=role.Id};
        var partner=new BusinessPartner {Code="BP-SOCKET",Name="Socket customer"};
        services.AddSingleton<IRealtimeMutationService>(new Mutation(async()=>
        {
            if(mode=="allowed"||mode=="missing_record"||mode=="api_identity")return;
            await using var scope=provider!.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if(mode=="revoked")db.RolePermissions.RemoveRange(await db.RolePermissions.Where(x=>x.RoleId==role.Id).ToListAsync());
            else (await db.Users.SingleAsync(x=>x.Id==peer.Id)).Status=UserStatuses.Disabled;
            await db.SaveChangesAsync();
        }));
        await using var built=services.BuildServiceProvider();provider=built;
        await using(var scope=built.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.AddRange(actor,peer,role,partner);
            db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=peer.Id,RoleId=role.Id});
            db.RolePermissions.Add(new RolePermission {RoleId=role.Id,Resource=PermissionResources.BusinessPartner,Action=PermissionActions.View,IsAllowed=true});
            await db.SaveChangesAsync();
        }
        var recordId=mode=="missing_record"?Guid.NewGuid():partner.Id;
        var receiver=new Socket([]);var store=built.GetRequiredService<ICollaborationStore>();
        var apiPrincipal=new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier,actor.Id.ToString()),
            new Claim(IntegrationClaimTypes.ApiClientId,Guid.NewGuid().ToString())],"Api"));
        var member=mode=="api_identity"?store.Add(receiver,actor.Id,"Api actor",apiPrincipal):store.Add(receiver,peer.Id,"Reader");
        store.Join(member,$"BUSINESS_PARTNER:{recordId:D}");
        const string secret="new.private@example.test";
        var sender=new Socket([
            JsonSerializer.Serialize(new{type="join",resource="BUSINESS_PARTNER",entityId=recordId}),
            JsonSerializer.Serialize(new{type="entity.patch",resource="BUSINESS_PARTNER",entityId=recordId,field="email",value=secret,baseVersion=1,operationId="test-patch"})]);
        var context=new DefaultHttpContext {RequestServices=built,User=new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier,actor.Id.ToString())],"Test"))};
        context.Request.Scheme="https";context.Request.Host=new HostString("qa.invalid");context.Request.Headers.Origin="https://qa.invalid";
        context.Features.Set<IHttpWebSocketFeature>(new Feature(sender));
        await RealtimeEndpoint.HandleAsync(context);
        Assert.DoesNotContain(receiver.Sent,x=>x.Contains(secret)||x.Contains("patch.accepted")||x.Contains("\"value\""));
        Assert.Equal(mode=="allowed",receiver.Sent.Any(x=>x.Contains("entity.changed")));
        Assert.Equal(mode!="missing_record",sender.Sent.Any(x=>x.Contains("patch.accepted")&&x.Contains(secret)));
        if(mode=="missing_record")Assert.DoesNotContain(sender.Sent,x=>x.Contains("\"type\":\"joined\""));
    }
    private sealed class Mutation(Func<Task> before):IRealtimeMutationService
    {
        public async Task<RealtimeMutationResult> ApplyAsync(ClaimsPrincipal p,RealtimeMutation m,CancellationToken cancellationToken=default)
        {await before();return new(true,false,null,2,m.Value.GetString());}
    }
    private sealed class Feature(WebSocket socket):IHttpWebSocketFeature
    {public bool IsWebSocketRequest=>true;public Task<WebSocket> AcceptAsync(WebSocketAcceptContext context)=>Task.FromResult(socket);}
    private sealed class Socket(string[] messages):WebSocket
    {
        private int next;private WebSocketState state=WebSocketState.Open;
        public List<string> Sent {get;}=[];
        public override WebSocketCloseStatus? CloseStatus=>WebSocketCloseStatus.NormalClosure;
        public override string? CloseStatusDescription=>null;public override string? SubProtocol=>null;public override WebSocketState State=>state;
        public override void Abort()=>state=WebSocketState.Aborted;public override void Dispose()=>state=WebSocketState.Closed;
        public override Task CloseAsync(WebSocketCloseStatus s,string? d,CancellationToken t){state=WebSocketState.Closed;return Task.CompletedTask;}
        public override Task CloseOutputAsync(WebSocketCloseStatus s,string? d,CancellationToken t)=>CloseAsync(s,d,t);
        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken t)
        {if(next==messages.Length){state=WebSocketState.CloseReceived;return Task.FromResult(new WebSocketReceiveResult(0,WebSocketMessageType.Close,true));}var bytes=Encoding.UTF8.GetBytes(messages[next++]);bytes.AsSpan().CopyTo(buffer.AsSpan());return Task.FromResult(new WebSocketReceiveResult(bytes.Length,WebSocketMessageType.Text,true));}
        public override Task SendAsync(ArraySegment<byte> buffer,WebSocketMessageType type,bool end,CancellationToken t){Sent.Add(Encoding.UTF8.GetString(buffer.Array!,buffer.Offset,buffer.Count));return Task.CompletedTask;}
    }
}
