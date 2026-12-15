using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOPDB.Seeding;

public static class DemoRoleAccessSeedData
{
    public const string UpgradeKey = "demo.access.20261101";

    // A versioned upgrade for the original demo roles, never a recurring permission reset.
    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == UpgradeKey, token)) return;
        var admin = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted, token);
        if (admin is null) return;
        (string Code, string Name, string Resource, string[] Actions)[] defaults =
        {
            ("RL0004", "Sales Manager", PermissionResources.Lead, new[] { "VIEW", "CREATE", "EDIT", "SUBMIT", "CANCEL" }),
            ("RL0005", "Sales Representative", PermissionResources.Lead, new[] { "VIEW", "CREATE", "EDIT", "SUBMIT", "CANCEL" }),
            ("RL0006", "Purchasing Manager", PermissionResources.Branch, new[] { "VIEW" }),
            ("RL0006", "Purchasing Manager", PermissionResources.Department, new[] { "VIEW" }),
            ("RL0006", "Purchasing Manager", PermissionResources.Warehouse, new[] { "VIEW" }),
            ("RL0007", "Warehouse Operator", PermissionResources.Branch, new[] { "VIEW" }),
            ("RL0007", "Warehouse Operator", PermissionResources.Warehouse, new[] { "VIEW" }),
            ("RL0007", "Warehouse Operator", PermissionResources.Inventory, new[] { "POST" }),
            ("RL0008", "Finance Manager", PermissionResources.Branch, new[] { "VIEW" }),
            ("RL0008", "Finance Manager", PermissionResources.Payment, new[] { "VIEW", "CREATE", "EDIT", "SUBMIT", "CANCEL", "POST", "REVERSE" }),
            ("RL0008", "Finance Manager", PermissionResources.GeneralJournal, new[] { "VIEW", "CREATE", "EDIT", "SUBMIT", "CANCEL", "POST", "REVERSE" })
        };
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(token) : null;
        var roles = await db.Roles.Where(x => !x.IsDeleted).ToListAsync(token);
        var users = await db.Users.Where(x => !x.IsDeleted && x.Status == UserStatuses.Active).ToListAsync(token);
        var demoIds = users.Where(x => Enumerable.Range(1, 9).Any(n =>
            x.UserName == $"demo.user{n:00}" && x.Email == $"demo.user{n:00}@example.co.id")).Select(x => x.Id).ToHashSet();
        var assignments = await db.UserRoles.Where(x => demoIds.Contains(x.UserId)).ToListAsync(token);
        foreach (var group in defaults.GroupBy(x => (x.Code, x.Name)))
        {
            var role = roles.SingleOrDefault(x => x.Code == group.Key.Code && x.Name == group.Key.Name);
            if (role is null || !assignments.Any(x => x.RoleId == role.Id)) continue;
            var changes = new List<object>();
            foreach (var entry in group)
            foreach (var action in entry.Actions)
            {
                var permission = await db.RolePermissions.SingleOrDefaultAsync(x => x.RoleId == role.Id &&
                    x.Resource == entry.Resource && x.Action == action, token);
                if (permission?.IsAllowed == true) continue;
                changes.Add(new { entry.Resource, Action = action, Previous = permission?.IsAllowed, IsAllowed = true });
                if (permission is null) db.RolePermissions.Add(new RolePermission
                { RoleId = role.Id, Resource = entry.Resource, Action = action, IsAllowed = true });
                else permission.IsAllowed = true;
            }
            if (changes.Count == 0) continue;
            role.Version++;
            role.UpdatedAt = DateTime.UtcNow;
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = admin.Id, ActorName = admin.FullName, Resource = PermissionResources.Role,
                EntityId = role.Id.ToString(), Action = "DEMO_ACCESS_UPGRADE",
                Summary = $"Demo access upgrade: {role.Name} operational prerequisites.",
                AfterJson = JsonSerializer.Serialize(changes)
            });
        }
        // Only untouched, initial NONE policies qualify. Selected/own/team scopes and
        // administrator revisions remain authoritative, including later startup runs.
        foreach (var assignment in assignments.Where(x => roles.Any(r => r.Id == x.RoleId &&
                     defaults.Any(d => d.Code == r.Code && d.Name == r.Name))))
        {
            var policies = await db.UserRoleScopePolicies.Where(x => x.UserId == assignment.UserId &&
                x.RoleId == assignment.RoleId && x.ScopeMode == ScopeModes.None && x.Version == 1).ToListAsync(token);
            foreach (var policy in policies)
            {
                if (await db.UserRoleScopeValues.AnyAsync(x => x.ScopePolicyId == policy.Id, token)) continue;
                policy.ScopeMode = ScopeModes.All;
                policy.Version++;
                policy.UpdatedAt = DateTime.UtcNow;
                db.AuditLogs.Add(new AuditLog
                {
                    ActorUserId = admin.Id, ActorName = admin.FullName, Resource = PermissionResources.User,
                    EntityId = assignment.UserId.ToString(), Action = "DEMO_ACCESS_UPGRADE",
                    Summary = $"Initial demo scope enabled: {policy.DimensionType}.",
                    BeforeJson = JsonSerializer.Serialize(new { policy.Id, ScopeMode = ScopeModes.None }),
                    AfterJson = JsonSerializer.Serialize(new { policy.Id, ScopeMode = ScopeModes.All })
                });
            }
        }
        db.SystemSettings.Add(new SystemSetting
        {
            Module = "Demo", SettingKey = UpgradeKey, Label = "Demo operational access prepared",
            Value = "true", IsSystem = true
        });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }
}
