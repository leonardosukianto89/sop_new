using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOPDB.Integration;

// The deployment runs one application process. Acquire this gate before opening
// a database transaction so a receiver callback never waits on its own sender.
internal static class WebhookOperationGate
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    internal static async Task<IDisposable> EnterAsync(ApplicationDbContext db, CancellationToken token)
    {
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Webhook operations must run outside a caller database transaction.");
        await Gate.WaitAsync(token);
        return new Lease();
    }

    private sealed class Lease : IDisposable
    {
        private bool disposed;
        public void Dispose() { if (!disposed) { disposed = true; Gate.Release(); } }
    }
}
