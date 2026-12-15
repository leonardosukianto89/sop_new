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

public sealed class OpportunityServiceTests
{
    [Fact]
    public async Task Activity_edit_keeps_identity_and_creation_audit_with_parent_version_guard()
    {
        await using var db = CreateDatabase(); var seed = await SeedAsync(db);
        var opportunity = Opportunity(seed); db.Opportunities.Add(opportunity); await db.SaveChangesAsync();
        var service = Service(db); var user = Principal(seed.Owner);
        var added = await service.AddActivityAsync(new AddOpportunityActivityCommand(opportunity.Id,
            OpportunityActivityTypes.Call, "Initial call", OpportunityActivityStatuses.ToDo,
            new DateTime(2026, 11, 6, 14, 0, 0), "Before", opportunity.Version), user);
        Assert.True(added.Succeeded);
        var activity = await db.OpportunityActivities.SingleAsync(); var created = activity.CreatedAt;
        var command = new UpdateOpportunityActivityCommand(opportunity.Id, activity.Id, OpportunityActivityTypes.Meeting,
            "Updated meeting", OpportunityActivityStatuses.Done, new DateTime(2026, 11, 7, 15, 0, 0), "After", opportunity.Version);
        var result = await service.UpdateActivityAsync(command, user);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        Assert.Equal(created, activity.CreatedAt); Assert.Equal(seed.Owner.Id, activity.CreatedBy); Assert.Equal(1, activity.SequenceNumber);
        Assert.Equal("Updated meeting", activity.Subject); Assert.Equal(OpportunityActivityStatuses.Done, activity.Status);
        var audit = await db.AuditLogs.SingleAsync(x => x.Action == "UPDATE_ACTIVITY");
        Assert.Equal(opportunity.Id.ToString(), audit.EntityId); Assert.Contains("Initial call", audit.BeforeJson);
        Assert.Contains("Updated meeting", audit.AfterJson);
        Assert.False((await service.UpdateActivityAsync(command, user)).Succeeded);
        Assert.False((await service.UpdateActivityAsync(command with { ActivityId = Guid.NewGuid(), BaseVersion = opportunity.Version }, user)).Succeeded);
        Assert.True((await service.CloseAsync(new CloseOpportunityCommand(opportunity.Id, false, "Closed", opportunity.Version), user)).Succeeded);
        Assert.False((await service.UpdateActivityAsync(command with { BaseVersion = opportunity.Version }, user)).Succeeded);
    }

    [Fact]
    public async Task Create_update_transfer_activity_and_close_won()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);

        var created = await service.CreateAsync(
            new CreateOpportunityCommand(
                seed.Partner.Id,
                seed.Owner.Id,
                seed.Currency.Id,
                "Warehouse refresh project",
                OpportunityStages.Qualified,
                50,
                25_000_000m,
                new DateTime(2026, 8, 15),
                "Campaign",
                75,
                "{}"),
            Principal(seed.Owner));
        Assert.True(created.Succeeded, string.Join("; ", created.Errors ?? []));
        Assert.Equal("OPP0001", created.Number);

        var opportunity = await db.Opportunities.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, opportunity.ExpectedCloseDate.Kind);
        var staged = await service.UpdateStageAsync(
            new UpdateOpportunityStageCommand(
                opportunity.Id,
                OpportunityStages.Proposal,
                70,
                new DateTime(2026, 8, 20),
                opportunity.Version),
            Principal(seed.Owner));
        Assert.True(staged.Succeeded, string.Join("; ", staged.Errors ?? []));

        await db.Entry(opportunity).ReloadAsync();
        Assert.Equal(OpportunityStages.Proposal, opportunity.Stage);
        Assert.Equal(70, opportunity.Probability);
        Assert.Equal(OpportunityStatuses.Open, opportunity.Status);
        var stageAudit = await db.AuditLogs.SingleAsync(x => x.Action == "UPDATE_STAGE");
        Assert.Equal(opportunity.Id.ToString(), stageAudit.EntityId);
        Assert.Contains("Proposal", stageAudit.AfterJson);
        var transferred = await service.TransferOwnerAsync(
            new TransferOpportunityOwnerCommand(
                opportunity.Id,
                seed.NewOwner.Id,
                "Coverage pindah territory.",
                opportunity.Version),
            Principal(seed.Owner));
        Assert.True(transferred.Succeeded, string.Join("; ", transferred.Errors ?? []));

        await db.Entry(opportunity).ReloadAsync();
        var activity = await service.AddActivityAsync(
            new AddOpportunityActivityCommand(
                opportunity.Id,
                OpportunityActivityTypes.Meeting,
                "Bahas proposal",
                OpportunityActivityStatuses.ToDo,
                new DateTime(2026, 8, 1, 9, 0, 0),
                "Meeting dengan purchasing.",
                opportunity.Version),
            Principal(seed.NewOwner));
        Assert.True(activity.Succeeded, string.Join("; ", activity.Errors ?? []));

        await db.Entry(opportunity).ReloadAsync();
        var closed = await service.CloseAsync(
            new CloseOpportunityCommand(
                opportunity.Id,
                true,
                "Customer menyetujui paket.",
                opportunity.Version),
            Principal(seed.NewOwner));
        Assert.True(closed.Succeeded, string.Join("; ", closed.Errors ?? []));

        await db.Entry(opportunity).ReloadAsync();
        Assert.Equal(OpportunityStatuses.Won, opportunity.Status);
        Assert.Equal(OpportunityStages.Won, opportunity.Stage);
        Assert.Equal(100, opportunity.Probability);
        Assert.Equal(seed.NewOwner.Id, opportunity.OwnerUserId);
        Assert.NotNull(opportunity.ClosedAt);
        Assert.Equal(1, await db.OpportunityActivities.CountAsync());
        Assert.Equal(5, await db.AuditLogs.CountAsync(x =>
            x.Resource == PermissionResources.Opportunity));
    }

    [Fact]
    public async Task Duplicate_open_title_for_same_partner_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var service = Service(db);
        var command = new CreateOpportunityCommand(
            seed.Partner.Id,
            seed.Owner.Id,
            seed.Currency.Id,
            "Duplicate opportunity",
            OpportunityStages.Qualified,
            40,
            10_000_000m,
            new DateTime(2026, 8, 15),
            "Manual",
            50,
            "{}");

        Assert.True((await service.CreateAsync(
            command,
            Principal(seed.Owner))).Succeeded);
        var duplicate = await service.CreateAsync(
            command,
            Principal(seed.Owner));

        Assert.False(duplicate.Succeeded);
        Assert.Contains("title yang sama", string.Join("; ", duplicate.Errors ?? []));
    }

    [Fact]
    public async Task Stale_version_is_rejected()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var opportunity = Opportunity(seed);
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();

        var result = await Service(db).UpdateStageAsync(
            new UpdateOpportunityStageCommand(
                opportunity.Id,
                OpportunityStages.Proposal,
                60,
                new DateTime(2026, 8, 15),
                99),
            Principal(seed.Owner));

        Assert.False(result.Succeeded);
        Assert.StartsWith(
            "VERSION_CONFLICT",
            string.Join("; ", result.Errors ?? []));
    }

    [Fact]
    public async Task Db_context_requires_won_reason_and_closed_audit()
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var opportunity = Opportunity(seed);
        opportunity.Status = OpportunityStatuses.Won;
        opportunity.Stage = OpportunityStages.Won;
        opportunity.Probability = 100;
        db.Opportunities.Add(opportunity);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
        Assert.Contains("closed audit", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Close_without_reason_returns_validation_and_preserves_open_state(string? reason)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var opportunity = Opportunity(seed);
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();
        var version = opportunity.Version;
        var result = await Service(db).CloseAsync(
            new CloseOpportunityCommand(opportunity.Id, false, reason!, version), Principal(seed.Owner));
        Assert.False(result.Succeeded);
        Assert.Equal(OpportunityStatuses.Open, opportunity.Status);
        Assert.Equal(version, opportunity.Version);
        Assert.Null(opportunity.ClosedAt);
        Assert.Empty(await db.AuditLogs.ToListAsync());
    }
    [Theory]
    [InlineData(true, OpportunityStatuses.Won, 100)]
    [InlineData(false, OpportunityStatuses.Lost, 0)]
    public async Task Closed_opportunity_retains_outcome_and_rejects_stage_changes(
        bool won, string status, int probability)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        var opportunity = Opportunity(seed);
        db.Opportunities.Add(opportunity);
        await db.SaveChangesAsync();
        var service = Service(db);
        var actor = Principal(seed.Owner);
        var result = await service.CloseAsync(new(opportunity.Id, won, "QA decision", opportunity.Version), actor);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        await db.Entry(opportunity).ReloadAsync();
        Assert.Equal(status, opportunity.Status);
        Assert.Equal(probability, opportunity.Probability);
        Assert.NotNull(opportunity.ClosedAt);
        var edit = await service.UpdateStageAsync(
            new(opportunity.Id, OpportunityStages.Proposal, 50, new DateTime(2026, 8, 20), opportunity.Version), actor);
        Assert.False(edit.Succeeded);
        await db.Entry(opportunity).ReloadAsync();
        Assert.Equal(status, opportunity.Status);
    }

    private static OpportunityService Service(ApplicationDbContext db) => new(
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
        var owner = User("owner");
        var newOwner = User("new.owner");
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "PT Customer Demo",
            PartnerType = "Customer",
            IsActive = true
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            Name = "Rupiah",
            Symbol = "Rp",
            IsActive = true
        };
        db.Users.AddRange(owner, newOwner);
        db.BusinessPartners.Add(partner);
        db.Currencies.Add(currency);
        await db.SaveChangesAsync();
        return new SeedState(owner, newOwner, partner, currency);
    }

    private static Opportunity Opportunity(SeedState seed) => new()
    {
        BusinessPartnerId = seed.Partner.Id,
        OwnerUserId = seed.Owner.Id,
        CurrencyId = seed.Currency.Id,
        Number = "OPP0001",
        Title = "Existing opportunity",
        Stage = OpportunityStages.Qualified,
        Status = OpportunityStatuses.Open,
        Probability = 50,
        EstimatedValue = 10_000_000m,
        ExpectedCloseDate = new DateTime(2026, 8, 15),
        Source = "Manual",
        LeadScore = 50,
        CreatedBy = seed.Owner.Id,
        UpdatedBy = seed.Owner.Id
    };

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
        BusinessPartner Partner,
        Currency Currency);
}
