using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class UserAccessSearchTests
{
    [ScratchDatabaseFact]
    public async Task Search_matches_code_name_address_limits_results_and_excludes_assigned_entries()
    {
        await using var db = SspRelationalTestDatabase.TryCreate()!;
        try
        {
            var admin = new ApplicationUser { UserName = "search.admin", Email = "search.admin@example.test", EmailCanonical = "search.admin@example.test", IsBuiltinAdmin = true, Status = UserStatuses.Active };
            var target = new ApplicationUser { UserName = "search.target", Email = "search.target@example.test", EmailCanonical = "search.target@example.test", Status = UserStatuses.Active };
            var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", Name = "Rupiah" };
            var companies = Enumerable.Range(0, 110).Select(i => new Company {
                Code = $"C{i:D3}", LegalName = $"Legal {i}", DisplayName = $"Company {i}", BaseCurrencyId = currency.Id
            }).ToArray();
            var branches = Enumerable.Range(0, 110).Select(i => new Branch {
                Code = $"B{i:D3}", Name = $"Branch {i}", Address = "Jakarta", CompanyId = companies[0].Id
            }).ToArray();
            companies[105].DisplayName = "Special Company";
            companies[106].Address = "Jalan Melati 50%";
            branches[105].Name = "Special Branch";
            branches[106].Address = "Jalan Melati 50%";
            companies[109].IsActive = false;
            branches[109].IsActive = false;
            db.AddRange(admin, target, currency);
            db.AddRange(companies);
            db.AddRange(branches);
            db.AddRange(new UserCompanyAccess { UserId = target.Id, CompanyId = companies[6].Id },
                new UserBranchAccess { UserId = target.Id, BranchId = branches[6].Id });
            await db.SaveChangesAsync();
            var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString())], "Test")) };
            var page = new SOP.Pages.Users.EditModel(db, null!, new PermissionChecker(db), null!, null!) {
                PageContext = new PageContext { HttpContext = http }
            };
            foreach (var kind in new[] { "company", "branch" })
            {
                var all = await Search(kind, "");
                Assert.Equal(100, all.Count);
                Assert.Single(await Search(kind, kind == "company" ? "c107" : "b107"));
                Assert.Single(await Search(kind, "SPECIAL"));
                Assert.Single(await Search(kind, "melati"));
                Assert.Single(await Search(kind, "%"));
                Assert.Empty(await Search(kind, kind == "company" ? "c006" : "b006"));
                Assert.Empty(await Search(kind, kind == "company" ? "c109" : "b109"));
            }
            Assert.Single(await db.UserCompanyAccesses.ToListAsync());
            Assert.Single(await db.UserBranchAccesses.ToListAsync());
            Assert.Equal(1, target.Version);
            Assert.IsType<BadRequestResult>(await page.OnGetAccessSearchAsync(target.Id, "invalid", "", default));
            Assert.IsType<NotFoundResult>(await page.OnGetAccessSearchAsync(Guid.NewGuid(), "company", "", default));
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, target.Id.ToString())], "Test"));
            Assert.IsType<ForbidResult>(await page.OnGetAccessSearchAsync(target.Id, "company", "", default));

            async Task<IReadOnlyList<SOP.Pages.Users.EditModel.AccessSearchRow>> Search(string kind, string term) =>
                Assert.IsAssignableFrom<IReadOnlyList<SOP.Pages.Users.EditModel.AccessSearchRow>>(
                    Assert.IsType<JsonResult>(await page.OnGetAccessSearchAsync(target.Id, kind, term, default)).Value);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
