using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Seeding;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed class DemoRoleAccessSeedDataTests
{
    [Fact]
    public async Task Demo_roles_can_start_their_flows_without_master_write_or_finance_self_approval()
    {
        await using var db = Database();
        var accounts = await SeedAsync(db);
        await DemoRoleAccessSeedData.EnsureAsync(db);
        var permissions = new PermissionChecker(db);
        foreach (var index in new[] { 1, 2 })
        {
            Assert.True(await permissions.HasPermissionAsync(accounts[index], "LEAD", "VIEW"));
            Assert.True(await permissions.HasPermissionAsync(accounts[index], "LEAD", "CREATE"));
        }
        Assert.True(await permissions.HasPermissionAsync(accounts[3], "PURCHASING", "CREATE"));
        Assert.Single(await db.Branches.ToListAsync());
        Assert.Single(await db.Departments.ToListAsync());
        Assert.Single(await db.Warehouses.ToListAsync());
        Assert.False(await permissions.HasPermissionAsync(accounts[3], "BRANCH", "EDIT"));
        Assert.True(await permissions.HasPermissionAsync(accounts[4], "INVENTORY", "CREATE"));
        Assert.Single(await db.Warehouses.ToListAsync());
        Assert.False(await permissions.HasPermissionAsync(accounts[4], "WAREHOUSE", "CREATE"));
        foreach (var resource in new[] { "PAYMENT", "GENERAL_JOURNAL" })
        {
            foreach (var action in new[] { "CREATE", "EDIT", "SUBMIT", "POST", "REVERSE" })
                Assert.True(await permissions.HasPermissionAsync(accounts[5], resource, action));
            Assert.False(await permissions.HasPermissionAsync(accounts[5], resource, "APPROVE"));
        }
        Assert.Single(await db.Branches.ToListAsync());
        Assert.False(await permissions.HasPermissionAsync(accounts[5], "FINANCE_ACCOUNT", "EDIT"));
        Assert.False(await permissions.HasPermissionAsync(accounts[7], "PAYMENT", "CREATE"));
        Assert.False(await permissions.HasPermissionAsync(accounts[5], "ROLE", "EDIT"));
        Assert.Equal(5, await db.AuditLogs.CountAsync(x => x.Resource == "ROLE" && x.Action == "DEMO_ACCESS_UPGRADE"));
        Assert.Equal(1, await db.SystemSettings.CountAsync(x => x.SettingKey == DemoRoleAccessSeedData.UpgradeKey));
    }

    [Fact]
    public async Task Upgrade_preserves_selected_and_revised_scopes_and_never_reapplies_on_startup()
    {
        await using var db = Database();
        await SeedAsync(db);
        var user = await db.Users.SingleAsync(x => x.UserName == "demo.user03");
        var branch = await db.UserRoleScopePolicies.SingleAsync(x => x.UserId == user.Id && x.DimensionType == "BRANCH");
        branch.ScopeMode = ScopeModes.Selected;
        branch.Version = 2;
        var branchId = (await db.Branches.SingleAsync()).Id;
        db.UserRoleScopeValues.Add(new UserRoleScopeValue { ScopePolicyId = branch.Id, ScopeId = branchId });
        var warehouse = await db.UserRoleScopePolicies.SingleAsync(x => x.UserId == user.Id && x.DimensionType == "WAREHOUSE");
        warehouse.Version = 2; // Administrator intentionally retained NONE.
        await db.SaveChangesAsync();
        await DemoRoleAccessSeedData.EnsureAsync(db);
        Assert.Equal(ScopeModes.Selected, branch.ScopeMode);
        Assert.Equal(2, branch.Version);
        Assert.Equal(ScopeModes.None, warehouse.ScopeMode);
        Assert.Equal(2, warehouse.Version);
        var grant = await db.RolePermissions.SingleAsync(x => x.RoleId == user.PrimaryRoleId && x.Resource == "BRANCH" && x.Action == "VIEW");
        grant.IsAllowed = false;
        await db.SaveChangesAsync();
        var auditCount = await db.AuditLogs.CountAsync();
        await DemoRoleAccessSeedData.EnsureAsync(db);
        Assert.False(grant.IsAllowed);
        Assert.Equal(auditCount, await db.AuditLogs.CountAsync());
        Assert.Single(await db.UserRoleScopeValues.ToListAsync());
    }

    [Fact]
    public async Task Production_setup_does_not_receive_demo_access()
    {
        await using var db = Database();
        await SeedAsync(db);
        (await db.SystemSettings.SingleAsync()).Value = "Production";
        await db.SaveChangesAsync();
        await DemoRoleAccessSeedData.EnsureAsync(db);
        Assert.Empty(await db.AuditLogs.ToListAsync());
        Assert.All(await db.UserRoleScopePolicies.ToListAsync(), x => Assert.Equal("NONE", x.ScopeMode));
        Assert.False(await db.RolePermissions.AnyAsync(x => x.Resource == "LEAD" && x.Action == "CREATE" && x.IsAllowed));
        Assert.False(await db.SystemSettings.AnyAsync(x => x.SettingKey == DemoRoleAccessSeedData.UpgradeKey));
    }

    [Fact]
    public async Task Same_named_custom_role_or_non_demo_account_does_not_receive_default_grants()
    {
        await using var db = Database();
        await SeedAsync(db);
        (await db.Roles.SingleAsync(x => x.Code == "RL0004")).Code = "CUSTOM-SALES";
        (await db.Users.SingleAsync(x => x.UserName == "demo.user05")).Email = "finance@example.org";
        await db.SaveChangesAsync();
        await DemoRoleAccessSeedData.EnsureAsync(db);
        var salesId = (await db.Roles.SingleAsync(x => x.Code == "CUSTOM-SALES")).Id;
        Assert.False(await db.RolePermissions.AnyAsync(x => x.Resource == "LEAD" && x.RoleId == salesId && x.IsAllowed));
        var financeId = (await db.Roles.SingleAsync(x => x.Code == "RL0008")).Id;
        Assert.False(await db.RolePermissions.AnyAsync(x => x.RoleId == financeId && x.Action == "CREATE" && x.IsAllowed));
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase("demo-access-" + Guid.NewGuid()).Options);

    private static async Task<Dictionary<int, ClaimsPrincipal>> SeedAsync(ApplicationDbContext db)
    {
        var admin = new ApplicationUser { Id = Guid.NewGuid(), UserName = "admin", FullName = "Administrator", IsBuiltinAdmin = true, Status = UserStatuses.Active };
        db.Users.Add(admin);
        db.SystemSettings.Add(new SystemSetting { Module = "Setup", SettingKey = "setup.mode", Value = "Demo" });
        var definitions = new[] { (4, "Sales Manager"), (5, "Sales Representative"), (6, "Purchasing Manager"),
            (7, "Warehouse Operator"), (8, "Finance Manager"), (9, "Approver"), (10, "Auditor") };
        var result = new Dictionary<int, ClaimsPrincipal>();
        for (var i = 0; i < definitions.Length; i++)
        {
            var (number, name) = definitions[i];
            var role = new ApplicationRole { Id = Guid.NewGuid(), Code = $"RL{number:0000}", Name = name };
            var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = $"demo.user{i + 1:00}",
                Email = $"demo.user{i + 1:00}@example.co.id", PrimaryRoleId = role.Id, FullName = name, Status = UserStatuses.Active };
            db.AddRange(role, user);
            db.UserRoles.Add(new IdentityUserRole<Guid> { RoleId = role.Id, UserId = user.Id });
            foreach (var dimension in ScopeDimensions.All)
                db.UserRoleScopePolicies.Add(new UserRoleScopePolicy { RoleId = role.Id, UserId = user.Id, DimensionType = dimension });
            foreach (var resource in new[] { "LEAD", "BRANCH", "DEPARTMENT", "WAREHOUSE", "PAYMENT", "GENERAL_JOURNAL", "FINANCE_ACCOUNT" })
            foreach (var action in new[] { "VIEW", "CREATE", "EDIT", "APPROVE" })
                db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = resource, Action = action,
                    IsAllowed = number is 8 or 10 && action == "VIEW" });
            if (number is 6 or 7) db.RolePermissions.Add(new RolePermission { RoleId = role.Id,
                Resource = number == 6 ? "PURCHASING" : "INVENTORY", Action = "CREATE", IsAllowed = true });
            result[i + 1] = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test"));
        }
        var companyId = Guid.NewGuid();
        var branch = new Branch { Code = "BR1", Name = "Demo branch", CompanyId = companyId };
        db.Branches.Add(branch);
        db.Warehouses.Add(new Warehouse { Code = "WH1", Name = "Demo warehouse", BranchId = branch.Id });
        db.Departments.Add(new Department { Code = "DP1", Name = "Demo department", CompanyId = companyId, BranchId = branch.Id });
        await db.SaveChangesAsync();
        return result;
    }
}
