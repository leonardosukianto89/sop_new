using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed class SavedViewPrivacyTests
{
    [Theory]
    [InlineData(SavedViewScopes.Private, false, false, false)]
    [InlineData(SavedViewScopes.Role, true, false, true)]
    [InlineData(SavedViewScopes.Role, true, true, false)]
    [InlineData(SavedViewScopes.Role, false, false, false)]
    public async Task Query_and_direct_access_apply_identical_owner_and_role_policy(string scope, bool assigned, bool archivedRole, bool expected)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var owner = Guid.NewGuid(); var viewer = Guid.NewGuid();
        var role = new ApplicationRole { Name = "Viewer", IsDeleted = archivedRole };
        db.Roles.Add(role);
        if (assigned) db.UserRoles.Add(new() { UserId = viewer, RoleId = role.Id });
        var view = new ReportSavedView { Code = "SV-PRIVATE", Name = "Confidential filter", OwnerUserId = owner, Scope = scope,
            RoleId = scope == SavedViewScopes.Role ? role.Id : null };
        db.ReportSavedViews.Add(view);
        await db.SaveChangesAsync();
        Assert.Equal(expected, await ReportViewAccess.VisibleTo(db, viewer).AnyAsync());
        Assert.Equal(expected, await ReportViewAccess.AllowsAsync(db, view, viewer, default));
        Assert.True(await ReportViewAccess.AllowsAsync(db, view, owner, default));
        view.IsDeleted = true;
        await db.SaveChangesAsync();
        Assert.False(await ReportViewAccess.AllowsAsync(db, view, owner, default));
    }
}
