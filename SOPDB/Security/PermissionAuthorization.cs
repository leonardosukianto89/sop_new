using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Security;

public sealed record PermissionRequirement(string Resource, string Action) : IAuthorizationRequirement;

public interface IPermissionChecker
{
    Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action);
}

public sealed class PermissionChecker(ApplicationDbContext db) : IPermissionChecker
{
    public async Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action)
    {
        await db.ConfigureRecordScopeAsync(principal);
        if (principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId))
        {
            return await HasApiClientPermissionAsync(principal, resource, action);
        }

        var idValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(idValue, out var userId))
        {
            return await HasApiClientPermissionAsync(principal, resource, action);
        }

        var user = await db.Users.AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new { x.IsBuiltinAdmin, x.IsDeleted, x.Status })
            .SingleOrDefaultAsync();

        if (user is null || user.IsDeleted || user.Status != UserStatuses.Active)
        {
            return await HasApiClientPermissionAsync(principal, resource, action);
        }

        if (user.IsBuiltinAdmin)
        {
            return true;
        }

        return await (
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            join permission in db.RolePermissions on role.Id equals permission.RoleId
            where userRole.UserId == userId
                && !role.IsDeleted
                && permission.Resource == resource
                && permission.Action == action
                && permission.IsAllowed
            select permission.Id).AnyAsync();
    }

    private async Task<bool> HasApiClientPermissionAsync(
        ClaimsPrincipal principal,
        string resource,
        string action)
    {
        var apiClientIdValue =
            principal.FindFirstValue(IntegrationClaimTypes.ApiClientId);
        if (!Guid.TryParse(apiClientIdValue, out var apiClientId))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        return await (
            from client in db.ApiClients
            join role in db.Roles on client.RoleId equals role.Id
            join permission in db.RolePermissions on role.Id equals permission.RoleId
            where client.Id == apiClientId
                && client.Status == ApiClientStatuses.Active
                && client.ValidFrom <= now
                && (client.ValidUntil == null || client.ValidUntil > now)
                && !role.IsDeleted
                && permission.Resource == resource
                && permission.Action == action
                && permission.IsAllowed
            select permission.Id).AnyAsync();
    }
}

public sealed class PermissionAuthorizationHandler(IPermissionChecker checker)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (await checker.HasPermissionAsync(context.User, requirement.Resource, requirement.Action))
        {
            context.Succeed(requirement);
        }
    }
}
