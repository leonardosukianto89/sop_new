using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using SOP.Realtime;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Tests;

public sealed class RealtimeJoinPermissionTests
{
    [Theory]
    [InlineData("PRODUCT_CATEGORY","PRODUCT",true)]
    [InlineData("PRODUCT_BRAND","PRODUCT",true)]
    [InlineData("PRODUCT_TYPE_MASTER","PRODUCT",true)]
    [InlineData("UOM_CATEGORY","PRODUCT",true)]
    [InlineData("INVENTORY_REORDER_POLICY","INVENTORY",true)]
    [InlineData("INVENTORY_ADJUSTMENT_REASON","INVENTORY",true)]
    [InlineData("PRODUCT_CATEGORY","PRODUCT",false)]
    public async Task Socket_join_uses_same_domain_permission_as_extended_mutation(string resource,string expected,bool allowed)
    {
        var checker=new Checker(expected,allowed);
        var services=new ServiceCollection();
        services.AddSingleton<IPermissionChecker>(checker);
        services.AddSingleton<ICollaborationStore,InMemoryCollaborationStore>();
        services.AddSingleton<IRealtimeExtendedMutationService>(new RealtimeExtendedMutationService(null!,null!,null!,null!,null!,null!,null!,null!,null!,null!,null!,null!));
        await using var provider=services.BuildServiceProvider();
        var socket=new TestSocket(JsonSerializer.Serialize(new {type="join",resource,entityId=Guid.NewGuid()}));
        var context=new DefaultHttpContext {RequestServices=provider,User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,Guid.NewGuid().ToString())},"Test"))};
        context.Request.Scheme="https";context.Request.Host=new HostString("qa.invalid");context.Request.Headers.Origin="https://qa.invalid";
        context.Features.Set<IHttpWebSocketFeature>(new Feature(socket));
        await RealtimeEndpoint.HandleAsync(context);
        Assert.Equal(expected,checker.Seen);
        Assert.Equal(allowed,socket.Sent.Any(x=>JsonDocument.Parse(x).RootElement.GetProperty("type").GetString()=="joined"));
        if(!allowed)Assert.Contains(socket.Sent,x=>
        {
            using var message=JsonDocument.Parse(x);
            return message.RootElement.GetProperty("type").GetString()=="error" &&
                message.RootElement.GetProperty("error").GetString()==SOP.Localization.UiText.Message("Tidak memiliki permission View.");
        });
    }
    private sealed class Checker(string expected,bool allowed):IPermissionChecker
    {
        public string? Seen {get;private set;}
        public Task<bool> HasPermissionAsync(ClaimsPrincipal p,string resource,string action){Seen=resource;return Task.FromResult(allowed&&resource==expected&&action==PermissionActions.View);}
    }
    private sealed class Feature(WebSocket socket):IHttpWebSocketFeature
    {public bool IsWebSocketRequest=>true;public Task<WebSocket> AcceptAsync(WebSocketAcceptContext context)=>Task.FromResult(socket);}
    private sealed class TestSocket(string join):WebSocket
    {
        private WebSocketState state=WebSocketState.Open;private bool received;
        public List<string> Sent {get;}=[];
        public override WebSocketCloseStatus? CloseStatus=>WebSocketCloseStatus.NormalClosure;
        public override string? CloseStatusDescription=>null;public override string? SubProtocol=>null;public override WebSocketState State=>state;
        public override void Abort()=>state=WebSocketState.Aborted;public override void Dispose()=>state=WebSocketState.Closed;
        public override Task CloseAsync(WebSocketCloseStatus s,string? d,CancellationToken t){state=WebSocketState.Closed;return Task.CompletedTask;}
        public override Task CloseOutputAsync(WebSocketCloseStatus s,string? d,CancellationToken t)=>CloseAsync(s,d,t);
        public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken t)
        {if(received){state=WebSocketState.CloseReceived;return Task.FromResult(new WebSocketReceiveResult(0,WebSocketMessageType.Close,true));}received=true;var bytes=Encoding.UTF8.GetBytes(join);bytes.AsSpan().CopyTo(buffer.AsSpan());return Task.FromResult(new WebSocketReceiveResult(bytes.Length,WebSocketMessageType.Text,true));}
        public override Task SendAsync(ArraySegment<byte> buffer,WebSocketMessageType type,bool end,CancellationToken t){Sent.Add(Encoding.UTF8.GetString(buffer.Array!,buffer.Offset,buffer.Count));return Task.CompletedTask;}
    }
}
