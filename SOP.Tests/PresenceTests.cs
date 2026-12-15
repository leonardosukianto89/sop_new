using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPDB.Attachments;
using SOPDB.Presence;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Presence;

namespace SOP.Tests;

public sealed partial class AttachmentServiceTests
{
    [Fact]
    public async Task Presence_validates_radius_retains_every_capture_and_displays_last_checkout()
    {
        await using var db = CreateDatabase();
        var (company, users, service, attachmentService) = await PresenceFixtureAsync(db);
        var employee = PrincipalFor(users[0]);
        var other = PrincipalFor(users[1]);
        var day = (await service.ContextAsync(employee, default))!.Today;
        var checkInBranch = new Branch { CompanyId = company.Id, Code = "P-IN", Name = "Masuk", Latitude = -6.2, Longitude = 106.8 };
        var checkOutBranch = new Branch { CompanyId = company.Id, Code = "P-OUT", Name = "Keluar", Latitude = -6.3, Longitude = 106.8 };
        var enforce = new SystemSetting { SettingKey = PresenceService.ValidateLocationKey, Value = "true" };
        db.AddRange(checkInBranch, checkOutBranch, enforce);
        await db.SaveChangesAsync();
        var inLocation = new PresenceLocation(-6.2, 106.8, 5);
        var outLocation = new PresenceLocation(-6.3, 106.8, 7);
        await using var jpeg = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });
        var photo = new PresenceFile(jpeg, "check-in.jpg", "image/jpeg");

        Assert.False((await service.CaptureAsync(employee, company.Id, day, true, new(0, 0, 6), photo, default)).Succeeded);
        Assert.False((await service.CaptureAsync(employee, company.Id, day, true, inLocation, null, default)).Succeeded);
        Assert.True((await service.CaptureAsync(employee, company.Id, day, true, inLocation, photo, default)).Succeeded);
        Assert.False((await service.CaptureAsync(employee, company.Id, day, true, inLocation, photo, default)).Succeeded);
        Assert.False((await service.CaptureAsync(employee, company.Id, day, false, outLocation, null, default)).Succeeded);
        jpeg.Position = 0;
        var checkout = await service.CaptureAsync(employee, company.Id, day, false, outLocation, photo, default);
        Assert.True(checkout.Succeeded);
        Assert.Equal(checkOutBranch.Id, (await db.PresenceCaptures.SingleAsync(x => !x.IsCheckIn)).BranchId);

        enforce.Value = "false";
        await db.SaveChangesAsync();
        jpeg.Position = 0;
        var repeated = await service.CaptureAsync(employee, company.Id, day, false, new(0, 0, 20), photo, default);
        Assert.True(repeated.Succeeded);
        Assert.Equal(checkout.PresenceId, repeated.PresenceId);
        var page = await service.ReadAsync(employee, (await service.ContextAsync(employee, default))!,
            day, day, checkInBranch.Id, null, 1, 1, default);
        var visible = Assert.Single(page.Rows);
        Assert.Equal(checkInBranch.Id, visible.In!.BranchId);
        Assert.Null(visible.Out!.BranchId);
        Assert.Equal(20, visible.Out.Accuracy);
        Assert.NotNull(visible.Out.PhotoId);
        var ownerContext = (await service.ContextAsync(employee, default))!;
        var detail = await service.ReadDetailAsync(employee, ownerContext, visible.Day.Id, default);
        Assert.Equal(visible.Out.PhotoId, detail!.Out!.PhotoId);
        Assert.Null(await service.ReadDetailAsync(other, (await service.ContextAsync(other, default))!, visible.Day.Id, default));
        Assert.Null(await service.OpenFileAsync(other, company.Id, visible.Out.PhotoId!.Value, default));
        Assert.Equal(3, await db.PresenceCaptures.CountAsync());
        var photoId = visible.In.PhotoId!.Value;
        Assert.Null(await service.OpenFileAsync(other, company.Id, photoId, default));
        Assert.Null(await attachmentService.OpenReadAsync(employee, photoId));
        var download = await service.OpenFileAsync(employee, company.Id, photoId, default);
        Assert.NotNull(download);
        await download.Content.DisposeAsync();

        var otherPage = await service.ReadAsync(other, (await service.ContextAsync(other, default))!,
            null, null, null, null, 1, 1, default);
        Assert.Empty(otherPage.Rows);
        Assert.False(otherPage.CanViewCompany);

        var reviewerRole = new ApplicationRole { Id = Guid.NewGuid(), Code = "PRES-REVIEW", Name = "Presence reviewer" };
        db.Roles.Add(reviewerRole);
        db.UserRoles.Add(new() { UserId = users[1].Id, RoleId = reviewerRole.Id });
        db.RolePermissions.Add(new RolePermission
        {
            RoleId = reviewerRole.Id, Resource = PermissionResources.Presence,
            Action = PermissionActions.View, IsAllowed = true
        });
        await db.SaveChangesAsync();
        var reviewerContext = (await service.ContextAsync(other, default))!;
        var companyPage = await service.ReadAsync(other, reviewerContext, day, day, checkInBranch.Id, null, 1, 1, default);
        Assert.True(companyPage.CanViewCompany);
        Assert.Equal(visible.Day.Id, Assert.Single(companyPage.Rows).Day.Id);
        Assert.NotNull(await service.ReadDetailAsync(other, reviewerContext, visible.Day.Id, default));
    }

    [Fact]
    public async Task Presence_full_day_can_be_approved_by_a_higher_position_without_intermediate_approvals()
    {
        await using var db = CreateDatabase();
        var (company, users, service, _) = await PresenceFixtureAsync(db);
        var employee = PrincipalFor(users[0]);
        var leader = PrincipalFor(users[3]);
        var outsider = PrincipalFor(users[4]);
        var date = (await service.ContextAsync(employee, default))!.Today.AddDays(-1);
        var positions = Enumerable.Range(0, 4)
            .Select(i => new Position { CompanyId = company.Id, Code = $"P{i}", Name = $"Position {i}" }).ToArray();
        db.Positions.AddRange(positions);
        for (var i = 0; i < positions.Length; i++)
        {
            db.UserPositions.Add(new UserPosition { UserId = users[i].Id, PositionId = positions[i].Id, ValidFrom = date });
            if (i > 0)
                db.PositionParents.Add(new PositionParent { ChildPositionId = positions[i - 1].Id, ParentPositionId = positions[i].Id, ValidFrom = date });
        }
        await db.SaveChangesAsync();

        Assert.True((await service.RequestCorrectionAsync(employee, company.Id, date, CorrectionKind.FullDay,
            new(8, 0), new(17, 0), "Perbaikan absen", null, default)).Succeeded);
        var request = await db.PresenceCorrections.SingleAsync();
        Assert.False((await service.DecideAsync(employee, company.Id, request.Id, true, null, default)).Succeeded);
        Assert.False((await service.DecideAsync(outsider, company.Id, request.Id, true, null, default)).Succeeded);
        Assert.True((await service.DecideAsync(leader, company.Id, request.Id, true, null, default)).Succeeded);
        Assert.False((await service.DecideAsync(PrincipalFor(users[1]), company.Id, request.Id, true, null, default)).Succeeded);
        var day = await db.DailyPresences.SingleAsync();
        Assert.True(day.Corrected);
        Assert.Equal(new DateTime(date, new TimeOnly(8, 0), DateTimeKind.Utc), day.CheckInUtc);
        Assert.Equal(CorrectionStatus.Approved, request.Status);
        Assert.Equal(users[3].Id, request.DecidedBy);
        Assert.Empty(db.PresenceCaptures);
    }

    private static async Task<(Company, ApplicationUser[], PresenceService, AttachmentService)> PresenceFixtureAsync(ApplicationDbContext db)
    {
        var currency = new Currency { Code = "IDR", CurrencyCode = "IDR", Name = "Rupiah" };
        var company = new Company { Code = "PRES", LegalName = "Presence", DisplayName = "Presence", BaseCurrencyId = currency.Id, Timezone = "UTC" };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "PRES-USER", Name = "Presence employee" };
        var users = Enumerable.Range(0, 5).Select(i => new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = $"presence{i}", FullName = $"Employee {i}",
            Status = UserStatuses.Active, DefaultCompanyId = company.Id
        }).ToArray();
        db.AddRange(company, currency, role, new Branch { CompanyId = company.Id, Code = "P-HQ", Name = "Head office" });
        db.Users.AddRange(users);
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = PermissionResources.Branch, Action = PermissionActions.View, IsAllowed = true });
        foreach (var user in users)
        {
            db.UserRoles.Add(new() { UserId = user.Id, RoleId = role.Id });
            db.UserRoleScopePolicies.Add(new UserRoleScopePolicy
            {
                UserId = user.Id, RoleId = role.Id, DimensionType = ScopeDimensions.Branch, ScopeMode = ScopeModes.All
            });
        }
        await db.SaveChangesAsync();

        var audit = new AuditService(db);
        var permissions = new PermissionChecker(db);
        var attachments = new AttachmentService(db, permissions, new MemoryAttachmentStorage(), new CleanMalwareScanner(),
            Options.Create(new AttachmentPolicyOptions()));
        return (company, users, new PresenceService(db, new WorkspaceSelectionService(db, audit), permissions, attachments, audit), attachments);
    }

    private static ClaimsPrincipal PrincipalFor(ApplicationUser user) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.FullName)], "Test"));
}
