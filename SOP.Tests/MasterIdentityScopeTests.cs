using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed class MasterIdentityScopeTests
{
    [Fact]
    public async Task Selected_master_dimensions_match_the_master_identity_and_intersect_warehouse_branch()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "scoped", Status = UserStatuses.Active };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "SCOPED-MASTER", Name = "Scoped master reader" };
        var company = Guid.NewGuid();
        var firstBranch = new Branch { Code = "B1", Name = "Allowed", CompanyId = company };
        var otherBranch = new Branch { Code = "B2", Name = "Outside", CompanyId = company };
        var warehouse = new Warehouse { Code = "W1", Name = "Allowed", BranchId = firstBranch.Id };
        var sameBranchWarehouse = new Warehouse { Code = "W2", Name = "Same branch, outside warehouse scope", BranchId = firstBranch.Id };
        var otherWarehouse = new Warehouse { Code = "W3", Name = "Outside branch", BranchId = otherBranch.Id };
        var department = new Department { Code = "D1", Name = "Allowed", CompanyId = company, BranchId = firstBranch.Id };
        var otherDepartment = new Department { Code = "D2", Name = "Outside department scope", CompanyId = company, BranchId = firstBranch.Id };
        db.AddRange(user, role, firstBranch, otherBranch, warehouse, sameBranchWarehouse, otherWarehouse, department, otherDepartment);
        db.UserRoles.Add(new() { UserId = user.Id, RoleId = role.Id });
        foreach (var resource in new[] { "BRANCH", "WAREHOUSE", "DEPARTMENT" })
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = resource, Action = "VIEW", IsAllowed = true });
        foreach (var dimension in ScopeDimensions.All)
        {
            var policy = new UserRoleScopePolicy { UserId = user.Id, RoleId = role.Id, DimensionType = dimension,
                ScopeMode = dimension == "OWNERSHIP" ? "ALL" : "SELECTED" };
            db.UserRoleScopePolicies.Add(policy);
            if (dimension != "OWNERSHIP") db.UserRoleScopeValues.Add(new UserRoleScopeValue
            { ScopePolicyId = policy.Id, ScopeId = dimension == "BRANCH" ? firstBranch.Id : dimension == "WAREHOUSE" ? warehouse.Id : department.Id });
        }
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test")));
        Assert.True(db.EnforceRecordScope);
        Assert.Equal(user.Id, db.ScopeUserId);
        var branchFilter = db.Model.FindEntityType(typeof(Branch))!.GetQueryFilter();
        Assert.True(branchFilter is not null, "Branch scope filter is missing from the finalized model.");
        Assert.True(await db.Branches.CountAsync() == 1, branchFilter!.ToString());
        Assert.Equal(firstBranch.Id, (await db.Branches.SingleAsync()).Id);
        Assert.Equal(warehouse.Id, (await db.Warehouses.SingleAsync()).Id);
        Assert.Equal(department.Id, (await db.Departments.SingleAsync()).Id);
        Assert.False(await db.Branches.AnyAsync(x => x.Id == otherBranch.Id));
        Assert.False(await db.Warehouses.AnyAsync(x => x.Id == sameBranchWarehouse.Id));
        Assert.False(await db.Departments.AnyAsync(x => x.Id == otherDepartment.Id));
    }
}
