using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SOPAPPLICATION.Inventory;
using SOPDB.Inventory;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using System.Security.Claims;
using SOPAPPLICATION.Integration;

namespace SOP.Tests;

internal static class StockSwapTestAccounting
{
    internal static async Task ConfigureAsync(ApplicationDbContext db, Guid actor)
    {
        var type = new FinanceAccountType { Code = "SWAP-AST", Name = "Exchange tests", SystemType = "Asset", NormalBalance = "Debit", CreatedBy = actor, UpdatedBy = actor };
        var subtype = new FinanceAccountSubtype { Code = "SWAP-S", Name = "Exchange tests", AccountTypeId = type.Id, SystemBehaviorKey = "STOCK", CreatedBy = actor, UpdatedBy = actor };
        db.AddRange(type, subtype);
        foreach (var role in new[] { "INVENTORY", "GRNI", "COGS", "AR", "AP", "REVENUE", "INPUT_TAX", "OUTPUT_TAX", "ADJUSTMENT" })
        {
            var account = new FinanceAccount { Code = role, AccountNumber = role, Name = role, AccountTypeId = type.Id, AccountSubtypeId = subtype.Id, IsPostable = true, Status = "Active", CreatedBy = actor, UpdatedBy = actor };
            db.AddRange(account, new OperationalAccountMapping { Role = role, FinanceAccountId = account.Id });
        }
        var year = new FiscalYear { Code = "SWAP-FY", Name = "Exchange test year", StartDate = new(2026, 1, 1), EndDate = new(2026, 12, 31), Status = "Open", CreatedBy = actor, UpdatedBy = actor };
        db.AddRange(year, new FiscalPeriod { FiscalYearId = year.Id, PeriodNo = 1, Name = "Exchange period", StartDate = year.StartDate, EndDate = year.EndDate, CreatedBy = actor, UpdatedBy = actor });
        await db.SaveChangesAsync();
    }
    internal static IStockUnitSwapService Atomic(ApplicationDbContext db)
    {
        var proxy = DispatchProxy.Create<IStockUnitSwapService, AtomicDomainService<IStockUnitSwapService>>();
        var adapter = (AtomicDomainService<IStockUnitSwapService>)(object)proxy;adapter.Database = db;
        adapter.Target = new StockUnitSwapService(db, new PermissionChecker(db), new TransactionNumberService(db), new AuditService(db));return proxy;
    }
    internal static async Task VerifyAccessAsync(ApplicationDbContext db, ClaimsPrincipal administrator, Guid unitId)
    {
        var unit = await db.StockLotSerials.SingleAsync(x => x.Id == unitId);var warehouse = await db.Warehouses.SingleAsync(x => x.Id == unit.WarehouseId);
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "SWAP-SCOPED", Name = "Scoped swap operator" };
        var reader = new ApplicationUser { Id = Guid.NewGuid(), PrimaryRoleId = role.Id, UserName = "swap-scoped", NormalizedUserName = "SWAP-SCOPED", Email = "swap-scoped@example.test", EmailCanonical = "swap-scoped@example.test", FullName = "Scoped swap operator", Status = UserStatuses.Active };db.AddRange(reader, role);
        db.UserRoles.Add(new() { UserId = reader.Id, RoleId = role.Id });
        db.RolePermissions.Add(new() { RoleId = role.Id, Resource = "WAREHOUSE", Action = "VIEW", IsAllowed = true });
        foreach (var resource in new[] { "INVENTORY", "PURCHASING" })
        {
            foreach (var action in new[] { "VIEW", "POST" }) db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = action, IsAllowed = true });
            foreach (var key in resource == "INVENTORY" ? new[] { "productId", "warehouseId", "quantity", "lotSerial" } : new[] { "number" })
            {
                var field = new FieldDefinition { Resource = resource, FieldKey = key, Name = key, IsSensitive = true };db.Add(field);
                db.RoleFieldAccesses.Add(new() { RoleId = role.Id, FieldDefinitionId = field.Id, FormVisible = true, TableVisible = true, CanViewUnmasked = true });
            }
        }
        var branchPolicy = new UserRoleScopePolicy { UserId = reader.Id, RoleId = role.Id, DimensionType = "BRANCH", ScopeMode = "SELECTED" };
        var warehousePolicy = new UserRoleScopePolicy { UserId = reader.Id, RoleId = role.Id, DimensionType = "WAREHOUSE", ScopeMode = "SELECTED" };
        db.AddRange(branchPolicy, warehousePolicy, new UserRoleScopePolicy { UserId = reader.Id, RoleId = role.Id, DimensionType = "OWNERSHIP", ScopeMode = "ALL" });
        db.UserRoleScopeValues.Add(new() { ScopePolicyId = branchPolicy.Id, ScopeId = warehouse.BranchId });await db.SaveChangesAsync();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, reader.Id.ToString())], "Test"));
        var guide = new StockUnitSwapGuidanceService(db, new PermissionChecker(db));await db.ConfigureRecordScopeAsync(user);
        Assert.Empty(await guide.ExamplesAsync(user));Assert.False(await guide.AllowsAsync(user, unit, "Purchase"));
        db.UserRoleScopeValues.Add(new() { ScopePolicyId = warehousePolicy.Id, ScopeId = warehouse.Id });await db.SaveChangesAsync();
        Assert.True(await guide.CanReadAsync(user), "Assigned field access must allow inventory identifiers.");
        Assert.True(await guide.AllowsAsync(user, unit, "Purchase"), "View/Post and matching inventory, invoice and warehouse scope must allow the unit.");
        Assert.Contains(await guide.ExamplesAsync(user), x => x.UnitId == unitId);
        var fieldId = (await db.FieldDefinitions.SingleAsync(x => x.Resource == "INVENTORY" && x.FieldKey == "lotSerial")).Id;
        var access = await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == fieldId);access.CanViewUnmasked = false;await db.SaveChangesAsync();
        Assert.Empty(await guide.ExamplesAsync(user));Assert.False(await guide.AllowsAsync(user, unit, "Purchase"));
        access.CanViewUnmasked = true;await db.SaveChangesAsync();
        var actor = Guid.Parse(administrator.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var client = new SOPMODEL.Entities.Integration.ApiClient { ClientId = "swap-scope-test", Name = "Exchange API boundary", RoleId = role.Id, SecretHash = "test-only", CreatedBy = actor, UpdatedBy = actor, ValidFrom = DateTime.UtcNow.AddMinutes(-1) };db.Add(client);await db.SaveChangesAsync();
        var api = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, actor.ToString()), new(IntegrationClaimTypes.ApiClientId, client.Id.ToString())], "SOP_API"));
        await db.ConfigureRecordScopeAsync(api);Assert.Empty(await guide.ExamplesAsync(api));Assert.False(await guide.AllowsAsync(api, unit, "Purchase"));
        await db.ConfigureRecordScopeAsync(administrator);
    }
    internal sealed class RejectSwapAudit : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
        {
            if (data.Context!.ChangeTracker.Entries<AuditLog>().Any(x => x.State == EntityState.Added && x.Entity.Action == "SWAP_UNIT"))
                throw new InvalidOperationException("Injected serial exchange audit failure.");
            return ValueTask.FromResult(result);
        }
    }
}
