using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class LeadEditingTests
{
    [Fact]
    public async Task New_lead_can_be_edited_with_permission_version_and_duplicate_contact_checks()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var admin = new ApplicationUser { Id = Guid.NewGuid(), UserName = "admin", FullName = "Admin", Status = UserStatuses.Active, IsBuiltinAdmin = true };
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", IsoCode = "IDR", Name = "Rupiah", Symbol = "Rp", IsActive = true };
        db.Users.Add(admin); db.Currencies.Add(currency);
        var lead = new Lead { Number = "LD01", Name = "Before", Email = "before@example.test", OwnerUserId = admin.Id, CurrencyId = currency.Id,
            Source = "Manual", Status = LeadStatuses.New, ExpectedCloseDate = DateTime.UtcNow.Date, CreatedBy = admin.Id, UpdatedBy = admin.Id };
        db.Leads.Add(lead); await db.SaveChangesAsync();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString())], "Test"));
        var service = new LeadService(db, new PermissionChecker(db), new MasterCodeService(db), new TransactionNumberService(db), new AuditService(db));
        var command = new UpdateLeadCommand(lead.Id, admin.Id, currency.Id, "After", "Company", "after@example.test", null, "Website", 75, 200, DateTime.UtcNow.Date, lead.Version);
        Assert.True((await service.UpdateAsync(command, user)).Succeeded);
        Assert.Equal("After", lead.Name); Assert.Equal(2, lead.Version); Assert.Equal(LeadStatuses.New, lead.Status);
        Assert.Single(await db.AuditLogs.Where(x => x.Action == "UPDATE" && x.EntityId == lead.Id.ToString()).ToListAsync());
        Assert.False((await service.UpdateAsync(command, user)).Succeeded);
        Assert.False((await service.UpdateAsync(command with { BaseVersion = lead.Version, Email = null }, user)).Succeeded);
        admin.IsBuiltinAdmin = false; await db.SaveChangesAsync();
        Assert.False((await service.UpdateAsync(command with { BaseVersion = lead.Version }, user)).Succeeded);
    }
}
