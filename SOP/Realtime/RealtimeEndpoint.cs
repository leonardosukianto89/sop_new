using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SOPAPPLICATION.Realtime;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Persistence;
using Microsoft.EntityFrameworkCore;

namespace SOP.Realtime;

public static class RealtimeEndpoint
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task HandleAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        if (!ValidOrigin(context))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (!Guid.TryParse(
                context.User.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var store = context.RequestServices.GetRequiredService<ICollaborationStore>();
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var client = store.Add(
            socket,
            userId,
            context.User.FindFirstValue(ClaimTypes.Name) ?? "User", context.User);
        try
        {
            await ReceiveLoopAsync(context, store, client);
        }
        finally
        {
            var rooms = store.Remove(client);
            foreach (var room in rooms)
            {
                await BroadcastPresenceAsync(context, store, room, context.RequestAborted);
            }
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Connection closed",
                    CancellationToken.None);
            }
        }
    }

    private static async Task ReceiveLoopAsync(
        HttpContext context,
        ICollaborationStore store,
        CollaborationClient client)
    {
        var buffer = new byte[16 * 1024];
        while (client.Socket.State == WebSocketState.Open &&
               !context.RequestAborted.IsCancellationRequested)
        {
            using var payload = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await client.Socket.ReceiveAsync(
                    buffer, context.RequestAborted);
                if (result.MessageType == WebSocketMessageType.Close) return;
                payload.Write(buffer, 0, result.Count);
                if (payload.Length > 256 * 1024)
                {
                    await SendErrorAsync(
                        client, null, "Payload terlalu besar.", context.RequestAborted);
                    return;
                }
            } while (!result.EndOfMessage);

            if (result.MessageType != WebSocketMessageType.Text) continue;
            try
            {
                using var document = JsonDocument.Parse(payload.ToArray());
                await HandleMessageAsync(
                    context, store, client, document.RootElement);
            }
            catch (JsonException)
            {
                await SendErrorAsync(
                    client, null, "Format message tidak valid.", context.RequestAborted);
            }
        }
    }

    private static async Task HandleMessageAsync(
        HttpContext context,
        ICollaborationStore store,
        CollaborationClient client,
        JsonElement message)
    {
        var type = RequiredString(message, "type");
        if (type == "heartbeat")
        {
            await client.SendAsync(
                JsonSerializer.Serialize(new { type = "heartbeat.ack" }, JsonOptions),
                context.RequestAborted);
            return;
        }

        var resource = RequiredString(message, "resource").ToUpperInvariant();
        var entityId = RequiredGuid(message, "entityId");
        var room = RoomKey(resource, entityId);

        if (type == "join")
        {
            using var scope = context.RequestServices
                .GetRequiredService<IServiceScopeFactory>().CreateScope();
            if (!await CanReadAsync(scope.ServiceProvider, context.User, resource, entityId, context.RequestAborted))
            {
                await SendErrorAsync(
                    client, null, "Tidak memiliki permission View.", context.RequestAborted);
                return;
            }

            store.Join(client, room);
            await client.SendAsync(JsonSerializer.Serialize(new
            {
                type = "joined",
                resource,
                entityId,
                clientId = client.Id
            }, JsonOptions), context.RequestAborted);
            await BroadcastPresenceAsync(context, store, room, context.RequestAborted);
            return;
        }

        if (!client.Rooms.ContainsKey(room))
        {
            await SendErrorAsync(
                client, null, "Join room sebelum mengirim operation.", context.RequestAborted);
            return;
        }

        using (var readScope = context.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope())
        {
            if (!await CanReadAsync(readScope.ServiceProvider, context.User, resource, entityId, context.RequestAborted))
            {
                await SendErrorAsync(client, null, "Akses record telah berubah. Muat ulang halaman.", context.RequestAborted);
                return;
            }
        }

        if (type is "field.focused" or "field.blurred")
        {
            var field = RequiredString(message, "field");
            await BroadcastAsync(context, store, room, new
            {
                type,
                resource,
                entityId,
                field,
                clientId = client.Id,
                userId = client.UserId,
                userName = client.UserName
            }, context.RequestAborted);
            return;
        }

        if (type != "entity.patch")
        {
            await SendErrorAsync(
                client, null, "Tipe operation tidak didukung.", context.RequestAborted);
            return;
        }

        var operationId = RequiredString(message, "operationId");
        var mutation = new RealtimeMutation(
            resource,
            entityId,
            RequiredString(message, "field"),
            message.GetProperty("value").Clone(),
            message.TryGetProperty("baseVersion", out var version)
                ? version.GetInt64()
                : 0,
            operationId);
        using var mutationScope = context.RequestServices
            .GetRequiredService<IServiceScopeFactory>().CreateScope();
        var service = mutationScope.ServiceProvider
            .GetRequiredService<IRealtimeMutationService>();
        var result = await service.ApplyAsync(
            context.User, mutation, context.RequestAborted);
        if (!result.Succeeded)
        {
            await client.SendAsync(JsonSerializer.Serialize(new
            {
                type = result.IsConflict ? "patch.conflict" : "patch.rejected",
                resource,
                entityId,
                field = mutation.Field,
                operationId,
                version = result.Version,
                error = result.Error is null ? null : SOP.Localization.UiText.Message(result.Error)
            }, JsonOptions), context.RequestAborted);
            return;
        }

        await client.SendAsync(JsonSerializer.Serialize(new
        {
            type = "patch.accepted",
            resource,
            entityId,
            field = mutation.Field,
            value = result.Value,
            operationId,
            version = result.Version,
            clientId = client.Id,
            userId = client.UserId,
            userName = client.UserName,
            savedAt = DateTime.UtcNow
        }, JsonOptions), context.RequestAborted);
        await BroadcastAsync(context, store, room, new
        {
            type = "entity.changed", resource, entityId, version = result.Version
        }, context.RequestAborted, client.Id);
    }

    private static Task BroadcastPresenceAsync(
        HttpContext context,
        ICollaborationStore store,
        string room,
        CancellationToken cancellationToken)
    {
        var separator = room.IndexOf(':');
        var resource = room[..separator];
        var entityId = room[(separator + 1)..];
        return BroadcastAsync(context, store, room, new
        {
            type = "presence",
            resource,
            entityId,
            users = store.Room(room)
                .Select(x => new { x.Id, x.UserId, x.UserName })
                .DistinctBy(x => x.UserId)
        }, cancellationToken);
    }

    private static async Task BroadcastAsync(
        HttpContext context,
        ICollaborationStore store,
        string room,
        object payload,
        CancellationToken cancellationToken,
        string? excludeClientId = null)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var separator = room.IndexOf(':');
        var resource = room[..separator];
        var entityId = Guid.Parse(room[(separator + 1)..]);
        var sends = store.Room(room).Where(client => client.Id != excludeClientId)
            .Select(async client =>
            {
                using var scope = context.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
                if (await CanReadAsync(scope.ServiceProvider, client.Principal, resource, entityId, cancellationToken))
                    await client.SendAsync(json, cancellationToken);
            });
        await Task.WhenAll(sends);
    }

    private static async Task<bool> CanReadAsync(IServiceProvider services, ClaimsPrincipal principal,
        string resource, Guid entityId, CancellationToken token)
    {
        var permissionResource = resource is "CODE_SEQUENCE" or "TRANSACTION_SEQUENCE"
            ? PermissionResources.Setting
            : services.GetRequiredService<IRealtimeExtendedMutationService>().ResolvePermissionResource(resource);
        if (!await services.GetRequiredService<IPermissionChecker>()
                .HasPermissionAsync(principal, permissionResource, PermissionActions.View)) return false;
        if (permissionResource == PermissionResources.BusinessPartner)
        {
            var db = services.GetRequiredService<ApplicationDbContext>();
            await db.ConfigureRecordScopeAsync(principal, token);
            return await db.BusinessPartners.AsNoTracking().AnyAsync(x => x.Id == entityId, token);
        }
        return true;
    }

    private static Task SendErrorAsync(
        CollaborationClient client,
        string? operationId,
        string error,
        CancellationToken cancellationToken)
        => client.SendAsync(JsonSerializer.Serialize(new
        {
            type = "error",
            operationId,
            error = SOP.Localization.UiText.Message(error)
        }, JsonOptions), cancellationToken);

    private static bool ValidOrigin(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (string.IsNullOrWhiteSpace(origin)) return true;
        return Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
               string.Equals(
                   uri.Host,
                   context.Request.Host.Host,
                   StringComparison.OrdinalIgnoreCase);
    }

    private static string RequiredString(JsonElement element, string name)
        => element.TryGetProperty(name, out var property) &&
           property.ValueKind == JsonValueKind.String &&
           !string.IsNullOrWhiteSpace(property.GetString())
            ? property.GetString()!
            : throw new JsonException($"{name} wajib diisi.");

    private static Guid RequiredGuid(JsonElement element, string name)
        => Guid.TryParse(RequiredString(element, name), out var value)
            ? value
            : throw new JsonException($"{name} tidak valid.");

    private static string RoomKey(string resource, Guid entityId)
        => $"{resource}:{entityId:D}";
}
