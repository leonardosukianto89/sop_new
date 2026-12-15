using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOP.Tests;

public sealed class FormConfigurationServiceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Required_field_validation_ignores_archived_role_permissions(bool archived)
    {
        await using var db = CreateDatabase();
        AddCompanyFields(db);
        var role = Role("Required field guard");
        role.IsDeleted = archived;
        db.Roles.Add(role);
        db.RolePermissions.Add(new RolePermission { RoleId = role.Id, Resource = PermissionResources.Company,
            Action = PermissionActions.View, IsAllowed = true });
        await db.SaveChangesAsync();
        var validation = await new FormLayoutValidator(db).ValidateAsync(PermissionResources.Company, FormContexts.All, ValidLayout());
        Assert.Equal(archived, validation.Succeeded);
        Assert.Equal(1, await db.RolePermissions.CountAsync());
        Assert.Equal(archived, role.IsDeleted);
    }

    [Fact]
    public async Task Draft_test_publish_and_clone_preserve_immutable_history()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        AddCompanyFields(db);
        await db.SaveChangesAsync();
        var service = Service(db);

        var created = await service.CreateAsync(
            Principal(administrator),
            new CreateFormDefinitionCommand(
                "Company Form",
                PermissionResources.Company,
                FormContexts.All,
                ValidLayout()));
        Assert.True(created.Succeeded, created.Error);
        var tested = await service.MoveToTestAsync(
            Principal(administrator),
            created.VersionId!.Value,
            1);
        Assert.True(tested.Succeeded, tested.Error);
        var published = await service.PublishAsync(
            Principal(administrator),
            tested.VersionId!.Value,
            2);
        Assert.True(published.Succeeded, published.Error);
        var cloned = await service.CloneDraftAsync(
            Principal(administrator),
            published.VersionId!.Value);
        Assert.True(cloned.Succeeded, cloned.Error);

        Assert.Equal(2, await db.FormVersions.CountAsync());
        Assert.Equal(
            FormVersionStatuses.Published,
            (await db.FormVersions.SingleAsync(
                x => x.Id == published.VersionId)).Status);
        Assert.Equal(
            FormVersionStatuses.Draft,
            (await db.FormVersions.SingleAsync(
                x => x.Id == cloned.VersionId)).Status);

        var immutable = await db.FormVersions.SingleAsync(
            x => x.Id == published.VersionId);
        immutable.LayoutJson = """{"components":[]}""";
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Publish_validation_rejects_required_hidden_without_default()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        db.FieldDefinitions.Add(new FieldDefinition
        {
            Resource = PermissionResources.Company,
            FieldKey = "code",
            Name = "Code",
            IsRequiredSystem = true
        });
        await db.SaveChangesAsync();
        var validator = new FormLayoutValidator(db);

        var validation = await validator.ValidateAsync(
            PermissionResources.Company,
            FormContexts.All,
            """
            {
              "components": [
                { "id":"overview", "type":"Tab", "title":"Overview", "order":1 }
              ]
            }
            """);

        Assert.False(validation.Succeeded);
        Assert.Contains(
            validation.Errors,
            x => x.Contains("required", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Conditional_dependency_cycle_and_duplicate_edit_fields_are_rejected()
    {
        await using var db = CreateDatabase();
        AddCompanyFields(db);
        await db.SaveChangesAsync();
        var validator = new FormLayoutValidator(db);
        const string layout = """
            {
              "components": [
                { "id":"overview", "type":"Tab", "title":"Overview", "order":1 },
                { "id":"codeA", "type":"Field", "fieldKey":"code", "parentId":"overview", "order":1,
                  "condition":{"field":"legalName","operator":"IsNotEmpty"} },
                { "id":"nameA", "type":"Field", "fieldKey":"legalName", "parentId":"overview", "order":2,
                  "condition":{"field":"code","operator":"IsNotEmpty"} },
                { "id":"nameB", "type":"Field", "fieldKey":"legalName", "parentId":"overview", "order":3 }
              ]
            }
            """;

        var validation = await validator.ValidateAsync(
            PermissionResources.Company,
            FormContexts.All,
            layout);

        Assert.False(validation.Succeeded);
        Assert.Contains(
            validation.Errors,
            x => x.Contains("cycle", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            validation.Errors,
            x => x.Contains("lebih dari sekali", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Role_preview_filters_hidden_fields_and_applies_mobile_read_only()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        var role = Role("Operator");
        var code = new FieldDefinition
        {
            Resource = PermissionResources.Company,
            FieldKey = "code",
            Name = "Code",
            IsRequiredSystem = true
        };
        var legalName = new FieldDefinition
        {
            Resource = PermissionResources.Company,
            FieldKey = "legalName",
            Name = "Legal Name",
            IsRequiredSystem = true
        };
        var secret = new FieldDefinition
        {
            Resource = PermissionResources.Company,
            FieldKey = "secretNote",
            Name = "Secret",
            IsSensitive = true
        };
        db.Users.Add(administrator);
        db.Roles.Add(role);
        db.FieldDefinitions.AddRange(code, legalName, secret);
        db.RolePermissions.Add(new RolePermission
        {
            RoleId = role.Id,
            Resource = PermissionResources.Company,
            Action = PermissionActions.View,
            IsAllowed = true
        });
        db.RoleFieldAccesses.AddRange(
            Access(role.Id, code.Id, order: 2, readOnly: true),
            Access(role.Id, legalName.Id, order: 1),
            new RoleFieldAccess
            {
                RoleId = role.Id,
                FieldDefinitionId = secret.Id,
                FormVisible = false
            });
        await db.SaveChangesAsync();
        var service = Service(db);
        var created = await service.CreateAsync(
            Principal(administrator),
            new CreateFormDefinitionCommand(
                "Company Preview",
                PermissionResources.Company,
                FormContexts.All,
                """
                {
                  "components": [
                    { "id":"overview", "type":"Tab", "title":"Overview", "order":1 },
                    { "id":"code", "type":"Field", "fieldKey":"code", "parentId":"overview", "order":1, "widthDesktop":6, "widthTablet":6 },
                    { "id":"name", "type":"Field", "fieldKey":"legalName", "parentId":"overview", "order":2, "widthDesktop":6, "widthTablet":6 },
                    { "id":"secret", "type":"Field", "fieldKey":"secretNote", "parentId":"overview", "order":3 }
                  ]
                }
                """));
        Assert.True(created.Succeeded, created.Error);

        var preview = await service.PreviewAsync(
            Principal(administrator),
            new FormPreviewRequest(
                PermissionResources.Company,
                FormContexts.Create,
                role.Id,
                "Mobile",
                "id-ID",
                """{"code":"CMP1","legalName":"Demo"}""",
                created.VersionId));

        Assert.True(preview.Succeeded, preview.Error);
        var result = JsonNode.Parse(preview.EffectiveLayoutJson)!
            .AsObject();
        var components = result["components"]!.AsArray();
        Assert.DoesNotContain(
            components,
            x => x!["fieldKey"]?.GetValue<string>() == "secretNote");
        var codeComponent = components.Single(
            x => x!["fieldKey"]?.GetValue<string>() == "code")!;
        Assert.Equal(12, codeComponent["effectiveWidth"]!.GetValue<int>());
        Assert.True(codeComponent["readOnly"]!.GetValue<bool>());
        Assert.Equal(2, codeComponent["effectiveOrder"]!.GetValue<int>());
    }

    [Fact]
    public async Task Preview_removes_nested_children_when_parent_condition_is_hidden()
    {
        await using var db = CreateDatabase();
        var administrator = User("admin", builtin: true);
        db.Users.Add(administrator);
        AddCompanyFields(db);
        await db.SaveChangesAsync();
        var service = Service(db);
        var created = await service.CreateAsync(
            Principal(administrator),
            new CreateFormDefinitionCommand(
                "Nested Conditional Form",
                PermissionResources.Company,
                FormContexts.All,
                """
                {
                  "components": [
                    { "id":"zoverview", "type":"Tab", "title":"Overview", "order":1 },
                    { "id":"aparent", "type":"Section", "title":"Conditional", "parentId":"zoverview", "order":1,
                      "condition":{"field":"code","operator":"Equals","value":"VISIBLE"} },
                    { "id":"code", "type":"Field", "fieldKey":"code", "parentId":"aparent", "order":1 },
                    { "id":"name", "type":"Field", "fieldKey":"legalName", "parentId":"aparent", "order":2 }
                  ]
                }
                """));
        Assert.True(created.Succeeded, created.Error);

        var preview = await service.PreviewAsync(
            Principal(administrator),
            new FormPreviewRequest(
                PermissionResources.Company,
                FormContexts.Create,
                null,
                "Desktop",
                "id-ID",
                """{"code":"HIDDEN"}""",
                created.VersionId));

        Assert.True(preview.Succeeded, preview.Error);
        var components = JsonNode.Parse(
                preview.EffectiveLayoutJson)!
            ["components"]!
            .AsArray();
        Assert.Single(components);
        Assert.Equal(
            "zoverview",
            components[0]!["id"]!.GetValue<string>());
    }

    private static FormConfigurationService Service(
        ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new MasterCodeService(db),
            new FormLayoutValidator(db));

    private static void AddCompanyFields(ApplicationDbContext db)
    {
        db.FieldDefinitions.AddRange(
            new FieldDefinition
            {
                Resource = PermissionResources.Company,
                FieldKey = "code",
                Name = "Code",
                IsRequiredSystem = true
            },
            new FieldDefinition
            {
                Resource = PermissionResources.Company,
                FieldKey = "legalName",
                Name = "Legal Name",
                IsRequiredSystem = true
            });
    }

    private static string ValidLayout() =>
        """
        {
          "components": [
            { "id":"overview", "type":"Tab", "title":"Overview", "order":1 },
            { "id":"code", "type":"Field", "fieldKey":"code", "parentId":"overview", "order":1, "widthDesktop":6, "widthTablet":12 },
            { "id":"legalName", "type":"Field", "fieldKey":"legalName", "parentId":"overview", "order":2, "widthDesktop":6, "widthTablet":12 }
          ]
        }
        """;

    private static RoleFieldAccess Access(
        Guid roleId,
        Guid fieldId,
        int order,
        bool readOnly = false) =>
        new()
        {
            RoleId = roleId,
            FieldDefinitionId = fieldId,
            TableVisible = true,
            TableOrder = order,
            FormVisible = true,
            FormOrder = order,
            IsReadOnly = readOnly
        };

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
