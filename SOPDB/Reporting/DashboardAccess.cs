using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public static class DashboardAccess
{
    public static IQueryable<Dashboard> VisibleTo(ApplicationDbContext db, Guid userId) => db.Dashboards.AsNoTracking()
        .Where(x => !x.IsDeleted && userId != Guid.Empty && db.Users.Any(u => u.Id == userId && !u.IsDeleted && u.Status == UserStatuses.Active) &&
            (x.OwnerType == DashboardOwnerTypes.User && x.OwnerUserId == userId ||
             x.OwnerType == DashboardOwnerTypes.Role && x.RoleId.HasValue &&
                (db.Users.Any(u => u.Id == userId && u.IsBuiltinAdmin) ||
                 db.UserRoles.Any(a => a.UserId == userId && a.RoleId == x.RoleId && db.Roles.Any(r => r.Id == a.RoleId && !r.IsDeleted)))));
}
