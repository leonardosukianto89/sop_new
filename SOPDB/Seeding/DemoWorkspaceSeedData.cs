using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOPDB.Seeding;

public static class DemoWorkspaceSeedData
{
    public const string Marker = "demo.workspace.20261116";
    public const string OrganizationMarker = "demo.organization.20261116";

    public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken token = default)
    {
        if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token) ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == Marker, token)) return;
        var admin = await db.Users.SingleOrDefaultAsync(x => x.IsBuiltinAdmin && !x.IsDeleted, token);
        var company = await db.Companies.IgnoreQueryFilters().SingleOrDefaultAsync(x =>
            x.Code == "CMP0001" && x.IsActive && !x.IsDeleted, token);
        if (admin is null || company is null) return;
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(token) : null;
        var branches = await db.Branches.IgnoreQueryFilters().Where(x => x.CompanyId == company.Id && x.IsActive)
            .OrderBy(x => x.Code).ToListAsync(token);
        var warehouses = await db.Warehouses.IgnoreQueryFilters().Where(x => x.IsActive).OrderBy(x => x.Code).ToListAsync(token);
        var users = await db.Users.Where(x => !x.IsDeleted).ToListAsync(token);
        var demos = users.Where(IsOriginalDemoUser).OrderBy(x => x.UserName).ToArray();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()),
            new Claim(ClaimTypes.Name, admin.FullName)], "Demo"));
        var workspace = new WorkspaceSelectionService(db, new AuditService(db));

        var customUsers = users.Where(x => x.Status == UserStatuses.Active && !x.IsBuiltinAdmin &&
            !IsOriginalDemoUser(x) && (!x.DefaultCompanyId.HasValue || !x.DefaultBranchId.HasValue)).ToArray();
        foreach (var user in demos.Append(admin).Concat(customUsers))
        {
            // Use the account's existing access lists and scope policies when choosing its defaults.
            var userPrincipal = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Demo"));
            var roleIds = await db.UserRoles.Where(x => x.UserId == user.Id).Select(x => x.RoleId).ToArrayAsync(token);
            foreach (var role in await db.Roles.Where(x => roleIds.Contains(x.Id) && !x.IsDeleted).ToListAsync(token))
            {
                if (!IsOriginalDemoUser(user) && !user.IsBuiltinAdmin) continue;
                foreach (var resource in new[] { PermissionResources.Branch, PermissionResources.Warehouse,
                    PermissionResources.Currency, PermissionResources.Department, PermissionResources.Company })
                    await AllowViewAsync(db, role.Id, resource, token);
                if (role.Code is "RL0004" or "RL0008" or "RL0010")
                    await AllowViewAsync(db, role.Id, PermissionResources.Presence, token);
                if (role.Code is "RL0004" or "RL0005" or "RL0008")
                    await AllowViewAsync(db, role.Id, PermissionResources.SalesInvoice, token);
                if (role.Code is "RL0004" or "RL0005")
                    await AllowViewAsync(db, role.Id, PermissionResources.Lead, token);
            }
            await db.SaveChangesAsync(token);
            // Disabled demo accounts still receive coherent defaults, without being enabled.
            var options = user.Status == UserStatuses.Active ? await workspace.OptionsAsync(userPrincipal, token) : null;
            var allowedIds = options?.Branches.Select(x => x.Id).ToHashSet();
            var candidates = branches.Where(x => allowedIds is null || allowedIds.Contains(x.Id)).ToArray();
            if (candidates.Length == 0)
            {
                var companyGrants = await db.UserCompanyAccesses.Where(x => x.UserId == user.Id)
                    .Select(x => x.CompanyId).ToArrayAsync(token);
                var branchGrants = await db.UserBranchAccesses.Where(x => x.UserId == user.Id)
                    .Select(x => x.BranchId).ToArrayAsync(token);
                candidates = branches.Where(x => (companyGrants.Length == 0 || companyGrants.Contains(x.CompanyId)) &&
                    (branchGrants.Length == 0 || branchGrants.Contains(x.Id))).ToArray();
            }
            var branch = candidates.FirstOrDefault(x => x.Id == user.DefaultBranchId &&
                    (user.DefaultCompanyId is null || user.DefaultCompanyId == x.CompanyId))
                ?? candidates.FirstOrDefault(x => x.Code == "BR0001") ?? candidates.FirstOrDefault();
            if (branch is null) continue;
            var warehouse = warehouses.FirstOrDefault(x => x.Id == user.DefaultWarehouseId && x.BranchId == branch.Id)
                ?? warehouses.FirstOrDefault(x => x.BranchId == branch.Id && x.IsDefaultIssue)
                ?? warehouses.FirstOrDefault(x => x.BranchId == branch.Id);
            if (user.DefaultCompanyId == branch.CompanyId && user.DefaultBranchId == branch.Id &&
                user.DefaultWarehouseId == warehouse?.Id) continue;
            var before = new { user.DefaultCompanyId, user.DefaultBranchId, user.DefaultWarehouseId };
            user.DefaultCompanyId = branch.CompanyId;
            user.DefaultBranchId = branch.Id;
            user.DefaultWarehouseId = warehouse?.Id;
            user.UpdatedAt = DateTime.UtcNow;
            user.Version++;
            await new AuditService(db).WriteAsync(principal, "DEMO_WORKSPACE_REPAIR", PermissionResources.User,
                user.Id.ToString(), "Melengkapi default organisasi akun demo.", before,
                new { user.DefaultCompanyId, user.DefaultBranchId, user.DefaultWarehouseId }, cancellationToken: token);
        }

        (string Code, double Latitude, double Longitude)[] coordinates = [
            ("BR0001", -6.200000, 106.816666), ("BR0002", -7.257472, 112.752090),
            ("BR0003", -6.917464, 107.619123), ("BR0004", 3.595196, 98.672226),
            ("BR0005", -5.147665, 119.432732), ("BR0006", -6.966667, 110.416664),
            ("BR0007", -2.976074, 104.775429), ("BR0008", -8.650000, 115.216667),
            ("BR0009", -1.237928, 116.852852), ("BR0010", -7.795580, 110.369492)
        ];
        foreach (var point in coordinates)
        {
            var branch = branches.SingleOrDefault(x => x.Code == point.Code);
            if (branch is null || branch.Latitude.HasValue || branch.Longitude.HasValue) continue;
            branch.Latitude = point.Latitude;
            branch.Longitude = point.Longitude;
            branch.Version++;
            await new AuditService(db).WriteAsync(principal, "DEMO_LOCATION_PREPARE", PermissionResources.Branch,
                branch.Id.ToString(), "Koordinat contoh pusat kota untuk demonstrasi absensi. Ganti dengan titik kantor untuk pemakaian nyata.",
                after: new { branch.Latitude, branch.Longitude }, cancellationToken: token);
        }
        db.AuditLogs.Add(new AuditLog { ActorUserId = admin.Id, ActorName = admin.FullName,
            Action = "DEMO_ACCESS_PREPARE", Resource = PermissionResources.Role,
            Summary = "Melengkapi izin VIEW master prasyarat dan rekap Presence pada role demo sesuai fungsi." });
        db.SystemSettings.Add(new SystemSetting { Module = "Demo", SettingKey = Marker,
            Label = "Default organisasi akun dan koordinat contoh demo disiapkan", Value = "true", IsSystem = true });
        await db.SaveChangesAsync(token);
        if (transaction is not null) await transaction.CommitAsync(token);
    }

    private static bool IsOriginalDemoUser(ApplicationUser user) =>
        Enumerable.Range(1, 9).Any(index => user.UserName == $"demo.user{index:00}" &&
            user.Email == $"demo.user{index:00}@example.co.id");

    private static async Task AllowViewAsync(ApplicationDbContext db, Guid roleId, string resource, CancellationToken token)
    {
        var permission = await db.RolePermissions.SingleOrDefaultAsync(x =>
            x.RoleId == roleId && x.Resource == resource && x.Action == PermissionActions.View, token);
        if (permission?.IsAllowed == true) return;
        if (permission is null)
            db.RolePermissions.Add(new RolePermission { RoleId = roleId, Resource = resource,
                Action = PermissionActions.View, IsAllowed = true });
        else permission.IsAllowed = true;
    }
}
