using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Workflow;

namespace SOP.Tests;

public sealed partial class FiscalCalendarServiceTests
{
    [Fact]
    public async Task Sales_closing_includes_both_calendar_boundaries_but_excludes_next_period()
    {
        await using var db=CreateDatabase();var seed=await SeedAsync(db);var service=Service(db);
        Assert.True((await service.CreateYearAsync(Principal(seed.User),CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var period=await db.FiscalPeriods.SingleAsync(x=>x.PeriodNo==1);
        var start=BusinessDateClock.CalendarDateUtc(period.StartDate.ToDateTime(TimeOnly.MinValue));
        var next=BusinessDateClock.CalendarDateUtc(period.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue));
        foreach(var date in new[]{start,next.AddTicks(-1),next})
            db.Quotations.Add(new SOPMODEL.Entities.Sales.Quotation {Number="QT-"+date.Ticks,
                QuotationDate=date,ValidUntil=date.AddDays(1),Status="Draft",CreatedBy=seed.User.Id});
        await db.SaveChangesAsync();
        var check=await service.ValidateClosingChecklistAsync(period.Id,FiscalModules.Sales);
        Assert.False(check.Succeeded);
        Assert.Equal(2,Assert.Single(check.Issues).IssueCount);
    }

    [Fact]
    public async Task Create_year_generates_monthly_periods_and_module_locks()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var result = await Service(db).CreateYearAsync(
            Principal(seed.User),
            CreateCommand(FiscalCalendarTypes.Monthly));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("FY0001", result.Code);
        var year = await db.FiscalYears.SingleAsync();
        Assert.Equal(12, await db.FiscalPeriods.CountAsync(x =>
            x.FiscalYearId == year.Id));
        Assert.Equal(48, await db.FiscalPeriodModuleLocks.CountAsync());
    }

    [Fact]
    public async Task Four_four_five_calendar_creates_twelve_periods()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var result = await Service(db).CreateYearAsync(
            Principal(seed.User),
            CreateCommand(FiscalCalendarTypes.FourFourFive));

        Assert.True(result.Succeeded, result.Error);
        var year = await db.FiscalYears.SingleAsync();
        var periods = await db.FiscalPeriods
            .Where(x => x.FiscalYearId == year.Id)
            .OrderBy(x => x.PeriodNo)
            .ToListAsync();
        Assert.Equal(12, periods.Count);
        Assert.Equal(year.EndDate, periods[^1].EndDate);
    }

    [Fact]
    public async Task Open_year_rejects_gap_or_overlap_periods()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateYearAsync(
            principal, CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var year = await db.FiscalYears.SingleAsync();
        var period = await db.FiscalPeriods
            .Where(x => x.FiscalYearId == year.Id && x.PeriodNo == 2)
            .SingleAsync();
        period.StartDate = period.StartDate.AddDays(1);
        period.Version++;
        await db.SaveChangesAsync();

        var opened = await service.OpenYearAsync(
            principal, year.Id, year.Version);

        Assert.False(opened.Succeeded);
        Assert.Contains("gap", opened.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Closing_with_open_inventory_document_creates_task_and_blocks()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateYearAsync(
            principal, CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var year = await db.FiscalYears.SingleAsync();
        Assert.True((await service.OpenYearAsync(
            principal, year.Id, year.Version)).Succeeded);
        var period = await db.FiscalPeriods
            .Where(x => x.FiscalYearId == year.Id && x.PeriodNo == 1)
            .SingleAsync();
        db.InventoryTransfers.Add(new InventoryTransfer
        {
            Number = "TR-FISCAL-001",
            SourceWarehouseId = Guid.NewGuid(),
            DestinationWarehouseId = Guid.NewGuid(),
            TransferDate = period.StartDate.AddDays(1),
            Status = "Draft"
        });
        await db.SaveChangesAsync();
        var moduleLock = await db.FiscalPeriodModuleLocks.SingleAsync(x =>
            x.FiscalPeriodId == period.Id &&
            x.Module == FiscalModules.Inventory);

        var closed = await service.ChangeModuleLockAsync(
            principal,
            new ChangeFiscalModuleLockCommand(
                moduleLock.Id,
                moduleLock.Version,
                FiscalPeriodStatuses.SoftClosed,
                "Month-end close."));

        Assert.False(closed.Succeeded);
        Assert.Single(await db.FiscalClosingChecklistItems.ToListAsync());
        Assert.Single(await db.WorkTasks.Where(x =>
            x.Resource == PermissionResources.FiscalPeriod).ToListAsync());
        Assert.Single(await db.Notifications.ToListAsync());
    }

    [Fact]
    public async Task Soft_closed_posting_requires_post_permission_and_reason()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var principal = Principal(seed.User);
        var service = Service(db);
        Assert.True((await service.CreateYearAsync(
            principal, CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var year = await db.FiscalYears.SingleAsync();
        Assert.True((await service.OpenYearAsync(
            principal, year.Id, year.Version)).Succeeded);
        var period = await db.FiscalPeriods
            .Where(x => x.FiscalYearId == year.Id && x.PeriodNo == 1)
            .SingleAsync();
        var moduleLock = await db.FiscalPeriodModuleLocks.SingleAsync(x =>
            x.FiscalPeriodId == period.Id &&
            x.Module == FiscalModules.Finance);
        var closed = await service.ChangeModuleLockAsync(
            principal,
            new ChangeFiscalModuleLockCommand(
                moduleLock.Id,
                moduleLock.Version,
                FiscalPeriodStatuses.SoftClosed,
                "Soft close."));
        Assert.True(closed.Succeeded, closed.Error);

        var denied = await Service(db, postAllowed: false).CheckPostingAsync(
            principal,
            new FiscalPostingCheckRequest(
                period.StartDate,
                FiscalModules.Finance,
                true,
                "Late accrual."));
        Assert.False(denied.Allowed);

        var allowed = await Service(db).CheckPostingAsync(
            principal,
            new FiscalPostingCheckRequest(
                period.StartDate,
                FiscalModules.Finance,
                true,
                "Late accrual.",
                PermissionResources.FiscalPeriod,
                period.Id));
        Assert.True(allowed.Allowed, allowed.Error);
        Assert.True(allowed.RequiresExceptionAudit);
        Assert.Single(await db.FiscalPostingExceptions.ToListAsync());
    }

    [Fact]
    public async Task Reopen_requires_administrator_decision()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var principal = Principal(seed.User);
        var service = Service(db);
        Assert.True((await service.CreateYearAsync(
            principal, CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var year = await db.FiscalYears.SingleAsync();
        Assert.True((await service.OpenYearAsync(
            principal, year.Id, year.Version)).Succeeded);
        var period = await db.FiscalPeriods
            .Where(x => x.FiscalYearId == year.Id && x.PeriodNo == 1)
            .SingleAsync();
        var moduleLock = await db.FiscalPeriodModuleLocks.SingleAsync(x =>
            x.FiscalPeriodId == period.Id &&
            x.Module == FiscalModules.Finance);
        Assert.True((await service.ChangeModuleLockAsync(
            principal,
            new ChangeFiscalModuleLockCommand(
                moduleLock.Id,
                moduleLock.Version,
                FiscalPeriodStatuses.HardClosed,
                "Hard close."))).Succeeded);
        await db.Entry(moduleLock).ReloadAsync();

        var requested = await service.RequestReopenAsync(
            principal,
            moduleLock.Id,
            moduleLock.Version,
            "Correction needed.");
        Assert.True(requested.Succeeded, requested.Error);
        var request = await db.FiscalPeriodReopenRequests.SingleAsync();

        var denied = await service.DecideReopenAsync(
            principal,
            request.Id,
            request.Version,
            approve: true,
            note: "ok");
        Assert.False(denied.Succeeded);

        var approved = await service.DecideReopenAsync(
            Principal(seed.User, administrator: true),
            request.Id,
            request.Version,
            approve: true,
            note: "Approved.");
        Assert.True(approved.Succeeded, approved.Error);
        await db.Entry(moduleLock).ReloadAsync();
        Assert.Equal(FiscalPeriodStatuses.Open, moduleLock.Status);
    }

    [Fact]
    public async Task Period_edit_is_allowed_only_while_year_is_draft()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var principal = Principal(seed.User);
        Assert.True((await service.CreateYearAsync(
            principal, CreateCommand(FiscalCalendarTypes.Monthly))).Succeeded);
        var year = await db.FiscalYears.SingleAsync();
        var period = await db.FiscalPeriods
            .Where(x => x.FiscalYearId == year.Id && x.PeriodNo == 1)
            .SingleAsync();
        var updated = await service.UpdatePeriodAsync(
            principal,
            new UpdateFiscalPeriodCommand(
                period.Id,
                period.Version,
                "January Close",
                period.StartDate,
                period.EndDate));
        Assert.True(updated.Succeeded, updated.Error);
        await db.Entry(period).ReloadAsync();
        Assert.Equal("January Close", period.Name);

        Assert.True((await service.OpenYearAsync(
            principal, year.Id, year.Version)).Succeeded);
        await db.Entry(period).ReloadAsync();
        var blocked = await service.UpdatePeriodAsync(
            principal,
            new UpdateFiscalPeriodCommand(
                period.Id,
                period.Version,
                "Locked",
                period.StartDate,
                period.EndDate));
        Assert.False(blocked.Succeeded);
    }

    private static CreateFiscalYearCommand CreateCommand(string type) => new(
        "FY-TEST",
        "Fiscal Year Test",
        type,
        new DateOnly(2026, 1, 1),
        new DateOnly(2026, 12, 31));

    private static FiscalCalendarService Service(
        ApplicationDbContext db,
        bool postAllowed = true) => new(
        db,
        new TestPermissionChecker(postAllowed),
        new MasterCodeService(db),
        new TransactionNumberService(db),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options);

    private static async Task<Seed> SeedAsync(ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "fiscal-tester",
            NormalizedUserName = "FISCAL-TESTER",
            Email = "fiscal@example.test",
            NormalizedEmail = "FISCAL@EXAMPLE.TEST",
            EmailCanonical = "fiscal@example.test",
            FullName = "Fiscal Tester",
            Status = UserStatuses.Active
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return new(user);
    }

    private static ClaimsPrincipal Principal(
        ApplicationUser user,
        bool administrator = false)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName!)
        };
        if (administrator)
        {
            claims.Add(new Claim(ClaimTypes.Role, "Administrator"));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private sealed class TestPermissionChecker(bool postAllowed)
        : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action)
        {
            if (resource == PermissionResources.FiscalPeriod &&
                action == PermissionActions.Post)
            {
                return Task.FromResult(postAllowed);
            }
            return Task.FromResult(true);
        }
    }

    private sealed record Seed(ApplicationUser User);
}
