using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Inventory;

internal static class InventoryWarehouseScope
{
    public static async Task<bool> AllowsAsync(ApplicationDbContext db, ClaimsPrincipal principal,
        string action, Guid branch, Guid warehouse, CancellationToken token)
    {
        if (!await RecordScopeGuard.AllowsAsync(db, principal, PermissionResources.Inventory, action, branch, warehouse, token: token)) return false;
        if (!principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId)) return true;
        // API roles keep their own boundaries even when their audit actor is an administrator.
        var role = db.ScopeApiRoleId;var actor = db.ScopeUserId;
        if (!role.HasValue || actor == Guid.Empty || !await db.Roles.AnyAsync(x => x.Id == role && !x.IsDeleted, token)) return false;
        foreach (var dimension in new[] { (Type: "BRANCH", Id: branch), (Type: "WAREHOUSE", Id: warehouse) })
            if (!await db.UserRoleScopePolicies.AnyAsync(policy => policy.UserId == actor && policy.RoleId == role && policy.DimensionType == dimension.Type &&
                (policy.ScopeMode == "ALL" || policy.ScopeMode == "SELECTED" && db.UserRoleScopeValues.Any(value => value.ScopePolicyId == policy.Id && value.ScopeId == dimension.Id)), token)) return false;
        return true;
    }
}
