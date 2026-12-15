using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public static class ReportViewAccess
{
    public static IQueryable<ReportSavedView> VisibleTo(ApplicationDbContext db, Guid userId) =>
        db.ReportSavedViews.AsNoTracking().Where(view => !view.IsDeleted && userId != Guid.Empty &&
            (view.OwnerUserId == userId ||
             view.Scope == SavedViewScopes.Role && view.RoleId.HasValue &&
                db.UserRoles.Any(assignment => assignment.UserId == userId && assignment.RoleId == view.RoleId &&
                    db.Roles.Any(role => role.Id == assignment.RoleId && !role.IsDeleted)) ||
             view.Scope == SavedViewScopes.AssignmentGroup && view.AssignmentGroupId.HasValue &&
                db.AssignmentGroupMembers.Any(member => member.UserId == userId && member.AssignmentGroupId == view.AssignmentGroupId && member.RemovedAt == null &&
                    db.AssignmentGroups.Any(group => group.Id == member.AssignmentGroupId && !group.IsDeleted))));

    public static Task<bool> AllowsAsync(ApplicationDbContext db, ReportSavedView view, Guid userId, CancellationToken token) =>
        VisibleTo(db, userId).AnyAsync(x => x.Id == view.Id, token);
}