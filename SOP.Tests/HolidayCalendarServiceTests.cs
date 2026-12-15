using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed class HolidayCalendarServiceTests
{
    [Fact]
    public async Task Create_company_and_branch_holidays_resolves_effective_calendar()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var companyHoliday = await service.CreateAsync(
            Principal(seed.User),
            new CreateHolidayCalendarEventCommand(
                seed.Company.Id,
                null,
                new DateOnly(2026, 1, 1),
                "NEW-YEAR",
                "Tahun Baru",
                HolidayCalendarEventTypes.PublicHoliday,
                true,
                null));
        Assert.True(companyHoliday.Succeeded, companyHoliday.Error);
        Assert.Equal("HLD0001", companyHoliday.Code);
        var branchHoliday = await service.CreateAsync(
            Principal(seed.User),
            new CreateHolidayCalendarEventCommand(
                seed.Company.Id,
                seed.Branch.Id,
                new DateOnly(2026, 2, 15),
                "BRANCH-CUT",
                "Branch Cut Off",
                HolidayCalendarEventTypes.BranchHoliday,
                false,
                null));
        Assert.True(branchHoliday.Succeeded, branchHoliday.Error);

        var companyDates = await service.GetNonBusinessDatesAsync(
            new HolidayCalendarRequest(
                seed.Company.Id,
                null,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 2, 28)));
        var branchDates = await service.GetNonBusinessDatesAsync(
            new HolidayCalendarRequest(
                seed.Company.Id,
                seed.Branch.Id,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 2, 28)));
        var recurringNextYear = await service.GetNonBusinessDatesAsync(
            new HolidayCalendarRequest(
                seed.Company.Id,
                seed.Branch.Id,
                new DateOnly(2027, 1, 1),
                new DateOnly(2027, 1, 2)));

        Assert.True(companyDates.Succeeded, companyDates.Error);
        Assert.Contains(new DateOnly(2026, 1, 1), companyDates.NonBusinessDates);
        Assert.DoesNotContain(new DateOnly(2026, 2, 15), companyDates.NonBusinessDates);
        Assert.True(branchDates.Succeeded, branchDates.Error);
        Assert.Contains(new DateOnly(2026, 1, 1), branchDates.NonBusinessDates);
        Assert.Contains(new DateOnly(2026, 2, 15), branchDates.NonBusinessDates);
        Assert.Contains(new DateOnly(2027, 1, 1), recurringNextYear.NonBusinessDates);
    }

    [Fact]
    public async Task Duplicate_scope_date_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var first = await service.CreateAsync(
            Principal(seed.User),
            new CreateHolidayCalendarEventCommand(
                seed.Company.Id,
                null,
                new DateOnly(2026, 5, 1),
                null,
                "Hari Buruh",
                HolidayCalendarEventTypes.PublicHoliday,
                true,
                null));
        Assert.True(first.Succeeded, first.Error);

        var duplicate = await service.CreateAsync(
            Principal(seed.User),
            new CreateHolidayCalendarEventCommand(
                seed.Company.Id,
                null,
                new DateOnly(2026, 5, 1),
                null,
                "Duplicate",
                HolidayCalendarEventTypes.CompanyHoliday,
                false,
                null));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("sudah ada", duplicate.Error);
    }

    [Fact]
    public async Task Branch_holiday_requires_matching_branch_company()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var otherCompany = new Company
        {
            Code = "CMP0002",
            DisplayName = "Other",
            LegalName = "Other Company",
            BaseCurrencyId = Guid.NewGuid()
        };
        var wrongBranch = new Branch
        {
            CompanyId = otherCompany.Id,
            Code = "BR0002",
            Name = "Other Branch",
            Address = "Other"
        };
        db.AddRange(otherCompany, wrongBranch);
        await db.SaveChangesAsync();

        var result = await Service(db).CreateAsync(
            Principal(seed.User),
            new CreateHolidayCalendarEventCommand(
                seed.Company.Id,
                wrongBranch.Id,
                new DateOnly(2026, 6, 1),
                null,
                "Wrong Branch",
                HolidayCalendarEventTypes.BranchHoliday,
                false,
                null));

        Assert.False(result.Succeeded);
        Assert.Contains("bukan milik Company", result.Error);
    }

    [Fact]
    public async Task Db_context_rejects_physical_delete()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var item = new HolidayCalendarEvent
        {
            Code = "HLD0001",
            Name = "Tahun Baru",
            CompanyId = seed.Company.Id,
            HolidayDate = new DateOnly(2026, 1, 1),
            HolidayType = HolidayCalendarEventTypes.PublicHoliday,
            CreatedBy = seed.User.Id,
            UpdatedBy = seed.User.Id
        };
        db.HolidayCalendarEvents.Add(item);
        await db.SaveChangesAsync();
        db.HolidayCalendarEvents.Remove(item);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("diarsipkan", exception.Message);
    }

    private static HolidayCalendarService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<Seed> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "holiday-tester",
            NormalizedUserName = "HOLIDAY-TESTER",
            Email = "holiday@example.test",
            NormalizedEmail = "HOLIDAY@EXAMPLE.TEST",
            EmailCanonical = "holiday@example.test",
            FullName = "Holiday Tester",
            Status = UserStatuses.Active
        };
        var company = new Company
        {
            Code = "CMP0001",
            DisplayName = "Demo Company",
            LegalName = "Demo Company Legal",
            BaseCurrencyId = Guid.NewGuid()
        };
        var branch = new Branch
        {
            CompanyId = company.Id,
            Code = "BR0001",
            Name = "Jakarta",
            Address = "Jakarta"
        };
        db.AddRange(user, company, branch);
        await db.SaveChangesAsync();
        return new Seed(user, company, branch);
    }

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed record Seed(
        ApplicationUser User,
        Company Company,
        Branch Branch);
}
