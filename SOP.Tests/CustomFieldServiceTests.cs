using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed partial class CustomFieldServiceTests
{
    [Fact]
    public async Task Publish_registers_field_and_published_metadata_is_immutable()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        var otherRole = Role("Operator");
        db.Users.Add(administrator);
        db.Roles.Add(otherRole);
        await db.SaveChangesAsync();

        var service = ConfigurationService(db);
        var created = await service.CreateAsync(
            Principal(administrator),
            Command(
                "customerTier",
                CustomFieldDataTypes.Select,
                Version(
                    options: """["Bronze","Silver","Gold"]""",
                    searchable: true)));
        Assert.True(created.Succeeded, created.Error);

        var tested = await service.TestAsync(
            Principal(administrator),
            created.VersionId!.Value,
            1);
        Assert.True(tested.Succeeded, tested.Error);
        var published = await service.PublishAsync(
            Principal(administrator),
            created.VersionId.Value,
            2);
        Assert.True(published.Succeeded, published.Error);

        var registry = await db.FieldDefinitions.SingleAsync();
        Assert.Equal("custom.customerTier", registry.FieldKey);
        Assert.False(registry.IsSystem);
        Assert.True(registry.IsSearchable);
        Assert.Empty(db.RoleFieldAccesses.Where(
            x => x.RoleId == otherRole.Id));

        var immutable = await db.CustomFieldVersions.SingleAsync();
        immutable.Label = "Mutation";
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Required_hidden_field_requires_a_valid_default()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        await db.SaveChangesAsync();
        var service = ConfigurationService(db);

        var result = await service.CreateAsync(
            Principal(administrator),
            Command(
                "requiredWithoutDefault",
                CustomFieldDataTypes.Text,
                Version(required: true)));

        Assert.False(result.Succeeded);
        Assert.Contains("default", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Runtime_normalizes_indexes_and_enforces_unique_active_value()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        await db.SaveChangesAsync();
        await PublishAsync(
            db,
            administrator,
            Command(
                "legacyCode",
                CustomFieldDataTypes.Text,
                Version(
                    searchable: true,
                    filterable: true,
                    unique: true)));
        var runtime = RuntimeService(db);

        var first = await runtime.ValidateAndIndexAsync(
            Principal(administrator),
            PermissionResources.Company,
            Guid.NewGuid(),
            """{"legacyCode":" Ab-001 "}""",
            "{}",
            true);
        var second = await runtime.ValidateAndIndexAsync(
            Principal(administrator),
            PermissionResources.Company,
            Guid.NewGuid(),
            """{"legacyCode":"ab-001"}""",
            "{}",
            true);

        Assert.True(first.Succeeded, string.Join("; ", first.Errors));
        Assert.False(second.Succeeded);
        Assert.Contains(
            second.Errors,
            x => x.Contains("unique", StringComparison.OrdinalIgnoreCase));
        var index = await db.CustomFieldIndexes.SingleAsync();
        Assert.Equal("AB-001", index.TextValueNormalized);
        Assert.NotNull(index.UniqueValueHash);
    }

    [Fact]
    public async Task Inactive_field_preserves_equal_old_value_but_rejects_new_input()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        await db.SaveChangesAsync();
        var published = await PublishAsync(
            db,
            administrator,
            Command(
                "legacyLabel",
                CustomFieldDataTypes.Text,
                Version()));
        var definition = await db.CustomFieldDefinitions.SingleAsync();
        var service = ConfigurationService(db);
        var inactive = await service.InactivateAsync(
            Principal(administrator),
            definition.Id,
            definition.Version);
        Assert.True(inactive.Succeeded, inactive.Error);
        var runtime = RuntimeService(db);

        var retained = await runtime.ValidateAndIndexAsync(
            Principal(administrator),
            PermissionResources.Company,
            Guid.NewGuid(),
            """{"legacyLabel":"old"}""",
            """{"legacyLabel":"old"}""",
            true);
        var changed = await runtime.ValidateAndIndexAsync(
            Principal(administrator),
            PermissionResources.Company,
            Guid.NewGuid(),
            """{"legacyLabel":"new"}""",
            """{"legacyLabel":"old"}""",
            true);
        var projected = await runtime.ProjectReadableAsync(
            Principal(administrator),
            PermissionResources.Company,
            """{"legacyLabel":"old"}""");

        Assert.True(retained.Succeeded, string.Join("; ", retained.Errors));
        Assert.NotEmpty(retained.Warnings);
        Assert.False(changed.Succeeded);
        Assert.Contains("legacyLabel", projected);
        Assert.NotNull(published.VersionId);
    }

    [Fact]
    public async Task Background_rebuild_indexes_existing_json_records_and_reports_progress()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        db.Companies.Add(new Company
        {
            Code = "CMP9001",
            LegalName = "Indexed Company",
            DisplayName = "Indexed Company",
            BaseCurrencyId = Guid.NewGuid(),
            TaxId = "IDX-9001",
            CustomData = """{"externalScore":12.5}"""
        });
        await db.SaveChangesAsync();
        await PublishAsync(
            db,
            administrator,
            Command(
                "externalScore",
                CustomFieldDataTypes.Number,
                Version(
                    precision: 10,
                    scale: 2,
                    sortable: true)));
        var runtime = RuntimeService(db);
        var maintenance = new CustomFieldIndexMaintenanceService(
            db, runtime);

        var completed = await maintenance.ProcessPendingAsync();

        Assert.Equal(1, completed);
        var version = await db.CustomFieldVersions.SingleAsync(
            x => x.Status == CustomFieldVersionStatuses.Published);
        Assert.Equal(CustomFieldIndexStates.Completed, version.IndexState);
        Assert.Equal(1, version.IndexedRecordCount);
        Assert.Equal(12.5m, (await db.CustomFieldIndexes.SingleAsync()).NumberValue);
    }

    private static async Task<CustomFieldCommandResult> PublishAsync(
        ApplicationDbContext db,
        ApplicationUser user,
        CreateCustomFieldCommand command)
    {
        var service = ConfigurationService(db);
        var created = await service.CreateAsync(
            Principal(user), command);
        Assert.True(created.Succeeded, created.Error);
        var published = await service.PublishAsync(
            Principal(user),
            created.VersionId!.Value,
            1);
        Assert.True(published.Succeeded, published.Error);
        return published;
    }

    private static CreateCustomFieldCommand Command(
        string key,
        string dataType,
        CustomFieldVersionCommand version) =>
        new(
            PermissionResources.Company,
            key,
            dataType,
            version);

    private static CustomFieldVersionCommand Version(
        int? precision = null,
        int? scale = null,
        string defaultKind = CustomFieldDefaultKinds.None,
        string? defaultValue = null,
        string options = "[]",
        bool required = false,
        bool sortable = false,
        bool filterable = false,
        bool searchable = false,
        bool unique = false) =>
        new(
            "Demo Field",
            null,
            precision,
            scale,
            defaultKind,
            defaultValue,
            options,
            null,
            false,
            required,
            sortable,
            filterable,
            searchable,
            true,
            false,
            unique);

    private static CustomFieldConfigurationService ConfigurationService(
        ApplicationDbContext db) =>
        new(db, new AllowAllPermissionChecker());

    private static CustomFieldRuntimeService RuntimeService(
        ApplicationDbContext db) =>
        new(
            db,
            new SOPDB.Security.FieldAccessService(db),
            new AllowAllPermissionChecker());

    private static ApplicationDbContext CreateDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static ApplicationUser User(
        string name,
        bool builtin = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = $"{name}@example.test",
            NormalizedEmail = $"{name}@example.test".ToUpperInvariant(),
            EmailCanonical = $"{name}@example.test",
            FullName = name,
            Status = UserStatuses.Active,
            IsBuiltinAdmin = builtin
        };

    private static ApplicationRole Role(string name) =>
        new()
        {
            Id = Guid.NewGuid(),
            Code = $"R-{name.ToUpperInvariant()}",
            Name = name,
            NormalizedName = name.ToUpperInvariant()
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
