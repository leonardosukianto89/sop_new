using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Realtime;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Seeding;
using SOPDB.Services;
using SOPMODEL.Entities;

namespace SOP.Tests;

public sealed class ConfigurationEditorFieldAccessRegistryTests
{
    [Theory]
    [InlineData(PermissionResources.CustomField)]
    [InlineData(PermissionResources.FormConfiguration)]
    [InlineData(PermissionResources.Workflow)]
    public async Task Draft_configuration_fields_reach_domain_with_real_field_access_policy(string resource)
    {
        await using var db = Database(); var (admin, role, user) = await Seed(db, resource);
        await ConfigurationSeedData.EnsureAsync(db, admin.Id);
        string[] fields = resource switch
        {
            PermissionResources.CustomField => new[] { "label", "description", "numberPrecision", "numberScale", "defaultKind", "defaultValueJson", "optionsJson", "referenceResource", "allowMultiple", "isRequired", "isSortable", "isFilterable", "isSearchable", "isExportable", "isSensitive", "isUnique" },
            PermissionResources.FormConfiguration => ["layoutJson"],
            _ => ["draftJson"]
        };
        var recorder = new DomainRecorder(); var service = new RealtimeMutationService(db, new ConfigurationPermission(), new FieldAccessService(db), null!, null!, recorder);
        foreach (var field in fields)
        {
            recorder.Called = false;
            var result = await service.ApplyAsync(Principal(user.Id), new(resource, Guid.NewGuid(), field, JsonSerializer.SerializeToElement("draft value"), 1, Guid.NewGuid().ToString()));
            Assert.True(result.Succeeded, field + ": " + result.Error); Assert.True(recorder.Called);
        }
        recorder.Called = false;
        var unknown = await service.ApplyAsync(Principal(user.Id), new(resource, Guid.NewGuid(), "unregisteredField", JsonSerializer.SerializeToElement("value"), 1, Guid.NewGuid().ToString()));
        Assert.False(unknown.Succeeded); Assert.False(recorder.Called);
    }

    [Theory]
    [InlineData(PermissionResources.CustomField, "label", true)]
    [InlineData(PermissionResources.CustomField, "label", false)]
    [InlineData(PermissionResources.FormConfiguration, "layoutJson", true)]
    [InlineData(PermissionResources.FormConfiguration, "layoutJson", false)]
    [InlineData(PermissionResources.Workflow, "draftJson", true)]
    [InlineData(PermissionResources.Workflow, "draftJson", false)]
    public async Task Metadata_refresh_preserves_configuration_field_restrictions(string resource, string field, bool hidden)
    {
        await using var db = Database(); var (admin, role, user) = await Seed(db, resource);
        await ConfigurationSeedData.EnsureAsync(db, admin.Id);
        var definition = await db.FieldDefinitions.SingleAsync(x => x.Resource == resource && x.FieldKey == field);
        var access = await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == definition.Id);
        access.FormVisible = !hidden; access.IsReadOnly = !hidden; await db.SaveChangesAsync();
        await ConfigurationSeedData.EnsureAsync(db, admin.Id);
        Assert.Equal(definition.Id, (await db.FieldDefinitions.SingleAsync(x => x.Resource == resource && x.FieldKey == field)).Id);
        var recorder = new DomainRecorder(); var service = new RealtimeMutationService(db, new ConfigurationPermission(), new FieldAccessService(db), null!, null!, recorder);
        var result = await service.ApplyAsync(Principal(user.Id), new(resource, Guid.NewGuid(), field, JsonSerializer.SerializeToElement("blocked value"), 1, Guid.NewGuid().ToString()));
        Assert.False(result.Succeeded); Assert.False(recorder.Called); Assert.Contains("view-only", result.Error!);
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "Test"));
    private static async Task<(ApplicationRole Admin, ApplicationRole Role, ApplicationUser User)> Seed(ApplicationDbContext db, string resource)
    {
        var admin = new ApplicationRole { Id = Guid.NewGuid(), Code = "RL0001", Name = "Administrator", NormalizedName = "ADMINISTRATOR" };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "RL9002", Name = "Configuration Editor", NormalizedName = "CONFIGURATION EDITOR" };
        var user = new ApplicationUser { UserName = "configuration-editor", Email = "configuration@example.test", EmailCanonical = "configuration@example.test", FullName = "Configuration Editor", Status = UserStatuses.Active, PrimaryRoleId = role.Id };
        db.AddRange(admin, role, user, new RolePermission { RoleId = role.Id, Resource = resource, Action = PermissionActions.View, IsAllowed = true });
        await db.SaveChangesAsync(); return (admin, role, user);
    }
    private sealed class ConfigurationPermission : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) => Task.FromResult(resource is PermissionResources.CustomField or PermissionResources.FormConfiguration or PermissionResources.Workflow);
    }
    private sealed class DomainRecorder : IRealtimeExtendedMutationService
    {
        private readonly RealtimeExtendedMutationService resolver = new(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        public bool Called { get; set; }
        public string ResolvePermissionResource(string resource) => resolver.ResolvePermissionResource(resource);
        public bool CanHandle(string resource) => resolver.CanHandle(resource);
        public Task<RealtimeMutationResult> ApplyAsync(ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken = default)
        { Called = true; return Task.FromResult(new RealtimeMutationResult(true, false, null, mutation.BaseVersion + 1, mutation.Value)); }
    }
}
