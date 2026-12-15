using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Purchasing;

public static class PurchaseRfqAccess
{
    public static async Task<bool> CanAsync(ApplicationDbContext db, IPermissionChecker permissions, ClaimsPrincipal user,
        string action, bool commercial = true, bool editing = false, CancellationToken token = default)
    {
        if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.PurchaseRfq, action) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.Purchasing, PermissionActions.View)) return false;
        if (!commercial) return true;
        if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.PurchaseRfq, token))
            return !user.HasClaim(x => x.Type == SOPAPPLICATION.Integration.IntegrationClaimTypes.ApiClientId) &&
                await db.Users.AnyAsync(x => x.Id == actor && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == "Active", token);
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.PurchaseRfq, cancellationToken: token);
        return new[] { "lines", "bids", "selectionReason" }.All(key => policy.Rules.TryGetValue(key, out var rule) &&
            rule.FormVisible && (!editing || !rule.IsReadOnly) && (!rule.IsSensitive || rule.CanViewUnmasked));
    }
}
