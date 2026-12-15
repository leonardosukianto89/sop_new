using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Financial_page_keeps_selected_filters_and_excludes_branches_outside_the_same_roles_scope()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var other = new Branch { Code = "OTHER", Name = "Outside scope", CompanyId = seed.Branch.CompanyId };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "FIN-REPORT", Name = "Scoped Finance" };
        db.AddRange(other, role);
        db.UserRoles.Add(new() { RoleId = role.Id, UserId = seed.User.Id });
        foreach (var resource in new[] { "GENERAL_JOURNAL", "REPORTING", "FINANCE_ACCOUNT", "BRANCH", "DEPARTMENT" })
            db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = resource, Action = "VIEW", IsAllowed = true });
        foreach (var dimension in ScopeDimensions.All)
        {
            var policy = new UserRoleScopePolicy { RoleId = role.Id, UserId = seed.User.Id, DimensionType = dimension,
                ScopeMode = dimension == "BRANCH" ? "SELECTED" : "ALL" };
            db.UserRoleScopePolicies.Add(policy);
            if (dimension == "BRANCH") db.UserRoleScopeValues.Add(new UserRoleScopeValue { ScopePolicyId = policy.Id, ScopeId = seed.Branch.Id });
        }
        await db.SaveChangesAsync();
        var permissions = new PermissionChecker(db);
        var reports = new FinancialReports(db, permissions);
        var page = new SOP.Pages.Reports.FinancialModel(reports, new FinancialReportExports(db,
            new SOPDB.Reporting.ReportingService(db, permissions, new SOPDB.Services.MasterCodeService(db),
                new SOPDB.Services.TransactionNumberService(db), new SOPDB.Services.AuditService(db)), permissions), db)
        {
            Report = "ledger", From = new(2026, 7, 1), To = new(2026, 7, 31), BranchId = seed.Branch.Id,
            DepartmentId = seed.Department.Id,
            PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = Principal(seed.User),
                Request = { QueryString = new("?From=2026-07-01&To=2026-07-31") } } }
        };
        Assert.IsType<PageResult>(await page.OnGetAsync(default));
        Assert.True(page.ModelState.IsValid);
        Assert.Single(page.Branches);
        Assert.Equal(seed.Branch.Id, page.Branches[0].Id);
        Assert.Equal(seed.Branch.Id, page.BranchId);
        Assert.Equal(seed.Department.Id, page.DepartmentId);
        Assert.Contains(seed.Branch.Name, page.BranchLabel);
        Assert.NotNull(page.Table);
        page.BranchId = other.Id;
        Assert.IsType<PageResult>(await page.OnGetAsync(default));
        Assert.False(page.ModelState.IsValid);
        Assert.Contains("unavailable", page.BranchLabel);
        Assert.DoesNotContain(page.Branches, x => x.Id == other.Id);
    }
}
