using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class SettingsWorkspaceTests
{
    [Fact]
    public async Task Settings_show_the_selected_company_and_support_an_all_company_workspace()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("settings-workspace-" + Guid.NewGuid()).Options);
        var admin = new ApplicationUser { Id = Guid.NewGuid(), UserName = "settings.admin",
            EmailCanonical = "settings@example.test", Status = "Active", IsBuiltinAdmin = true };
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", Name = "Rupiah", Symbol = "Rp" };
        var a = new Company { Code = "A", LegalName = "Company A", DisplayName = "Company A", BaseCurrencyId = currency.Id, Timezone = "Asia/Jakarta" };
        var b = new Company { Code = "B", LegalName = "Company B", DisplayName = "Company B", BaseCurrencyId = currency.Id, Timezone = "UTC" };
        db.AddRange(admin, currency, a, b);
        await db.SaveChangesAsync();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString())], "Test"));
        var workspace = new WorkspaceSelectionService(db, new AuditService(db));
        SOP.Pages.Settings.IndexModel Page() => new(db, new PermissionChecker(db), new AuditService(db), workspace, new TransactionNumberService(db))
        { PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = principal } } };

        var all = Page();
        await all.OnGetAsync();
        Assert.NotEqual(a.DisplayName, all.CompanyName);
        Assert.NotEqual(b.DisplayName, all.CompanyName);
        Assert.Equal("—", all.Timezone);
        db.UserWorkspaceSelections.Add(new UserWorkspaceSelection { UserId = admin.Id, CompanyId = b.Id });
        await db.SaveChangesAsync();
        var selected = Page();
        await selected.OnGetAsync();
        Assert.Equal("Company B", selected.CompanyName);
        Assert.Equal("UTC", selected.Timezone);
        Assert.Equal(2, await db.Companies.CountAsync());
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }
}
