using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public static class ReportExecutionAccess
{
    public static async Task<IQueryable<ReportExecution>> VisibleToAsync(ApplicationDbContext db, ClaimsPrincipal principal,
        IPermissionChecker permissions, CancellationToken token = default)
    {
        var userId = Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ? actor : Guid.Empty;
        var owned = db.ReportExecutions.AsNoTracking().Where(x => x.RequestedBy == userId && userId != Guid.Empty);
        var resources = await owned.Join(db.ReportDefinitions.Where(x => !x.IsDeleted), execution => execution.ReportDefinitionId,
            definition => definition.Id, (execution, definition) => new { definition.RequiredResource, definition.DatasetCode }).Distinct().ToListAsync(token);
        var hashes = new List<string>();
        foreach (var resource in resources)
            if (await permissions.HasPermissionAsync(principal, resource.RequiredResource, PermissionActions.View))
                hashes.Add(await ReportPermissionFingerprint.GetAsync(db, principal, resource.RequiredResource, token, resource.DatasetCode));
        return owned.Where(x => hashes.Contains(x.PermissionScopeHash));
    }
}
