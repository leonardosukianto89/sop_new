using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class WorkspaceSelectionTests
{
    [Fact]
    public async Task Company_branch_choices_filter_data_and_remain_personal_with_conflict_and_permission_checks()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("workspace-" + Guid.NewGuid()).Options);
        await VerifyAsync(db);
    }

    [ScratchDatabaseFact]
    [Trait("Category", "Relational")]
    public async Task Native_workspace_switching_preserves_branch_grants_user_isolation_and_export_fingerprints()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try { await VerifyAsync(db); } finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(new ClaimsIdentity([
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.UserName!)], "Test"));

    [Fact]
    public async Task User_access_changes_require_edit_permission_version_and_valid_master_and_are_audited()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var admin = new ApplicationUser { Id = Guid.NewGuid(), UserName = "access.admin", IsBuiltinAdmin = true, Status = UserStatuses.Active };
        var target = new ApplicationUser { Id = Guid.NewGuid(), UserName = "access.target", Status = UserStatuses.Active };
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", Name = "Rupiah" };
        var company = new Company { Code = "ACCESS-CO", LegalName = "Access Company", DisplayName = "Access Company", BaseCurrencyId = currency.Id };
        db.AddRange(admin, target, currency, company);
        await db.SaveChangesAsync();
        var initialVersion = target.Version;
        var initialStamp = target.SecurityStamp;
        var http = new DefaultHttpContext { User = Principal(target) };
        var page = new SOP.Pages.Users.EditModel(db, null!, new PermissionChecker(db), new AuditService(db), null!)
        {
            PageContext = new PageContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new EmptyAccessTempData()),
            BaseVersion = initialVersion
        };

        Assert.IsType<ForbidResult>(await page.OnPostAccessAsync(target.Id, "company", company.Id, false, default));
        http.User = Principal(admin);
        await page.OnPostAccessAsync(target.Id, "company", Guid.NewGuid(), false, default);
        Assert.Empty(await db.UserCompanyAccesses.ToListAsync());
        Assert.IsType<RedirectToPageResult>(await page.OnPostAccessAsync(target.Id, "company", company.Id, false, default));
        Assert.Equal(target.Id, (await db.UserCompanyAccesses.SingleAsync()).UserId);
        Assert.Equal(initialVersion + 1, target.Version);
        Assert.NotEqual(initialStamp, target.SecurityStamp);
        await page.OnPostAccessAsync(target.Id, "company", company.Id, true, default);
        Assert.Single(await db.UserCompanyAccesses.ToListAsync());
        page.BaseVersion = target.Version;
        await page.OnPostAccessAsync(target.Id, "company", company.Id, true, default);
        Assert.Empty(await db.UserCompanyAccesses.ToListAsync());
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.Action == "UPDATE_ACCESS_LIST"));
    }

    private static async Task VerifyAsync(ApplicationDbContext db)
    {
        var admin = new ApplicationUser { Id = Guid.NewGuid(), UserName = "workspace.admin", Email = "workspace.admin@example.test", EmailCanonical = "workspace.admin@example.test", IsBuiltinAdmin = true, Status = "Active", FullName = "Workspace admin" };
        var viewer = new ApplicationUser { Id = Guid.NewGuid(), UserName = "workspace.viewer", Email = "workspace.viewer@example.test", EmailCanonical = "workspace.viewer@example.test", Status = "Active", FullName = "Workspace viewer" };
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", Name = "Rupiah", Symbol = "Rp" };
        var a = new Company { Code = "WSA", LegalName = "Company A", DisplayName = "Company A", BaseCurrencyId = currency.Id, Timezone = "Asia/Jakarta" };
        var b = new Company { Code = "WSB", LegalName = "Company B", DisplayName = "Company B", BaseCurrencyId = currency.Id, Timezone = "UTC" };
        var a1 = new Branch { Code = "A1", Name = "A1", CompanyId = a.Id };var a2 = new Branch { Code = "A2", Name = "A2", CompanyId = a.Id };var b1 = new Branch { Code = "B1", Name = "B1", CompanyId = b.Id };
        var warehouses = new[] { a1, a2, b1 }.Select(x => new Warehouse { Code = "WH-" + x.Code, Name = x.Name, BranchId = x.Id }).ToArray();
        var product = new Product { Code = "WS-PRODUCT", Name = "Workspace stock", DefaultUom = "pcs", ProductType = "Stock" };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "WS-ROLE", Name = "Workspace viewer", NormalizedName = "WORKSPACE VIEWER" };
        db.AddRange(admin, viewer, currency, a, b, a1, a2, b1, product, role);db.Warehouses.AddRange(warehouses);
        db.UserRoles.Add(new() { UserId = viewer.Id, RoleId = role.Id });
        foreach (var resource in new[] { "BRANCH", "WAREHOUSE", "INVENTORY" }) db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = "VIEW", IsAllowed = true });
        var branchPolicy = new UserRoleScopePolicy { UserId = viewer.Id, RoleId = role.Id, DimensionType = "BRANCH", ScopeMode = "SELECTED" };
        db.UserRoleScopePolicies.Add(branchPolicy);db.UserRoleScopeValues.Add(new() { ScopePolicyId = branchPolicy.Id, ScopeId = a1.Id });
        foreach (var dimension in new[] { "WAREHOUSE", "DEPARTMENT", "OWNERSHIP" }) db.UserRoleScopePolicies.Add(new() { UserId = viewer.Id, RoleId = role.Id, DimensionType = dimension, ScopeMode = "ALL" });
        foreach (var warehouse in warehouses) db.StockBalances.Add(new() { ProductId = product.Id, WarehouseId = warehouse.Id, OnHandQuantity = 10 });
        db.InventoryTransfers.AddRange(new InventoryTransfer { Number = "WS-TR-A", SourceWarehouseId = warehouses[0].Id, DestinationWarehouseId = warehouses[1].Id, TransferDate = new(2026,11,3) },
            new InventoryTransfer { Number = "WS-TR-B", SourceWarehouseId = warehouses[1].Id, DestinationWarehouseId = warehouses[2].Id, TransferDate = new(2026,11,3) });
        await db.SaveChangesAsync();
        var service = new WorkspaceSelectionService(db, new AuditService(db));var adminPrincipal = Principal(admin);var viewerPrincipal = Principal(viewer);
        var all = await service.OptionsAsync(adminPrincipal);Assert.Equal(2, all.Companies.Count);Assert.Equal(3, all.Branches.Count);Assert.Equal(0, all.Version);
        var restricted = await service.OptionsAsync(viewerPrincipal);Assert.Single(restricted.Companies);Assert.Equal(a1.Id, Assert.Single(restricted.Branches).Id);
        Assert.False((await service.ChangeAsync(b.Id, b1.Id, 0, viewerPrincipal)).Succeeded);
        Assert.False((await service.ChangeAsync(a.Id, b1.Id, 0, adminPrincipal)).Succeeded);
        Assert.False((await service.ChangeAsync(null, a1.Id, 0, adminPrincipal)).Succeeded);
        Assert.Empty(await db.UserWorkspaceSelections.ToListAsync());
        await db.ConfigureRecordScopeAsync(adminPrincipal);
        var before = await ReportPermissionFingerprint.GetAsync(db, adminPrincipal, PermissionResources.Inventory, default);
        Assert.True((await service.ChangeAsync(a.Id, a1.Id, 0, adminPrincipal)).Succeeded);
        await db.ConfigureRecordScopeAsync(adminPrincipal);Assert.Single(await db.Branches.ToListAsync());Assert.Single(await db.StockBalances.ToListAsync());
        Assert.Equal("WS-TR-A", (await db.InventoryTransfers.SingleAsync()).Number);
        Assert.Equal(a.Id, (await db.Companies.SingleAsync()).Id);
        Assert.NotEqual(before, await ReportPermissionFingerprint.GetAsync(db, adminPrincipal, PermissionResources.Inventory, default));
        Assert.False(await RecordScopeGuard.AllowsAsync(db, adminPrincipal, "INVENTORY", "VIEW", b1.Id));
        Assert.False((await service.ChangeAsync(b.Id, b1.Id, 0, adminPrincipal)).Succeeded);
        Assert.True((await service.ChangeAsync(a.Id, null, 1, adminPrincipal)).Succeeded);
        await db.ConfigureRecordScopeAsync(adminPrincipal);Assert.Equal(2, await db.StockBalances.CountAsync());
        Assert.Equal(2, (await service.OptionsAsync(adminPrincipal)).Companies.Count); // selector retains other permitted companies
        Assert.True((await service.ChangeAsync(b.Id, b1.Id, 2, adminPrincipal)).Succeeded);
        await db.ConfigureRecordScopeAsync(adminPrincipal);Assert.Equal(b1.Id, (await db.Branches.SingleAsync()).Id);
        Assert.Empty(await db.InventoryTransfers.ToListAsync()); // Historical cross-company transfer is owned by its sending company.
        Assert.Equal("UTC", await BusinessDateClock.CompanyTimezoneAsync(db));
        await db.ConfigureRecordScopeAsync(viewerPrincipal);Assert.Null(db.ActiveCompanyId);Assert.Equal(a1.Id, (await db.Branches.SingleAsync()).Id);
        Assert.True((await service.ChangeAsync(a.Id, a1.Id, 0, viewerPrincipal)).Succeeded);
        var selection = await db.UserWorkspaceSelections.SingleAsync(x => x.UserId == admin.Id);Assert.Equal(b.Id, selection.CompanyId);
        await db.ConfigureRecordScopeAsync(adminPrincipal);Assert.Equal(b1.Id, (await db.Branches.SingleAsync()).Id);
        Assert.True((await service.ChangeAsync(null, null, 3, adminPrincipal)).Succeeded);
        await db.ConfigureRecordScopeAsync(adminPrincipal);Assert.Equal(3, await db.StockBalances.CountAsync());
        Assert.Equal(before, await ReportPermissionFingerprint.GetAsync(db, adminPrincipal, PermissionResources.Inventory, default));
        Assert.Equal(5, await db.AuditLogs.CountAsync(x => x.Action == "CHANGE_WORKSPACE"));
        // An unchanged repeat does not bump version or create another audit.
        Assert.True((await service.ChangeAsync(null, null, 4, adminPrincipal)).Succeeded);
        Assert.Equal(5, await db.AuditLogs.CountAsync(x => x.Action == "CHANGE_WORKSPACE"));
        // Revoking the selected branch removes data even while its stored preference remains.
        db.UserRoleScopeValues.Remove(await db.UserRoleScopeValues.SingleAsync(x => x.ScopePolicyId == branchPolicy.Id));await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(viewerPrincipal);Assert.Empty(await db.StockBalances.ToListAsync());
        Assert.Empty((await service.OptionsAsync(viewerPrincipal)).Branches);

        // Explicit access lists narrow both the selector and its "All" data scope.
        db.UserCompanyAccesses.Add(new() { UserId = admin.Id, CompanyId = a.Id });
        db.UserBranchAccesses.AddRange(new UserBranchAccess { UserId = admin.Id, BranchId = a1.Id },
            new UserBranchAccess { UserId = admin.Id, BranchId = b1.Id });
        db.UserBranchAccesses.Add(new() { UserId = viewer.Id, BranchId = a1.Id });
        await db.SaveChangesAsync();
        Assert.Empty((await service.OptionsAsync(viewerPrincipal)).Branches);
        await db.ConfigureRecordScopeAsync(adminPrincipal);
        var limited = await service.OptionsAsync(adminPrincipal);
        Assert.Equal(a.Id, Assert.Single(limited.Companies).Id);
        Assert.Equal(a1.Id, Assert.Single(limited.Branches).Id);
        Assert.Equal(warehouses[0].Id, (await db.StockBalances.SingleAsync()).WarehouseId);
        admin.DefaultCompanyId = b.Id;
        admin.DefaultBranchId = b1.Id;
        await db.SaveChangesAsync();
        var defaults = await db.ReadTransactionDefaultsAsync(adminPrincipal);
        Assert.NotNull(defaults);
        Assert.Equal(b.Id, defaults.CompanyId);
        Assert.Equal(b1.Id, defaults.BranchId);
        Assert.False((await service.ChangeAsync(b.Id, b1.Id, limited.Version, adminPrincipal)).Succeeded);
        Assert.NotEqual(before, await ReportPermissionFingerprint.GetAsync(db, adminPrincipal, PermissionResources.Inventory, default));

        Assert.True((await service.ChangeAsync(a.Id, a1.Id, limited.Version, adminPrincipal)).Succeeded);
        db.UserBranchAccesses.Remove(await db.UserBranchAccesses.SingleAsync(x => x.UserId == admin.Id && x.BranchId == a1.Id));
        db.UserBranchAccesses.Add(new() { UserId = admin.Id, BranchId = a2.Id });
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(adminPrincipal);
        Assert.Equal(a.Id, db.ActiveCompanyId);
        Assert.Null(db.ActiveBranchId);
        Assert.Equal(warehouses[1].Id, (await db.StockBalances.SingleAsync()).WarehouseId);

        db.UserBranchAccesses.Remove(await db.UserBranchAccesses.SingleAsync(x => x.UserId == admin.Id && x.BranchId == a2.Id));
        await db.SaveChangesAsync();
        await db.ConfigureRecordScopeAsync(adminPrincipal);
        Assert.Empty((await service.OptionsAsync(adminPrincipal)).Companies);
        Assert.Empty(await db.StockBalances.ToListAsync());
    }

    [Fact]
    public async Task Interface_language_changes_only_the_signed_in_accounts_preference_and_keeps_numeric_culture_stable()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("language-" + Guid.NewGuid()).Options);
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "language.user", EmailCanonical = "language@example.test", Status = "Active" };
        db.Users.Add(user);await db.SaveChangesAsync();
        var http = new DefaultHttpContext { User = Principal(user) };
        var page = new SOP.Pages.Account.LanguageModel(db, new AuditService(db)) { PageContext = new PageContext { HttpContext = http }, Url = new LocalUrlHelper() };
        Assert.IsType<BadRequestResult>(await page.OnPostAsync("fr", "/Account/Preferences"));
        Assert.IsType<LocalRedirectResult>(await page.OnPostAsync("en", "/Account/Preferences"));
        Assert.Equal("en", (await db.Users.SingleAsync()).PreferredLanguage);
        Assert.Contains("c%3Den-US%7Cuic%3Den", http.Response.Headers.SetCookie.ToString());
        Assert.Equal(1, await db.AuditLogs.CountAsync(x => x.Action == "CHANGE_LANGUAGE"));
        await page.OnPostAsync("en", "/Account/Preferences");Assert.Equal(1, await db.AuditLogs.CountAsync());
        Assert.Equal("/", Assert.IsType<LocalRedirectResult>(await page.OnPostAsync("id", "https://example.invalid")).Url);
        Assert.Equal("id", user.PreferredLanguage);
    }

    private sealed class LocalUrlHelper : Microsoft.AspNetCore.Mvc.Routing.UrlHelper
    {
        public LocalUrlHelper() : base(new ActionContext(new DefaultHttpContext(), new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor())) { }
    }

    private sealed class EmptyAccessTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
