using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOPDB.Services;

public sealed record WorkspaceCompanyOption(Guid Id, string Code, string Name);
public sealed record WorkspaceBranchOption(Guid Id, Guid CompanyId, string Code, string Name);
public sealed record WorkspaceOptions(IReadOnlyList<WorkspaceCompanyOption> Companies, IReadOnlyList<WorkspaceBranchOption> Branches,
    Guid? CompanyId, Guid? BranchId, long Version);
public sealed record WorkspaceChangeResult(bool Succeeded, string? Error = null);

public sealed class WorkspaceSelectionService(ApplicationDbContext db, AuditService audit)
{
    private static readonly string[] OperationalResources = [PermissionResources.Branch, PermissionResources.BusinessPartner,
        PermissionResources.Inventory, PermissionResources.Purchasing, PermissionResources.Payment, PermissionResources.GeneralJournal,
        PermissionResources.Case, PermissionResources.WorkOrder, PermissionResources.SalesOrder, PermissionResources.SalesInvoice,
        PermissionResources.Quotation, PermissionResources.Opportunity];

    public async Task<WorkspaceOptions> OptionsAsync(ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return new([], [], null, null, 0);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actor && !x.IsDeleted && x.Status == UserStatuses.Active, token);
        if (user is null) return new([], [], null, null, 0);
        return await ReadOptionsAsync(db, user, token);
    }

    internal static async Task<WorkspaceOptions> ReadOptionsAsync(ApplicationDbContext db, ApplicationUser user,
        CancellationToken token)
    {
        var actor = user.Id;
        var companyLimits = await db.UserCompanyAccesses.Where(x => x.UserId == actor).Select(x => x.CompanyId).ToArrayAsync(token);
        var branchLimits = await db.UserBranchAccesses.Where(x => x.UserId == actor).Select(x => x.BranchId).ToArrayAsync(token);
        // Selector ignores the active selection, then reapplies the user's branch grants.
        var branches = db.Branches.IgnoreQueryFilters().AsNoTracking().Where(x => x.IsActive &&
            db.Companies.IgnoreQueryFilters().Any(c => c.Id == x.CompanyId && !c.IsDeleted && c.IsActive));
        if (!user.IsBuiltinAdmin)
            branches = branches.Where(branch => db.UserRoles.Any(ur => ur.UserId == actor && db.Roles.Any(r => r.Id == ur.RoleId && !r.IsDeleted) &&
                db.RolePermissions.Any(p => p.RoleId == ur.RoleId && p.IsAllowed && p.Action == "VIEW" && OperationalResources.Contains(p.Resource)) &&
                db.UserRoleScopePolicies.Any(policy => policy.UserId == actor && policy.RoleId == ur.RoleId && policy.DimensionType == "BRANCH" &&
                    (policy.ScopeMode == "ALL" || policy.ScopeMode == "SELECTED" && db.UserRoleScopeValues.Any(v => v.ScopePolicyId == policy.Id && v.ScopeId == branch.Id)))));
        if (companyLimits.Length > 0)
            branches = branches.Where(x => companyLimits.Contains(x.CompanyId));
        if (branchLimits.Length > 0)
            branches = branches.Where(x => branchLimits.Contains(x.Id));
        var available = await branches.OrderBy(x => x.Code).Select(x => new WorkspaceBranchOption(x.Id, x.CompanyId, x.Code, x.Name)).ToListAsync(token);
        var companyIds = available.Select(x => x.CompanyId).Distinct().ToArray();
        var companies = await db.Companies.IgnoreQueryFilters().AsNoTracking().Where(x => !x.IsDeleted && x.IsActive &&
            (companyLimits.Length == 0 || companyLimits.Contains(x.Id)) &&
            (user.IsBuiltinAdmin && branchLimits.Length == 0 || companyIds.Contains(x.Id)))
            .OrderBy(x => x.Code).Select(x => new WorkspaceCompanyOption(x.Id, x.Code, x.DisplayName)).ToListAsync(token);
        var selection = await db.UserWorkspaceSelections.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == actor, token);
        var companyId = selection?.CompanyId;
        var branchId = selection?.BranchId;
        if (companyLimits.Length > 0 || branchLimits.Length > 0)
        {
            if (!companies.Any(x => x.Id == companyId)) companyId = null;
            if (!companyId.HasValue || !available.Any(x => x.Id == branchId && x.CompanyId == companyId)) branchId = null;
        }
        return new(companies, available, companyId, branchId, selection?.Version ?? 0);
    }

    public async Task<WorkspaceChangeResult> ChangeAsync(Guid? companyId, Guid? branchId, long expectedVersion,
        ClaimsPrincipal principal, CancellationToken token = default)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return new(false, "Your session is unavailable. Sign in again.");
        try
        {
            await using var tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token) : null;
            var options = await OptionsAsync(principal, token);
            if (companyId.HasValue && !options.Companies.Any(x => x.Id == companyId) || branchId.HasValue &&
                (!companyId.HasValue || !options.Branches.Any(x => x.Id == branchId && x.CompanyId == companyId)))
                return new(false, "Company or branch is unavailable for your account. Choose one of the permitted options.");
            if (options.Companies.Count == 0) return new(false, "Your account has no available workspace.");
            var selection = await db.UserWorkspaceSelections.SingleOrDefaultAsync(x => x.UserId == actor, token);
            if ((selection?.Version ?? 0) != expectedVersion || expectedVersion < 0)
                return new(false, "VERSION_CONFLICT: your workspace changed in another tab. Reload and choose again.");
            if (selection is not null && selection.CompanyId == companyId && selection.BranchId == branchId) return new(true);
            var before = selection is null ? null : new { selection.CompanyId, selection.BranchId, selection.Version };
            if (selection is null) { selection = new() { UserId = actor };db.UserWorkspaceSelections.Add(selection); }
            else selection.Version++;
            selection.CompanyId = companyId;selection.BranchId = branchId;selection.UpdatedAt = DateTime.UtcNow;
            await audit.WriteAsync(principal, "CHANGE_WORKSPACE", "AUTH", actor.ToString(), "Changed personal active company and branch.",
                before: before, after: new { selection.CompanyId, selection.BranchId, selection.Version }, cancellationToken: token);
            if (tx is not null) await tx.CommitAsync(token);
            return new(true);
        }
        catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear();return new(false, "VERSION_CONFLICT: reload your workspace selection."); }
        catch (DbUpdateException e) when (DatabaseFailure.IsUniqueViolation(e) || DatabaseFailure.IsRetryable(e))
        { db.ChangeTracker.Clear();return new(false, "VERSION_CONFLICT: reload your workspace selection."); }
    }
}
