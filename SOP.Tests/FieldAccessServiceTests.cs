using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOP.Tests;

public sealed class FieldAccessServiceTests
{
    [Fact]
    public async Task Sensitive_field_is_masked_and_read_only_is_enforced()
    {
        await using var db = CreateDatabase();
        var role = new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Code = "RL9001",
            Name = "Masked Role",
            NormalizedName = "MASKED ROLE"
        };
        var field = new FieldDefinition
        {
            Resource = PermissionResources.User,
            FieldKey = "email",
            Name = "Email",
            IsSensitive = true
        };
        var user = User(role.Id, isBuiltin: false);
        db.Roles.Add(role);
        db.Users.Add(user);
        db.FieldDefinitions.Add(field);
        db.RoleFieldAccesses.Add(new RoleFieldAccess
        {
            RoleId = role.Id,
            FieldDefinitionId = field.Id,
            TableVisible = true,
            FormVisible = true,
            IsReadOnly = true,
            CanViewUnmasked = false
        });
        await db.SaveChangesAsync();

        var policy = await new FieldAccessService(db).GetPolicyAsync(
            Principal(user), PermissionResources.User);

        Assert.Equal(
            "se***@example.test",
            policy.ProtectTable("email", "secret@example.test"));
        Assert.False(policy.CanEdit("email"));
    }

    [Fact]
    public async Task Builtin_admin_unmasked_access_is_audited()
    {
        await using var db = CreateDatabase();
        var field = new FieldDefinition
        {
            Resource = PermissionResources.User,
            FieldKey = "email",
            Name = "Email",
            IsSensitive = true
        };
        var user = User(null, isBuiltin: true);
        db.Users.Add(user);
        db.FieldDefinitions.Add(field);
        await db.SaveChangesAsync();

        var policy = await new FieldAccessService(db).GetPolicyAsync(
            Principal(user),
            PermissionResources.User,
            auditUnmasked: true,
            contextEntityId: user.Id.ToString());

        Assert.Equal(
            "secret@example.test",
            policy.Protect("email", "secret@example.test"));
        var audit = await db.AuditLogs.SingleAsync();
        Assert.Equal("VIEW_UNMASKED", audit.Action);
        Assert.True(audit.IsSensitive);
    }

    [Fact]
    public async Task GetPolicy_uses_api_client_role_field_access()
    {
        await using var db = CreateDatabase();
        var role = new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Code = "RLAPI",
            Name = "API Journal Role",
            NormalizedName = "API JOURNAL ROLE"
        };
        var client = new ApiClient
        {
            ClientId = "sop_cli_field_test",
            Name = "Field Test Client",
            SecretHash = "hash",
            SecretHint = "hint",
            RoleId = role.Id,
            Status = ApiClientStatuses.Active,
            ValidFrom = DateTime.UtcNow.AddDays(-1),
            ValidUntil = DateTime.UtcNow.AddDays(1)
        };
        var number = Field("number", "Number");
        var description = Field("description", "Description");
        db.Roles.Add(role);
        db.ApiClients.Add(client);
        db.FieldDefinitions.AddRange(number, description);
        db.RoleFieldAccesses.AddRange(
            Access(role.Id, number.Id, tableVisible: true, formVisible: true),
            Access(role.Id, description.Id, tableVisible: false, formVisible: false));
        await db.SaveChangesAsync();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(IntegrationClaimTypes.ApiClientId, client.Id.ToString()),
                new Claim(IntegrationClaimTypes.ApiClientKey, client.ClientId),
                new Claim(ClaimTypes.Name, client.Name)
            ],
            "SOP_API"));

        var policy = await new FieldAccessService(db).GetPolicyAsync(
            principal,
            PermissionResources.GeneralJournal);

        Assert.True(policy.IsFormVisible("number"));
        Assert.True(policy.IsTableVisible("number"));
        Assert.False(policy.IsFormVisible("description"));
        Assert.False(policy.IsTableVisible("description"));
    }

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser User(Guid? roleId, bool isBuiltin) => new()
    {
        Id = Guid.NewGuid(),
        UserName = Guid.NewGuid().ToString("N"),
        Email = $"{Guid.NewGuid():N}@example.test",
        EmailCanonical = $"{Guid.NewGuid():N}@example.test",
        FullName = "Field Tester",
        Status = UserStatuses.Active,
        PrimaryRoleId = roleId,
        IsBuiltinAdmin = isBuiltin
    };

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private static FieldDefinition Field(string key, string name) =>
        new()
        {
            Resource = PermissionResources.GeneralJournal,
            FieldKey = key,
            Name = name,
            SupportsTable = true,
            SupportsForm = true,
            IsActive = true
        };

    private static RoleFieldAccess Access(
        Guid roleId,
        Guid fieldId,
        bool tableVisible,
        bool formVisible) =>
        new()
        {
            RoleId = roleId,
            FieldDefinitionId = fieldId,
            TableVisible = tableVisible,
            FormVisible = formVisible
        };
}
