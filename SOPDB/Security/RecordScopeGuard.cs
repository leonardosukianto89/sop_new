using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPAPPLICATION.Integration;

namespace SOPDB.Security;

public static class RecordScopeGuard
{
    public static async Task<bool> AllowsAsync(ApplicationDbContext db, ClaimsPrincipal principal, string resource, string action, Guid? branchId, Guid? warehouseId = null, Guid? ownerId = null, CancellationToken token = default, bool ignoreWorkspace = false)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return false;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId && !x.IsDeleted, token);
        if (user is null || user.Status != UserStatuses.Active) return false;
        if (!ignoreWorkspace && !db.IsTransactionEntry && branchId.HasValue)
        {
            if (db.ScopeUserId == userId && db.HasWorkspaceAccessLimits)
            {
                if (!db.AllowedWorkspaceBranchIds.Contains(branchId.Value) ||
                    db.ActiveBranchId.HasValue && db.ActiveBranchId != branchId ||
                    db.ActiveCompanyId.HasValue && !db.WorkspaceCompanyBranchIds.Contains(branchId.Value)) return false;
            }
            else
            {
                var workspace = await db.UserWorkspaceSelections.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId, token);
                if (workspace is not null && (workspace.BranchId.HasValue && branchId != workspace.BranchId ||
                    workspace.CompanyId.HasValue && !await db.Branches.IgnoreQueryFilters().AnyAsync(
                        x => x.Id == branchId && x.CompanyId == workspace.CompanyId, token))) return false;
            }
        }
        if (principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId) &&
            !await new PermissionChecker(db).HasPermissionAsync(principal, resource, action)) return false;
        if (user.IsBuiltinAdmin) return true;
        var roles = await (from assignment in db.UserRoles join role in db.Roles on assignment.RoleId equals role.Id
            where assignment.UserId == userId && !role.IsDeleted && db.RolePermissions.Any(p => p.RoleId == role.Id && p.Resource == resource && p.Action == action && p.IsAllowed)
            select role.Id).ToListAsync(token);
        foreach (var role in roles)
        {
            var policies = await db.UserRoleScopePolicies.AsNoTracking().Where(x => x.UserId == userId && x.RoleId == role).ToListAsync(token);
            async Task<bool> Dimension(string dimension, Guid? value)
            {
                if (!value.HasValue) return true;
                var policy = policies.SingleOrDefault(x => x.DimensionType == dimension);
                if (policy is null) return false;
                if (policy.ScopeMode == "ALL") return true;
                if (dimension == "OWNERSHIP" && policy.ScopeMode == "OWN") return value == userId;
                return (policy.ScopeMode == "SELECTED" || dimension == "OWNERSHIP" && policy.ScopeMode == "TEAM") && await db.UserRoleScopeValues.AnyAsync(x => x.ScopePolicyId == policy.Id && x.ScopeId == value, token);
            }
            if (await Dimension("BRANCH", branchId) && await Dimension("WAREHOUSE", warehouseId) && await Dimension("OWNERSHIP", ownerId)) return true;
        }
        return false;
    }
}
