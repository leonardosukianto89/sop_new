using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Service;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Service;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Service;

namespace SOP.Tests;

public sealed class ServiceCaseServiceTests
{
    [Fact]
    public async Task Date_time_local_target_is_stored_as_UTC_in_company_timezone()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var local = DateTime.SpecifyKind(DateTime.UtcNow.AddDays(2), DateTimeKind.Unspecified);
        var result = await Service(db).CreateAsync(Command(seed, "Local schedule") with { TargetResolutionAt = local }, Principal(seed.Owner));
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var saved = await db.ServiceCases.SingleAsync();
        Assert.Equal(BusinessDateClock.ToUtc(local, "Asia/Jakarta"), saved.TargetResolutionAt);
        Assert.Equal(DateTimeKind.Utc, saved.TargetResolutionAt!.Value.Kind);
    }

    [Fact]
    public async Task Create_update_transfer_resolve_and_close_case()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var created = await service.CreateAsync(
            new CreateServiceCaseCommand(
                seed.Partner.Id,
                seed.Owner.Id,
                "Mesin produksi tidak dapat menyala",
                "Panel mesin menampilkan alarm setelah listrik padam.",
                ServiceCasePriorities.High,
                ServiceCaseOrigins.Phone,
                "Budi",
                "budi@example.co.id",
                "+62 812 0000 0000",
                DateTime.UtcNow.AddDays(1),
                "{}"),
            Principal(seed.Owner));

        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("CASE00001", created.Number);

        var serviceCase = await db.ServiceCases.SingleAsync();
        var updated = await service.UpdateAsync(
            new UpdateServiceCaseCommand(
                serviceCase.Id,
                seed.Partner.Id,
                "Mesin produksi gagal start",
                "Panel mesin menampilkan alarm E-10 setelah listrik padam.",
                ServiceCasePriorities.Urgent,
                ServiceCaseOrigins.Phone,
                "Budi",
                "budi@example.co.id",
                "+62 812 0000 0000",
                serviceCase.ReportedAt.AddHours(8),
                serviceCase.Version),
            Principal(seed.Owner));
        Assert.True(updated.Succeeded, string.Join("; ", updated.Errors ?? []));

        await db.Entry(serviceCase).ReloadAsync();
        var transferred = await service.TransferOwnerAsync(
            new TransferServiceCaseOwnerCommand(
                serviceCase.Id,
                seed.NewOwner.Id,
                "Dialihkan ke teknisi senior.",
                serviceCase.Version),
            Principal(seed.Owner));
        Assert.True(transferred.Succeeded, string.Join("; ", transferred.Errors ?? []));

        await db.Entry(serviceCase).ReloadAsync();
        var inProgress = await service.ChangeStatusAsync(
            new ChangeServiceCaseStatusCommand(
                serviceCase.Id,
                ServiceCaseStatuses.InProgress,
                null,
                serviceCase.Version),
            Principal(seed.NewOwner));
        Assert.True(inProgress.Succeeded, string.Join("; ", inProgress.Errors ?? []));

        await db.Entry(serviceCase).ReloadAsync();
        var resolved = await service.ChangeStatusAsync(
            new ChangeServiceCaseStatusCommand(
                serviceCase.Id,
                ServiceCaseStatuses.Resolved,
                "Power supply diganti dan mesin berhasil diuji.",
                serviceCase.Version),
            Principal(seed.NewOwner));
        Assert.True(resolved.Succeeded, string.Join("; ", resolved.Errors ?? []));

        await db.Entry(serviceCase).ReloadAsync();
        var closed = await service.ChangeStatusAsync(
            new ChangeServiceCaseStatusCommand(
                serviceCase.Id,
                ServiceCaseStatuses.Closed,
                null,
                serviceCase.Version),
            Principal(seed.NewOwner));
        Assert.True(closed.Succeeded, string.Join("; ", closed.Errors ?? []));

        await db.Entry(serviceCase).ReloadAsync();
        Assert.Equal(ServiceCaseStatuses.Closed, serviceCase.Status);
        Assert.Equal(ServiceCasePriorities.Urgent, serviceCase.Priority);
        Assert.Equal(seed.NewOwner.Id, serviceCase.OwnerUserId);
        Assert.NotNull(serviceCase.ResolvedAt);
        Assert.NotNull(serviceCase.ClosedAt);
        Assert.Equal(6, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Case));
    }

    [Fact]
    public async Task Duplicate_open_subject_for_same_partner_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var command = Command(seed, "Gangguan koneksi internet");

        Assert.True((await service.CreateAsync(
            command,
            Principal(seed.Owner))).Succeeded);
        var duplicate = await service.CreateAsync(
            command with { Subject = "gangguan koneksi INTERNET" },
            Principal(seed.Owner));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("subject yang sama", string.Join("; ", duplicate.Errors ?? []));
    }

    [Fact]
    public async Task Invalid_transition_and_stale_version_are_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var created = await service.CreateAsync(
            Command(seed, "Printer tidak merespons"),
            Principal(seed.Owner));
        Assert.True(created.Succeeded);

        var invalid = await service.ChangeStatusAsync(
            new ChangeServiceCaseStatusCommand(
                created.Id!.Value,
                ServiceCaseStatuses.Closed,
                "Langsung ditutup.",
                created.Version!.Value),
            Principal(seed.Owner));
        Assert.False(invalid.Succeeded);
        Assert.Contains("tidak valid", string.Join("; ", invalid.Errors ?? []));

        var stale = await service.UpdateAsync(
            new UpdateServiceCaseCommand(
                created.Id.Value,
                seed.Partner.Id,
                "Printer tidak merespons",
                "Printer offline.",
                ServiceCasePriorities.Medium,
                ServiceCaseOrigins.Email,
                null,
                null,
                null,
                DateTime.UtcNow.AddDays(1),
                99),
            Principal(seed.Owner));
        Assert.False(stale.Succeeded);
        Assert.StartsWith(
            "VERSION_CONFLICT",
            string.Join("; ", stale.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_requires_resolution_audit_and_note()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        db.ServiceCases.Add(new ServiceCase
        {
            BusinessPartnerId = seed.Partner.Id,
            OwnerUserId = seed.Owner.Id,
            Number = "CASE00001",
            Subject = "Invalid resolved case",
            Description = "Case sengaja invalid untuk menguji invariant.",
            Status = ServiceCaseStatuses.Resolved,
            Priority = ServiceCasePriorities.Medium,
            Origin = ServiceCaseOrigins.Internal,
            ReportedAt = DateTime.UtcNow,
            CreatedBy = seed.Owner.Id,
            UpdatedBy = seed.Owner.Id
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("resolution audit", exception.Message);
    }

    private static CreateServiceCaseCommand Command(
        SeedState seed,
        string subject) => new(
        seed.Partner.Id,
        seed.Owner.Id,
        subject,
        "Deskripsi gangguan customer.",
        ServiceCasePriorities.Medium,
        ServiceCaseOrigins.Email,
        null,
        "support@example.co.id",
        null,
        DateTime.UtcNow.AddDays(1),
        "{}");

    private static ServiceCaseService Service(ApplicationDbContext db) => new(
        db,
        new AllowAllPermissionChecker(),
        new TransactionNumberService(db),
        new AuditService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedState> SeedAsync(ApplicationDbContext db)
    {
        var owner = User("case.owner");
        var newOwner = User("case.new.owner");
        var partner = new BusinessPartner
        {
            Code = "BP-CASE-01",
            Name = "PT Customer Service",
            PartnerType = "Customer",
            IsActive = true
        };
        db.Users.AddRange(owner, newOwner);
        db.BusinessPartners.Add(partner);
        await db.SaveChangesAsync();
        return new SeedState(owner, newOwner, partner);
    }

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        Email = name + "@example.co.id",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) => new(
        new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName)
            ],
            "Test"));

    private sealed class AllowAllPermissionChecker : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) =>
            Task.FromResult(true);
    }

    private sealed record SeedState(
        ApplicationUser Owner,
        ApplicationUser NewOwner,
        BusinessPartner Partner);
}
