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

public sealed class InventoryFieldAccessRegistryTests
{
    private static readonly string[] EditorFields = ["destinationWarehouseId", "reasonId", "documentDate", "name", "method", "sourceType", "minimumQuantity", "maximumQuantity", "reorderPoint", "safetyStock", "orderMultiple", "leadTimeDays", "flagA", "flagB"];

    [Fact]
    public async Task Inventory_editor_fields_pass_real_primary_role_field_access_before_domain_dispatch()
    {
        await using var db = Database(); var (adminRole, role, user) = await Seed(db);
        await ConfigurationSeedData.EnsureAsync(db, adminRole.Id);
        Assert.Equal("Number", (await db.FieldDefinitions.SingleAsync(x => x.Resource == PermissionResources.Inventory && x.FieldKey == "leadTimeDays")).DataType);
        var fields = new FieldAccessService(db); var extended = new DomainRecorder();
        var service = new RealtimeMutationService(db, new InventoryPermission(), fields, null!, null!, extended);
        var principal = Principal(user.Id);
        foreach (var key in EditorFields)
        {
            var resource = key is "name" or "flagA" or "flagB" ? RealtimeExtendedMutationService.InventoryAdjustmentReasonResource : RealtimeExtendedMutationService.InventoryReorderResource;
            extended.Called = false;
            var result = await service.ApplyAsync(principal, new(resource, Guid.NewGuid(), key, JsonSerializer.SerializeToElement("4"), 1, Guid.NewGuid().ToString()));
            Assert.True(result.Succeeded, key + ": " + result.Error); Assert.True(extended.Called);
        }
        Assert.Equal(EditorFields.Length, await db.FieldDefinitions.CountAsync(x => x.Resource == PermissionResources.Inventory && EditorFields.Contains(x.FieldKey)));
    }

    [Theory]
    [InlineData("name", false)]
    [InlineData("name", true)]
    [InlineData("minimumQuantity", false)]
    [InlineData("minimumQuantity", true)]
    public async Task Metadata_refresh_preserves_hidden_and_read_only_inventory_fields(string key, bool hidden)
    {
        await using var db = Database(); var (adminRole, role, user) = await Seed(db);
        await ConfigurationSeedData.EnsureAsync(db, adminRole.Id);
        var definition = await db.FieldDefinitions.SingleAsync(x => x.Resource == PermissionResources.Inventory && x.FieldKey == key);
        var access = await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == role.Id && x.FieldDefinitionId == definition.Id);
        access.FormVisible = !hidden; access.IsReadOnly = !hidden; await db.SaveChangesAsync();
        await ConfigurationSeedData.EnsureAsync(db, adminRole.Id);
        var extended = new DomainRecorder(); var service = new RealtimeMutationService(db, new InventoryPermission(), new FieldAccessService(db), null!, null!, extended);
        var resource = key == "name" ? RealtimeExtendedMutationService.InventoryAdjustmentReasonResource : RealtimeExtendedMutationService.InventoryReorderResource;
        var result = await service.ApplyAsync(Principal(user.Id), new(resource, Guid.NewGuid(), key, JsonSerializer.SerializeToElement("4"), 1, Guid.NewGuid().ToString()));
        Assert.False(result.Succeeded); Assert.False(extended.Called); Assert.Contains("view-only", result.Error!);
    }

    private static ApplicationDbContext Database() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static ClaimsPrincipal Principal(Guid id) => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "Test"));
    private static async Task<(ApplicationRole AdminRole, ApplicationRole Role, ApplicationUser User)> Seed(ApplicationDbContext db)
    {
        var admin = new ApplicationRole { Id = Guid.NewGuid(), Code = "RL0001", Name = "Administrator", NormalizedName = "ADMINISTRATOR" };
        var role = new ApplicationRole { Id = Guid.NewGuid(), Code = "RL9001", Name = "Warehouse", NormalizedName = "WAREHOUSE" };
        var user = new ApplicationUser { UserName = "inventory-editor", Email = "inventory@example.test", EmailCanonical = "inventory@example.test", FullName = "Inventory Editor", Status = UserStatuses.Active, PrimaryRoleId = role.Id };
        db.AddRange(admin, role, user, new RolePermission { RoleId = role.Id, Resource = PermissionResources.Inventory, Action = PermissionActions.View, IsAllowed = true });
        await db.SaveChangesAsync(); return (admin, role, user);
    }
    private sealed class InventoryPermission : IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(ClaimsPrincipal principal, string resource, string action) => Task.FromResult(resource == PermissionResources.Inventory);
    }
    private sealed class DomainRecorder : IRealtimeExtendedMutationService
    {
        private readonly RealtimeExtendedMutationService resolver = new(null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        public bool Called { get; set; }
        public string ResolvePermissionResource(string resource) => resolver.ResolvePermissionResource(resource);
        public bool CanHandle(string resource) => resolver.CanHandle(resource);
        public Task<RealtimeMutationResult> ApplyAsync(ClaimsPrincipal principal, RealtimeMutation mutation, CancellationToken cancellationToken = default)
        {
            Called = true; return Task.FromResult(new RealtimeMutationResult(true, false, null, mutation.BaseVersion + 1, mutation.Value));
        }
    }
}
