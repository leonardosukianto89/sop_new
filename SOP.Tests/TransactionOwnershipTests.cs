using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class TransactionOwnershipTests
{
    [Fact]
    public async Task User_defaults_own_new_transactions_independently_of_workspace_visibility()
    {
        await using var db = SspRelationalTestDatabase.TryCreate() ??
            new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options);
        try
        {
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(), UserName = "ownership-admin", FullName = "Ownership Admin",
                EmailCanonical = "ownership-admin@example.test", Status = UserStatuses.Active, IsBuiltinAdmin = true
            };
            var currency = new Currency { Code = "CUR", CurrencyCode = "IDR", Name = "Rupiah" };
            var first = new Company { Code = "FIRST", DisplayName = "First company", LegalName = "First company", BaseCurrencyId = currency.Id };
            var second = new Company { Code = "SECOND", DisplayName = "Second company", LegalName = "Second company", BaseCurrencyId = currency.Id };
            var branch = new Branch { Code = "FIRST-A", Name = "First branch", CompanyId = first.Id };
            var sibling = new Branch { Code = "FIRST-B", Name = "Sibling branch", CompanyId = first.Id };
            var other = new Branch { Code = "SECOND-A", Name = "Other branch", CompanyId = second.Id };
            user.DefaultCompanyId = first.Id;
            user.DefaultBranchId = branch.Id;
            var workspace = new UserWorkspaceSelection { UserId = user.Id, CompanyId = second.Id, BranchId = other.Id };
            db.AddRange(user, currency, first, second, branch, sibling, other, workspace);
            await db.SaveChangesAsync();
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())], "Test"));
            await db.ConfigureRecordScopeAsync(principal);

            Lead NewLead(string number) => new()
            {
                Number = number, Name = "Customer", Email = "lead@example.test",
                OwnerUserId = user.Id, CreatedBy = user.Id, UpdatedBy = user.Id, CurrencyId = currency.Id
            };
            var lead = NewLead("LEAD-A");
            db.Add(lead);
            await db.SaveChangesAsync();
            Assert.Equal(branch.Id, lead.BranchId);
            Assert.Equal(first.Id, lead.CompanyId);
            Assert.Empty(await db.Leads.AsNoTracking().ToListAsync());
            Assert.Null(await db.ReadTransactionOrganizationAsync(nameof(Lead), lead.Id));

            workspace.CompanyId = first.Id;
            workspace.BranchId = branch.Id;
            workspace.Version++;
            await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(principal);
            Assert.Equal(new TransactionOrganization("FIRST · First company", "FIRST-A · First branch"),
                await db.ReadTransactionOrganizationAsync(nameof(Lead), lead.Id));

            var invalid = NewLead("LEAD-B");
            invalid.BranchId = branch.Id;
            invalid.CompanyId = second.Id;
            db.Add(invalid);
            await Assert.ThrowsAsync<OperationalPostingException>(() => db.SaveChangesAsync());
            db.Entry(invalid).State = EntityState.Detached;

            workspace.BranchId = sibling.Id;
            workspace.Version++;
            await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(principal);
            Assert.Empty(await db.Leads.AsNoTracking().ToListAsync());
            Assert.Null(await db.ReadTransactionOrganizationAsync(nameof(Lead), lead.Id));

            workspace.CompanyId = second.Id;
            workspace.BranchId = other.Id;
            workspace.Version++;
            await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(principal);
            Assert.Empty(await db.Leads.AsNoTracking().ToListAsync());

            workspace.CompanyId = null;
            workspace.BranchId = null;
            workspace.Version++;
            user.DefaultBranchId = null;
            user.DefaultCompanyId = null;
            await db.SaveChangesAsync();
            await db.ConfigureRecordScopeAsync(principal);
            var ambiguous = NewLead("LEAD-C");
            db.Add(ambiguous);
            await Assert.ThrowsAsync<OperationalPostingException>(() => db.SaveChangesAsync());
            db.Entry(ambiguous).State = EntityState.Detached;
            Assert.Single(await db.Leads.AsNoTracking().ToListAsync());
        }
        finally
        {
            if (db.Database.IsRelational()) await db.Database.EnsureDeletedAsync();
        }
    }
}
