using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed partial class PaymentTermServiceTests
{
    [Fact]
    public async Task Create_generates_code_and_initial_active_schedule()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);

        var result = await service.CreateAsync(
            Principal(user),
            CreateCommand(
                PaymentTermDueBases.InvoiceDate,
                30));

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal("PTM0001", result.Code);
        var term = await db.PaymentTerms.SingleAsync();
        var line = await db.PaymentTermLines.SingleAsync();
        Assert.True(term.IsActive);
        Assert.Equal(100m, line.Percentage);
        Assert.Equal(30, line.DueDays);
        Assert.Contains(
            await db.AuditLogs.ToListAsync(),
            x => x.Action == "CREATE" &&
                 x.Resource == PermissionResources.PaymentTerm);
    }

    [Fact]
    public async Task Schedule_allocates_rounding_to_last_line_and_adjusts_business_days()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);
        var principal = Principal(user);
        var created = await service.CreateAsync(
            principal,
            CreateCommand(
                PaymentTermDueBases.InvoiceDate,
                0));
        Assert.True(created.Succeeded, created.Error);
        var term = await db.PaymentTerms.SingleAsync();
        term.IsActive = false;
        term.Version++;
        await db.SaveChangesAsync();
        var initial = await db.PaymentTermLines.SingleAsync();
        var deleted = await service.DeleteLineAsync(
            principal,
            new DeletePaymentTermLineCommand(
                initial.Id,
                initial.Version));
        Assert.True(deleted.Succeeded, deleted.Error);

        await AddLineAsync(
            service,
            db,
            principal,
            term,
            34m,
            PaymentTermDueBases.InvoiceDate,
            0,
            null);
        await AddLineAsync(
            service,
            db,
            principal,
            term,
            33m,
            PaymentTermDueBases.EndOfMonth,
            0,
            null);
        await AddLineAsync(
            service,
            db,
            principal,
            term,
            33m,
            PaymentTermDueBases.NextMonthDay,
            0,
            28);
        term.IsActive = true;
        term.Version++;
        await db.SaveChangesAsync();

        var schedule = await service.BuildScheduleAsync(
            new PaymentScheduleRequest(
                term.Id,
                PaymentTermAppliesTo.Sales,
                new DateOnly(2026, 1, 30),
                100.01m,
                2,
                new HashSet<DateOnly>
                {
                    new(2026, 2, 2)
                }));

        Assert.True(schedule.Succeeded, schedule.Error);
        Assert.Equal(
            [34.00m, 33.00m, 33.01m],
            schedule.Installments.Select(x => x.Amount));
        Assert.Equal(
            100.01m,
            schedule.Installments.Sum(x => x.Amount));
        Assert.Equal(
            new DateOnly(2026, 1, 30),
            schedule.Installments[0].DueDate);
        Assert.Equal(
            new DateOnly(2026, 2, 3),
            schedule.Installments[1].DueDate);
        Assert.Equal(
            new DateOnly(2026, 3, 2),
            schedule.Installments[2].DueDate);
    }

    [Fact]
    public async Task Active_term_locks_line_changes_and_inactive_total_cannot_exceed_one_hundred()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);
        var principal = Principal(user);
        var created = await service.CreateAsync(
            principal,
            CreateCommand(
                PaymentTermDueBases.InvoiceDate,
                30));
        var term = await db.PaymentTerms.SingleAsync();

        var locked = await service.CreateLineAsync(
            principal,
            new CreatePaymentTermLineCommand(
                term.Id,
                term.Version,
                10m,
                PaymentTermDueBases.InvoiceDate,
                60,
                null,
                null));
        Assert.False(locked.Succeeded);
        Assert.Contains("Nonaktifkan", locked.Error);

        term.IsActive = false;
        term.Version++;
        await db.SaveChangesAsync();
        var exceeds = await service.CreateLineAsync(
            principal,
            new CreatePaymentTermLineCommand(
                term.Id,
                term.Version,
                1m,
                PaymentTermDueBases.InvoiceDate,
                60,
                null,
                null));
        Assert.False(exceeds.Succeeded);
        Assert.Contains("melebihi 100", exceeds.Error);
    }

    [Fact]
    public async Task DbContext_rejects_reactivation_when_installment_is_incomplete()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);
        var principal = Principal(user);
        await service.CreateAsync(
            principal,
            CreateCommand(
                PaymentTermDueBases.InvoiceDate,
                30));
        var term = await db.PaymentTerms.SingleAsync();
        term.IsActive = false;
        term.Version++;
        await db.SaveChangesAsync();
        var line = await db.PaymentTermLines.SingleAsync();
        var deleted = await service.DeleteLineAsync(
            principal,
            new DeletePaymentTermLineCommand(
                line.Id,
                line.Version));
        Assert.True(deleted.Succeeded, deleted.Error);

        term.IsActive = true;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        Assert.Contains("tepat 100%", exception.Message);
    }

    [Fact]
    public async Task Schedule_rejects_document_kind_outside_term_scope()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var service = Service(db);
        var command = CreateCommand(
            PaymentTermDueBases.InvoiceDate,
            30) with
        {
            AppliesTo = PaymentTermAppliesTo.Purchase
        };
        var created = await service.CreateAsync(
            Principal(user),
            command);

        var result = await service.BuildScheduleAsync(
            new PaymentScheduleRequest(
                created.EntityId!.Value,
                PaymentTermAppliesTo.Sales,
                new DateOnly(2026, 7, 27),
                100m,
                2));

        Assert.False(result.Succeeded);
        Assert.Contains("tidak berlaku", result.Error);
    }

    [Fact]
    public async Task Archive_requires_delete_permission_and_preserves_schedule_history()
    {
        await using var db = CreateDatabase();
        var user = await SeedUserAsync(db);
        var principal = Principal(user);
        var service = Service(db);
        var created = await service.CreateAsync(
            principal,
            CreateCommand(
                PaymentTermDueBases.InvoiceDate,
                30));
        var term = await db.PaymentTerms.SingleAsync();
        var denied = await Service(
                db,
                new DenyDeletePermissionChecker())
            .SoftDeleteAsync(
                principal,
                term.Id,
                term.Version);
        Assert.False(denied.Succeeded);
        Assert.False(term.IsDeleted);

        var archived = await service.SoftDeleteAsync(
            principal,
            term.Id,
            term.Version);

        Assert.True(archived.Succeeded, archived.Error);
        Assert.True(term.IsDeleted);
        Assert.False(term.IsActive);
        Assert.Single(await db.PaymentTermLines.ToListAsync());
    }

    private static async Task AddLineAsync(
        PaymentTermService service,
        ApplicationDbContext db,
        ClaimsPrincipal principal,
        PaymentTerm term,
        decimal percentage,
        string dueBasis,
        int dueDays,
        int? dayOfMonth)
    {
        await db.Entry(term).ReloadAsync();
        var result = await service.CreateLineAsync(
            principal,
            new CreatePaymentTermLineCommand(
                term.Id,
                term.Version,
                percentage,
                dueBasis,
                dueDays,
                dayOfMonth,
                $"Line {percentage}"));
        Assert.True(result.Succeeded, result.Error);
    }

    private static CreatePaymentTermCommand CreateCommand(
        string dueBasis,
        int dueDays) =>
        new(
            null,
            "Net Test",
            PaymentTermAppliesTo.Both,
            PaymentTermBusinessDayAdjustments.NextBusinessDay,
            "Payment term test",
            null,
            dueBasis,
            dueDays,
            dueBasis == PaymentTermDueBases.NextMonthDay
                ? 15
                : null,
            "Pelunasan");

    private static PaymentTermService Service(
        ApplicationDbContext db,
        IPermissionChecker? permissionChecker = null)
    {
        permissionChecker ??=
            new AllowAllPermissionChecker();
        return new PaymentTermService(
            db,
            permissionChecker,
            new MasterCodeService(db),
            new AuditService(db));
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<ApplicationUser> SeedUserAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "payment-term-tester",
            NormalizedUserName = "PAYMENT-TERM-TESTER",
            Email = "payment-term@example.test",
            NormalizedEmail = "PAYMENT-TERM@EXAMPLE.TEST",
            EmailCanonical = "payment-term@example.test",
            FullName = "Payment Term Tester",
            Status = UserStatuses.Active
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static ClaimsPrincipal Principal(
        ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(
                ClaimTypes.NameIdentifier,
                user.Id.ToString()),
            new Claim(
                ClaimTypes.Name,
                user.UserName!)
        ], "Test"));

    private sealed class AllowAllPermissionChecker :
        IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed class DenyDeletePermissionChecker :
        IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(
                action != PermissionActions.Delete);
    }
}
