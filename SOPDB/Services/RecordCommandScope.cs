using SOPDB.Persistence;

namespace SOPDB.Services;

public sealed class RecordCommandScope : IDisposable
{
    private readonly ApplicationDbContext db;
    private readonly string resource;
    private readonly string action;
    public RecordCommandScope(ApplicationDbContext context, string commandResource, string commandAction)
    {
        db = context; resource = db.ScopeCommandResource; action = db.ScopeCommandAction;
        db.ScopeCommandResource = commandResource; db.ScopeCommandAction = commandAction;
    }
    public void Dispose() { db.ScopeCommandResource = resource; db.ScopeCommandAction = action; }
}
