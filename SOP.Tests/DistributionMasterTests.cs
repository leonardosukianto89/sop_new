using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class DistributionMasterTests
{
    [Fact]
    public async Task Profile_checks_reference_kinds_versions_and_redacts_sensitive_audit_values()
    {
        await using var db = Database();
        var actor = new ApplicationUser { UserName = "ssp.admin", FullName = "SSP Admin", IsBuiltinAdmin = true, Status = UserStatuses.Active };
        var partner = new BusinessPartner { Code = "BP1", Name = "Customer" };
        var province = new DistributionReference { Kind = "Province", Code = "P1", Name = "Province" };
        var color = new DistributionReference { Kind = "Color", Code = "C1", Name = "Color" };
        db.AddRange(actor, partner, province, color);
        foreach (var spec in DistributionFields.Partner) db.FieldDefinitions.Add(new FieldDefinition { Resource = PermissionResources.BusinessPartner, FieldKey = spec.Key, Name = spec.Label, IsSensitive = spec.Sensitive });
        await db.SaveChangesAsync();
        var principal = User(actor);
        var service = new DistributionMasterService(db, new Allow(), new FieldAccessService(db), new AuditService(db));
        var bad = await service.UpdateProfileAsync("business-partner", partner.Id, 1, new Dictionary<string, string?> { ["ProvinceId"] = color.Id.ToString() }, principal);
        Assert.False(bad.Succeeded);
        Assert.Null(partner.ProvinceId);
        var result = await service.UpdateProfileAsync("business-partner", partner.Id, 1, new Dictionary<string, string?> { ["ProvinceId"] = province.Id.ToString(), ["NationalId"] = "PRIVATE-ID", ["MemberNumber"] = "000001" }, principal);
        Assert.True(result.Succeeded, string.Join(";", result.Errors ?? []));
        Assert.Equal("000001", partner.MemberNumber);
        Assert.Equal(2, partner.Version);
        Assert.DoesNotContain("PRIVATE-ID", (await db.AuditLogs.SingleAsync()).AfterJson!);
        var stale = await service.UpdateProfileAsync("business-partner", partner.Id, 1, new Dictionary<string, string?> { ["MemberNumber"] = "000002" }, principal);
        Assert.False(stale.Succeeded);
        Assert.Equal("000001", partner.MemberNumber);
    }

    [Fact]
    public async Task Reference_hierarchy_rejects_cycles_and_invalid_parent_types()
    {
        await using var db = Database();
        var actor = new ApplicationUser { UserName = "admin", IsBuiltinAdmin = true, Status = UserStatuses.Active };
        db.Users.Add(actor); await db.SaveChangesAsync();
        var service = new DistributionMasterService(db, new Allow(), new FieldAccessService(db), new AuditService(db));
        var result = await service.SaveReferenceAsync(null, 0, "Province", "P", "Province", null, null, null, null, true, true, true, null, User(actor));
        Assert.True(result.Succeeded);
        var cycle = await service.SaveReferenceAsync(result.Id, 1, "Province", "P", "Province", result.Id, null, null, null, true, true, true, null, User(actor));
        Assert.False(cycle.Succeeded);
        var badCity = await service.SaveReferenceAsync(null, 0, "City", "CITY", "City", null, null, null, null, true, true, true, null, User(actor));
        Assert.False(badCity.Succeeded);
        Assert.Single(await db.DistributionReferences.ToListAsync());
    }
    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static ClaimsPrincipal User(ApplicationUser user) => new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, user.Id.ToString()), new(ClaimTypes.Name, user.UserName!)], "Test"));
    private sealed class Allow : IPermissionChecker { public Task<bool> HasPermissionAsync(ClaimsPrincipal user, string resource, string action) => Task.FromResult(true); }
}
