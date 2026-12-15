using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOP.Pages.DemoMail;

public static class InboxAccess
{
    public static Task<bool> AllowsAsync(ApplicationDbContext db, ClaimsPrincipal user, CancellationToken token = default) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && user.Identity?.IsAuthenticated == true
            ? db.Users.AsNoTracking().AnyAsync(x => x.Id == id && x.IsBuiltinAdmin && !x.IsDeleted && x.Status == UserStatuses.Active, token)
            : Task.FromResult(false);
}
