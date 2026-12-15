using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOPDB.Workflow;

public static class WorkflowActorAccess
{
    public static Task<bool> IsAdministratorAsync(ApplicationDbContext db, ClaimsPrincipal principal,
        CancellationToken token = default)
    {
        if (principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
            return Task.FromResult(false);
        return db.Users.AsNoTracking().AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin &&
            !x.IsDeleted && x.Status == UserStatuses.Active, token);
    }
}
