using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Security.Claims;

namespace SOP.Realtime;

public interface ICollaborationStore
{
    CollaborationClient Add(WebSocket socket, Guid userId, string userName, ClaimsPrincipal? principal = null);
    void Join(CollaborationClient client, string room);
    IReadOnlyList<CollaborationClient> Room(string room);
    IReadOnlyList<string> Remove(CollaborationClient client);
}

public sealed class InMemoryCollaborationStore : ICollaborationStore
{
    private readonly ConcurrentDictionary<string, CollaborationClient> _clients = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _rooms = new();

    public CollaborationClient Add(
        WebSocket socket,
        Guid userId,
        string userName,
        ClaimsPrincipal? principal = null)
    {
        var client = new CollaborationClient(
            Guid.NewGuid().ToString("N"), socket, userId, userName, principal);
        _clients[client.Id] = client;
        return client;
    }

    public void Join(CollaborationClient client, string room)
    {
        client.Rooms.TryAdd(room, 0);
        _rooms.GetOrAdd(room, _ => new ConcurrentDictionary<string, byte>())
            .TryAdd(client.Id, 0);
    }

    public IReadOnlyList<CollaborationClient> Room(string room)
    {
        if (!_rooms.TryGetValue(room, out var members)) return [];
        return members.Keys
            .Select(id => _clients.TryGetValue(id, out var client) ? client : null)
            .Where(client => client is not null)
            .Cast<CollaborationClient>()
            .ToList();
    }

    public IReadOnlyList<string> Remove(CollaborationClient client)
    {
        _clients.TryRemove(client.Id, out _);
        var rooms = client.Rooms.Keys.ToList();
        foreach (var room in rooms)
        {
            if (!_rooms.TryGetValue(room, out var members)) continue;
            members.TryRemove(client.Id, out _);
            if (members.IsEmpty) _rooms.TryRemove(room, out _);
        }
        return rooms;
    }
}

public sealed class CollaborationClient(
    string id,
    WebSocket socket,
    Guid userId,
    string userName,
    ClaimsPrincipal? principal = null)
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public string Id { get; } = id;
    public WebSocket Socket { get; } = socket;
    public Guid UserId { get; } = userId;
    public string UserName { get; } = userName;
    public ClaimsPrincipal Principal { get; } = principal is not null
        ? new ClaimsPrincipal(principal)
        : new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Realtime"));
    public ConcurrentDictionary<string, byte> Rooms { get; } = new();

    public async Task SendAsync(string json, CancellationToken cancellationToken)
    {
        if (Socket.State != WebSocketState.Open) return;
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            if (Socket.State != WebSocketState.Open) return;
            await Socket.SendAsync(
                Encoding.UTF8.GetBytes(json),
                WebSocketMessageType.Text,
                true,
                cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }
}
