using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Core;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOP.Tests;

public sealed class PositionServiceTests
{
    [Fact]
    public async Task Update_changes_header_and_rejects_stale_version()
    {
        await using var db = CreateDatabase();
        var actor = User("actor");
        var company = Company(actor.Id);
        db.Users.Add(actor);
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var service = Service(db);
        var created = await CreateAsync(service, actor, company.Id, "Original");

        var updated = await service.UpdateAsync(
            Principal(actor),
            new UpdatePositionCommand(
                created.PositionId!.Value, created.Version!.Value, company.Id,
                null, "REF-NEW", "Updated", "Description", 2, true, "Note", false));
        var stale = await service.UpdateAsync(
            Principal(actor),
            new UpdatePositionCommand(
                created.PositionId.Value, created.Version.Value, company.Id,
                null, null, "Stale", null, 1, false, null));

        Assert.True(updated.Succeeded, updated.Error);
        Assert.Equal(2, updated.Version);
        Assert.False(stale.Succeeded);
        Assert.StartsWith("VERSION_CONFLICT", stale.Error);
        Assert.Equal("Updated", (await db.Positions.FindAsync(created.PositionId.Value))!.Name);
        Assert.False((await db.Positions.FindAsync(created.PositionId.Value))!.IsActive);
    }

    [Fact]
    public async Task Parent_hierarchy_rejects_cycles()
    {
        await using var db = CreateDatabase();
        var actor = User("actor");
        var company = Company(actor.Id);
        db.Users.Add(actor);
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var service = Service(db);
        var first = await CreateAsync(service, actor, company.Id, "First");
        var second = await CreateAsync(service, actor, company.Id, "Second");
        var third = await CreateAsync(service, actor, company.Id, "Third");

        Assert.True((await service.AddParentAsync(
            Principal(actor),
            new AddPositionParentCommand(
                first.PositionId!.Value,
                second.PositionId!.Value,
                new DateOnly(2026, 1, 1),
                new DateOnly(9999, 12, 31),
                first.Version!.Value))).Succeeded);
        Assert.True((await service.AddParentAsync(
            Principal(actor),
            new AddPositionParentCommand(
                second.PositionId.Value,
                third.PositionId!.Value,
                new DateOnly(2026, 1, 1),
                new DateOnly(9999, 12, 31),
                second.Version!.Value))).Succeeded);
        var thirdVersion = await db.Positions
            .Where(x => x.Id == third.PositionId)
            .Select(x => x.Version)
            .SingleAsync();

        var cycle = await service.AddParentAsync(
            Principal(actor),
            new AddPositionParentCommand(
                third.PositionId.Value,
                first.PositionId.Value,
                new DateOnly(2026, 1, 1),
                new DateOnly(9999, 12, 31),
                thirdVersion));

        Assert.False(cycle.Succeeded);
        Assert.Contains("cycle", cycle.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task User_can_have_only_one_overlapping_primary_position()
    {
        await using var db = CreateDatabase();
        var actor = User("actor");
        var employee = User("employee");
        var company = Company(actor.Id);
        db.Users.AddRange(actor, employee);
        db.Companies.Add(company);
        await db.SaveChangesAsync();
        var service = Service(db);
        var first = await CreateAsync(service, actor, company.Id, "First");
        var second = await CreateAsync(service, actor, company.Id, "Second");
        var from = new DateOnly(2026, 1, 1);
        var to = new DateOnly(9999, 12, 31);

        var assigned = await service.AddUserAsync(
            Principal(actor),
            new AddUserPositionCommand(
                first.PositionId!.Value,
                employee.Id,
                null,
                true,
                from,
                to,
                first.Version!.Value));
        var blocked = await service.AddUserAsync(
            Principal(actor),
            new AddUserPositionCommand(
                second.PositionId!.Value,
                employee.Id,
                null,
                true,
                from,
                to,
                second.Version!.Value));

        Assert.True(assigned.Succeeded);
        Assert.False(blocked.Succeeded);
        Assert.Contains("primary", blocked.Error, StringComparison.OrdinalIgnoreCase);
    }

    private static Task<PositionCommandResult> CreateAsync(
        IPositionService service,
        ApplicationUser actor,
        Guid companyId,
        string name) =>
        service.CreateAsync(
            Principal(actor),
            new CreatePositionCommand(
                companyId,
                null,
                null,
                name,
                null,
                1,
                true,
                null));

    private static PositionService Service(ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db));

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser User(string name) => new()
    {
        Id = Guid.NewGuid(),
        UserName = name,
        NormalizedUserName = name.ToUpperInvariant(),
        Email = $"{name}@example.test",
        NormalizedEmail = $"{name}@example.test".ToUpperInvariant(),
        EmailCanonical = $"{name}@example.test",
        FullName = name,
        Status = UserStatuses.Active
    };

    private static Company Company(Guid actorId) => new()
    {
        Id = Guid.NewGuid(),
        Code = "CMP0001",
        DisplayName = "Test Company",
        LegalName = "Test Company",
        BaseCurrencyId = Guid.NewGuid(),
        Timezone = "Asia/Jakarta",
        DefaultLanguage = "id-ID",
        CreatedBy = actorId,
        UpdatedBy = actorId
    };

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
}
