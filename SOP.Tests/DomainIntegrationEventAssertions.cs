using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOPDB.Integration;
using SOPDB.Persistence;
using SOPDB.Services;

namespace SOP.Tests;

internal static class DomainIntegrationEventAssertions
{
    internal static T Atomic<T>(ApplicationDbContext db, T target) where T : class
    {
        var proxy = DispatchProxy.Create<T, AtomicDomainService<T>>();
        var adapter = (AtomicDomainService<T>)(object)proxy; adapter.Database = db; adapter.Target = target; return proxy;
    }

    internal static async Task VerifyAsync(ApplicationDbContext db, string type, Guid sourceId, long sourceVersion)
    {
        var message = Assert.Single(await db.OutboxMessages.Where(x => x.EventType == type).ToListAsync());
        Assert.Equal(sourceId.ToString(), message.AggregateId); Assert.Equal(sourceVersion, message.AggregateVersion);
        Assert.Equal(DomainIntegrationEvents.EventId(type, sourceId, sourceVersion), message.EventId);
        Assert.True(DomainIntegrationEvents.HasConsistentEnvelope(message));
        Assert.True(await DomainIntegrationEventFacts.IsVerifiedAsync(db, message), "The event must match the committed audit snapshot, transition and actual source version.");
    }
}
