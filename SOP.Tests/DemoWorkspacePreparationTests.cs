using Microsoft.EntityFrameworkCore;
using SOPDB.Seeding;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed partial class AttachmentServiceTests
{
    [Fact]
    public async Task Demo_workspace_preparation_fills_defaults_respects_grants_and_runs_once()
    {
        await using var db = CreateDatabase();
        var (company, users, _, _) = await PresenceFixtureAsync(db);
        company.Code = "CMP0001";
        var branch = await db.Branches.SingleAsync();
        branch.Code = "BR0001";
        var warehouse = new Warehouse { BranchId = branch.Id, Code = "WH0001", Name = "Jakarta" };
        var secondBranch = new Branch { CompanyId = company.Id, Code = "BR0002", Name = "Surabaya" };
        var secondWarehouse = new Warehouse { BranchId = secondBranch.Id, Code = "WH0002", Name = "Surabaya" };
        var admin = new ApplicationUser { UserName = "demo.admin", FullName = "Admin", Status = UserStatuses.Active, IsBuiltinAdmin = true };
        db.AddRange(warehouse, secondBranch, secondWarehouse, admin,
            new SystemSetting { SettingKey = "setup.mode", Value = "Demo" });
        users[0].DefaultCompanyId = null;
        users[1].UserName = "demo.user02";
        users[1].Email = "demo.user02@example.co.id";
        users[1].Status = UserStatuses.Disabled;
        db.UserBranchAccesses.Add(new() { UserId = users[2].Id, BranchId = secondBranch.Id });
        await db.SaveChangesAsync();

        await DemoWorkspaceSeedData.EnsureAsync(db);
        Assert.All(users.Take(3), user => Assert.Equal(company.Id, user.DefaultCompanyId));
        Assert.Equal(branch.Id, users[0].DefaultBranchId);
        Assert.Equal(warehouse.Id, users[0].DefaultWarehouseId);
        Assert.Equal(UserStatuses.Disabled, users[1].Status);
        Assert.Equal(branch.Id, users[1].DefaultBranchId);
        Assert.Equal(secondBranch.Id, users[2].DefaultBranchId);
        Assert.Equal(secondWarehouse.Id, users[2].DefaultWarehouseId);
        Assert.NotNull(branch.Latitude);
        var auditCount = await db.AuditLogs.CountAsync();
        users[0].DefaultWarehouseId = null;
        branch.Latitude = -6;
        await db.SaveChangesAsync();

        await DemoWorkspaceSeedData.EnsureAsync(db);
        Assert.Null(users[0].DefaultWarehouseId);
        Assert.Equal(-6, branch.Latitude);
        Assert.Equal(auditCount, await db.AuditLogs.CountAsync());
    }

    [Fact]
    public async Task Production_workspace_is_not_changed_by_demo_preparation()
    {
        await using var db = CreateDatabase();
        var (_, users, _, _) = await PresenceFixtureAsync(db);
        await DemoWorkspaceSeedData.EnsureAsync(db);
        Assert.All(users, user => Assert.Null(user.DefaultBranchId));
        Assert.Empty(await db.SystemSettings.Where(x => x.SettingKey == DemoWorkspaceSeedData.Marker).ToListAsync());
    }
}
