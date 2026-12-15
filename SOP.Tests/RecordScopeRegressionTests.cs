using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.Inventory;

namespace SOP.Tests;

public sealed partial class InventoryPostingServiceTests
{
    [Fact]
    public async Task Selected_branch_and_own_scope_show_only_the_users_lead_in_that_branch()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        var branch = await db.Branches.SingleAsync();
        var otherBranch = new Branch { Code = "LEAD-OTHER", Name = "Other lead branch", CompanyId = branch.CompanyId };
        db.Branches.Add(otherBranch);
        var roleId = await GrantScopeRoleAsync(db, seed.User.Id, "LEAD-OWN", PermissionResources.Lead, PermissionActions.View, branch.Id);
        var ownership = await db.UserRoleScopePolicies.SingleAsync(x =>
            x.RoleId == roleId && x.DimensionType == ScopeDimensions.Ownership);
        ownership.ScopeMode = ScopeModes.Own;
        var own = new SOPMODEL.Entities.Crm.Lead
        {
            Number = "QA-LEAD-OWN", Name = "Own lead", Email = "own@example.test", CompanyId = branch.CompanyId, BranchId = branch.Id,
            OwnerUserId = seed.User.Id, CreatedBy = seed.User.Id, CurrencyId = (await db.Currencies.SingleAsync()).Id
        };
        db.Leads.AddRange(own,
            new SOPMODEL.Entities.Crm.Lead
            {
                Number = "QA-LEAD-OTHER-OWNER", Name = "Other owner", Email = "other-owner@example.test", CompanyId = branch.CompanyId, BranchId = branch.Id,
                OwnerUserId = Guid.NewGuid(), CreatedBy = seed.User.Id, CurrencyId = own.CurrencyId
            },
            new SOPMODEL.Entities.Crm.Lead
            {
                Number = "QA-LEAD-OTHER-BRANCH", Name = "Other branch", Email = "other-branch@example.test", CompanyId = branch.CompanyId, BranchId = otherBranch.Id,
                OwnerUserId = seed.User.Id, CreatedBy = seed.User.Id, CurrencyId = own.CurrencyId
            });
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(Principal(seed.User));

        Assert.Equal(own.Id, await db.Leads.AsNoTracking().Select(x => x.Id).SingleAsync());
        Assert.Null(await db.Leads.AsNoTracking().SingleOrDefaultAsync(x => x.Number == "QA-LEAD-OTHER-OWNER"));
        Assert.Null(await db.Leads.AsNoTracking().SingleOrDefaultAsync(x => x.Number == "QA-LEAD-OTHER-BRANCH"));
    }

    [Fact]
    public async Task Inactive_user_cannot_reuse_remaining_role_scopes()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        await GrantScopeRoleAsync(db, seed.User.Id, "INACTIVE-STOCK", PermissionResources.Inventory, PermissionActions.View, null);
        seed.User.Status = UserStatuses.Disabled;
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(Principal(seed.User));
        Assert.Empty(await db.StockBalances.ToListAsync());
        Assert.Equal(Guid.Empty, db.ScopeUserId);
    }
    [Fact]
    public async Task Stock_scope_derives_branch_from_warehouse_and_does_not_combine_unrelated_role_grants()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        var companyId = (await db.Branches.SingleAsync()).CompanyId;
        var otherBranch = new Branch { Code = "OTHER", Name = "Other branch", CompanyId = companyId };
        db.Add(otherBranch);
        seed.DestinationWarehouse.BranchId = otherBranch.Id;
        SeedBalance(db, seed, 10);
        db.StockBalances.Add(new StockBalance { ProductId = seed.Product.Id, WarehouseId = seed.DestinationWarehouse.Id, OnHandQuantity = 20 });
        var inventoryRole = await GrantScopeRoleAsync(db, seed.User.Id, "INV-A", "INVENTORY", "VIEW", seed.Warehouse.BranchId);
        await GrantScopeRoleAsync(db, seed.User.Id, "MASTER-ALL", "WAREHOUSE", "VIEW", null);
        await db.SaveChangesAsync();

        Assert.True(await new PermissionChecker(db).HasPermissionAsync(Principal(seed.User), "INVENTORY", "VIEW"));
        var visible = await db.StockBalances.AsNoTracking().ToListAsync();
        Assert.Single(visible);
        Assert.Equal(seed.Warehouse.Id, visible[0].WarehouseId);
        Assert.Equal(2, await db.Warehouses.CountAsync());

        await GrantScopeRoleAsync(db, seed.User.Id, "INV-B-EDITOR", "INVENTORY", "EDIT", otherBranch.Id);
        await db.SaveChangesAsync();
        db.ScopeCommandResource = "INVENTORY";
        db.ScopeCommandAction = "EDIT";
        var editable = await db.StockBalances.AsNoTracking().ToListAsync();
        Assert.Single(editable);
        Assert.Equal(seed.DestinationWarehouse.Id, editable[0].WarehouseId);
        Assert.NotEqual(Guid.Empty, inventoryRole);
    }

    [Fact]
    public async Task Api_client_does_not_inherit_administrator_audit_actors_resource_bypass()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db, false);
        seed.User.IsBuiltinAdmin = true;
        SeedBalance(db, seed, 10);
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "API-NO-STOCK", Name = "API payments", NormalizedName = "API PAYMENTS" };
        db.Add(role);
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = "PAYMENT", Action = "VIEW", IsAllowed = true });
        var client = new ApiClient { ClientId = "scope-regression-client", Name = "Restricted client", RoleId = role.Id,
            SecretHash = "not-a-real-secret", CreatedBy = seed.User.Id, UpdatedBy = seed.User.Id, ValidFrom = DateTime.UtcNow.AddMinutes(-1) };
        db.Add(client);
        await db.SaveChangesAsync();
        Assert.True(await new PermissionChecker(db).HasPermissionAsync(Principal(seed.User), "INVENTORY", "VIEW"));
        Assert.Single(await db.StockBalances.ToListAsync());
        var api = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, seed.User.Id.ToString()),
            new Claim(IntegrationClaimTypes.ApiClientId, client.Id.ToString())], "SOP_API"));
        Assert.False(await new PermissionChecker(db).HasPermissionAsync(api, "INVENTORY", "VIEW"));
        Assert.Empty(await db.StockBalances.AsNoTracking().ToListAsync());
        Assert.False(await RecordScopeGuard.AllowsAsync(db, api, "INVENTORY", "VIEW", seed.Warehouse.BranchId));
        await db.ConfigureRecordScopeAsync(new ClaimsPrincipal(new ClaimsIdentity([], "Invalid")));
        Assert.Empty(await db.StockBalances.AsNoTracking().ToListAsync());
    }

    [Fact]
    public void Parent_and_warehouse_scope_filters_translate_on_both_relational_providers()
    {
        var pgOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql("Host=127.0.0.1;Database=scope_sql_only;Username=scope").Options;
        using var pg = new ApplicationDbContext(pgOptions);
        Assert.Contains("SELECT", pg.StockBalances.ToQueryString());
        Assert.Contains("SELECT", pg.PaymentAllocations.ToQueryString());
        Assert.Contains("SELECT", pg.SalesGoodsIssueLines.ToQueryString());
        Assert.Contains("SELECT", pg.OrderDeliveries.ToQueryString());
        var mysqlOptions = new DbContextOptionsBuilder<ApplicationDbContext>().UseMySql("Server=127.0.0.1;Database=scope_sql_only;User=scope", new MariaDbServerVersion(new Version(10, 4, 32))).Options;
        using var mysql = new ApplicationDbContext(mysqlOptions);
        Assert.Contains("SELECT", mysql.StockBalances.ToQueryString());
        Assert.Contains("SELECT", mysql.PaymentAllocations.ToQueryString());
        Assert.Contains("SELECT", mysql.SalesGoodsIssueLines.ToQueryString());
        Assert.Contains("SELECT", mysql.OrderDeliveries.ToQueryString());
    }

    private static async Task<Guid> GrantScopeRoleAsync(ApplicationDbContext db, Guid userId, string code, string resource, string action, Guid? branch)
    {
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = code, Name = code, NormalizedName = code };
        db.Add(role);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = userId, RoleId = role.Id });
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = resource, Action = action, IsAllowed = true });
        foreach (var dimension in ScopeDimensions.All)
        {
            var policy = new UserRoleScopePolicy { UserId = userId, RoleId = role.Id, DimensionType = dimension,
                ScopeMode = dimension == ScopeDimensions.Branch && branch.HasValue ? ScopeModes.Selected : ScopeModes.All };
            db.Add(policy);
            if (dimension == ScopeDimensions.Branch && branch.HasValue) db.Add(new UserRoleScopeValue { ScopePolicyId = policy.Id, ScopeId = branch.Value });
        }
        await db.SaveChangesAsync();
        return role.Id;
    }
}
