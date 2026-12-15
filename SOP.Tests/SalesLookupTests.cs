using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOP.Pages.Lookups;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class SalesLookupTests
{
    [Fact]
    public async Task Lookup_requires_three_characters_caps_sorted_results_and_rejects_invalid_contexts()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.BusinessPartners.AddRange(Enumerable.Range(1, 130).Select(i => new BusinessPartner {
            Code = $"C{i:000}", Name = "Needle partner " + i, PartnerType = "Customer", IsActive = true }));
        db.BusinessPartners.Add(new BusinessPartner { Code = "HIDDEN", Name = "Needle inactive", PartnerType = "Customer", IsActive = false });
        await db.SaveChangesAsync();
        var page = Page(db, true);
        var shortResult = Assert.IsType<JsonResult>(await page.OnGetAsync("LEAD", "partners", "ne", null, null, null));
        Assert.Empty(Assert.IsAssignableFrom<IEnumerable<SalesModel.LookupOption>>(shortResult.Value));
        var matching = Assert.IsType<JsonResult>(await page.OnGetAsync("LEAD", "partners", "nEeDlE", null, null, null));
        var rows = Assert.IsAssignableFrom<IEnumerable<SalesModel.LookupOption>>(matching.Value).ToList();
        Assert.Equal(100, rows.Count); Assert.StartsWith("C001", rows[0].Text); Assert.StartsWith("C100", rows[^1].Text);
        Assert.IsType<NotFoundResult>(await page.OnGetAsync("LEAD", "partners", "Needle", Guid.NewGuid(), null, null));
        Assert.IsType<BadRequestResult>(await page.OnGetAsync("QUOTATION", "owners", "Needle", null, null, null));
        Assert.IsType<ForbidResult>(await Page(db, false).OnGetAsync("LEAD", "partners", "Needle", null, null, null));
    }

    private static SalesModel Page(ApplicationDbContext db, bool allowed) => new(db, new Permission(allowed))
    { PageContext = new PageContext { HttpContext = new DefaultHttpContext() } };
    private sealed class Permission(bool allowed) : IPermissionChecker
    { public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) => Task.FromResult(allowed); }
}
