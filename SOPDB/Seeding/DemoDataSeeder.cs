using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SOPAPPLICATION.MasterData;
using SOPDB.Configuration;
using SOPDB.Finance;
using SOPDB.Integration;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Sales;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Reporting;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Service;
using SOPMODEL.Entities.Workflow;
using SOPMODEL.Security;
using SOPMODEL.Setup;

namespace SOPDB.Seeding;

public static class DemoDataSeeder
{
    public const string DemoUserPassword = "Demo1234!";
    private const string LegacyDemoUserPassword = "DemoUser123!";

    public static async Task SeedAsync(
        ApplicationDbContext db,
        RoleManager<ApplicationRole> roleManager,
        UserManager<ApplicationUser> userManager,
        Company company,
        ApplicationUser administrator,
        IPartnerBankAccountProtector bankAccountProtector,
        IWebhookSecretProtector webhookSecretProtector,
        IServiceProvider services)
    {
        // The initial dataset is a baseline, never a reset or an upgrade routine.
        if (await db.AuditLogs.AnyAsync(x => x.Action == "DEMO_SEED") ||
            await db.SystemSettings.AnyAsync(x => x.SettingKey == SetupWizardSettingKeys.DemoSeeded && x.Value == "true"))
            return;
        var roles = await SeedRolesAsync(db, roleManager);
        var users = await SeedUsersAsync(userManager, roles);
        await SeedSettingsAsync(db);
        var currencies = await SeedCurrenciesAsync(db, administrator);
        await SeedExchangeRatesAsync(db, currencies, administrator);
        await SeedFinanceAccountsAsync(
            db,
            currencies,
            administrator);
        await SeedTaxCodesAsync(db, administrator);
        await SeedFiscalCalendarAsync(db, users, administrator);
        var branches = await SeedBranchesAsync(db, company);
        administrator.DefaultBranchId ??= branches[0].Id;
        administrator.DefaultCompanyId ??= branches.FirstOrDefault(x => x.Id == administrator.DefaultBranchId)?.CompanyId;
        await SeedHolidayCalendarAsync(db, company, branches, administrator);
        var warehouses = await SeedWarehousesAsync(db, branches);
        foreach (var user in users.Append(administrator))
        {
            var branch = branches.FirstOrDefault(x => x.Id == user.DefaultBranchId) ?? branches[0];
            user.DefaultCompanyId ??= branch.CompanyId;
            user.DefaultBranchId ??= branch.Id;
            user.DefaultWarehouseId ??= warehouses.FirstOrDefault(x => x.BranchId == branch.Id)?.Id;
        }
        await db.SaveChangesAsync();
        var departments = await SeedDepartmentsAsync(db, company, branches, users);
        var positions = await SeedPositionsAsync(
            db, company, users, administrator);
        var partners = await SeedBusinessPartnersAsync(db);
        await SeedBankingAsync(
            db,
            partners,
            currencies,
            administrator,
            bankAccountProtector);
        await SeedPaymentTermsAsync(db, administrator);
        var catalog = await SeedProductCatalogAsync(db);
        var products = await SeedProductsAsync(db, catalog);
        await SeedServiceAsync(
            db,
            branches,
            partners,
            products,
            users,
            administrator);
        await SeedProductRelationsAsync(db, products, partners, catalog.Units);
        await SeedPriceListsAsync(
            db,
            currencies,
            branches,
            products,
            administrator);
        await SeedBusinessPartnerGroupsAsync(
            db,
            partners,
            administrator);
        await SeedGeneralJournalsAsync(
            db,
            branches,
            departments,
            partners,
            products,
            currencies,
            administrator);
        await SeedPurchasingAsync(
            db,
            branches,
            warehouses,
            departments,
            partners,
            products,
            currencies,
            administrator);
        await SeedPaymentManagementAsync(
            db,
            branches,
            partners,
            currencies,
            administrator);

        var opportunities = await SeedOpportunitiesAsync(
            db, partners, users, currencies[0], branches[0].Id);
        var quotations = await SeedQuotationsAsync(
            db, opportunities, partners, products, currencies[0], users);
        await SeedSalesOrdersAsync(
            db, quotations, warehouses, users);
        await SeedSalesInvoicesAsync(
            db, branches, users, administrator);
        await SeedInventoryAsync(db, products, warehouses);
        if (!await DemoReleaseSeedData.EnsurePostingPrerequisitesAsync(db, administrator))
            throw new InvalidOperationException("Demo posting prerequisites could not be configured.");
        await DemoFinanceBaselineSeedData.CreateAsync(db, company, administrator);
        await DemoIntegrationScenarioSeedData.EnsureAsync(services, administrator);
        await SeedTasksAsync(db, users, administrator);
        await SeedWorkflowApprovalsAsync(
            db, positions, users, quotations, administrator);
        await SeedCustomFieldsAsync(db, administrator);
        await SeedReportingAsync(db, roles, users, administrator);
        await SeedIntegrationAsync(
            db,
            roles,
            administrator,
            webhookSecretProtector);

        if (!await db.AuditLogs.AnyAsync(x => x.Action == "DEMO_SEED"))
        {
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = administrator.Id,
                ActorName = administrator.FullName,
                Action = "DEMO_SEED",
                Resource = "SYSTEM",
                Summary = "Dataset demo master data dan vertical slice transaksi berhasil dibuat."
            });
            await db.SaveChangesAsync();
        }

        await ValidateAsync(db);
    }

    public static async Task SeedFormConfigurationsAsync(
        ApplicationDbContext db,
        ApplicationUser administrator)
    {
        var resources = new[]
        {
            PermissionResources.Company,
            PermissionResources.Branch,
            PermissionResources.Warehouse,
            PermissionResources.Department,
            PermissionResources.BusinessPartner,
            PermissionResources.BusinessPartnerGroup,
            PermissionResources.HolidayCalendar,
            PermissionResources.Product,
            PermissionResources.Opportunity,
            PermissionResources.Quotation,
            PermissionResources.SalesOrder,
            PermissionResources.PaymentMethod,
            PermissionResources.Payment,
            PermissionResources.Purchasing,
            PermissionResources.Reporting,
            PermissionResources.Task
        };
        var validator = new FormLayoutValidator(db);
        var now = DateTime.UtcNow;
        for (var index = 0; index < resources.Length; index++)
        {
            var resource = resources[index];
            if (await db.FormDefinitions.AnyAsync(x =>
                    x.Resource == resource &&
                    x.Context == FormContexts.All))
            {
                continue;
            }
            var fields = await db.FieldDefinitions.AsNoTracking()
                .Where(x =>
                    x.Resource == resource &&
                    x.IsActive &&
                    x.SupportsForm)
                .OrderBy(x => x.DefaultFormOrder)
                .ThenBy(x => x.FieldKey)
                .ToListAsync();
            var layout = BuildDemoFormLayout(resource, fields);
            var validation = await validator.ValidateAsync(
                resource,
                FormContexts.All,
                layout);
            if (!validation.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Demo Form {resource} invalid: {string.Join("; ", validation.Errors)}");
            }

            var codeNumber = index + 1;
            var code = $"FRM{codeNumber:0000}";
            while (await db.FormDefinitions.AnyAsync(x =>
                       x.Code == code))
            {
                codeNumber += 100;
                code = $"FRM{codeNumber:0000}";
            }
            var definition = new FormDefinition
            {
                Code = code,
                Name = $"{PermissionResources.Label(resource)} Form",
                Resource = resource,
                Context = FormContexts.All,
                CreatedAt = now,
                CreatedBy = administrator.Id,
                UpdatedAt = now,
                UpdatedBy = administrator.Id
            };
            var version = new FormVersion
            {
                FormDefinitionId = definition.Id,
                VersionNumber = 1,
                Status = FormVersionStatuses.Published,
                LayoutJson = validation.NormalizedLayoutJson,
                CreatedAt = now,
                CreatedBy = administrator.Id,
                TestedAt = now,
                TestedBy = administrator.Id,
                TestResultJson = JsonSerializer.Serialize(new
                {
                    succeeded = true,
                    errors = Array.Empty<string>(),
                    warnings = validation.Warnings
                }),
                PublishedAt = now,
                PublishedBy = administrator.Id
            };
            db.FormDefinitions.Add(definition);
            db.FormVersions.Add(version);
        }
        if (!await db.AuditLogs.AnyAsync(x =>
                x.Action == "FORM_DEMO_SEED"))
        {
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = administrator.Id,
                ActorName = administrator.FullName,
                Action = "FORM_DEMO_SEED",
                Resource = PermissionResources.FormConfiguration,
                Summary =
                    $"{resources.Length} Form Configuration Published beserta layout responsive dibuat."
            });
        }
        await db.SaveChangesAsync();

        var configuredResources = await db.FormDefinitions
            .Where(x =>
                resources.Contains(x.Resource) &&
                x.Context == FormContexts.All)
            .Select(x => x.Resource)
            .Distinct()
            .CountAsync();
        if (configuredResources != resources.Length ||
            await db.FormVersions.CountAsync(
                x => x.Status == FormVersionStatuses.Published) < resources.Length)
        {
            throw new InvalidOperationException(
                "Dataset demo Form Configuration tidak lengkap.");
        }
    }

    private static string BuildDemoFormLayout(
        string resource,
        IReadOnlyList<FieldDefinition> fields)
    {
        var components = new JsonArray
        {
            new JsonObject
            {
                ["id"] = "overview",
                ["type"] = FormComponentTypes.Tab,
                ["title"] = "Overview",
                ["order"] = 1,
                ["widthDesktop"] = 12,
                ["widthTablet"] = 12,
                ["condition"] = new JsonObject()
            }
        };
        if (resource is PermissionResources.Quotation or
            PermissionResources.SalesOrder)
        {
            components.Add(new JsonObject
            {
                ["id"] = "item",
                ["type"] = FormComponentTypes.Tab,
                ["title"] = "Item",
                ["order"] = 2,
                ["widthDesktop"] = 12,
                ["widthTablet"] = 12,
                ["condition"] = new JsonObject()
            });
            components.Add(new JsonObject
            {
                ["id"] = "item_grid",
                ["type"] = FormComponentTypes.ChildTable,
                ["title"] = "Item",
                ["resource"] = PermissionResources.Product,
                ["parentId"] = "item",
                ["order"] = 1,
                ["widthDesktop"] = 12,
                ["widthTablet"] = 12,
                ["condition"] = new JsonObject()
            });
        }
        var order = 1;
        foreach (var field in fields)
        {
            components.Add(new JsonObject
            {
                ["id"] = UniqueComponentId(
                    components,
                    $"field_{field.FieldKey.Replace('.', '_')}"),
                ["type"] = FormComponentTypes.Field,
                ["fieldKey"] = field.FieldKey,
                ["parentId"] = "overview",
                ["order"] = order++,
                ["widthDesktop"] = 6,
                ["widthTablet"] = 12,
                ["readOnlyDisplay"] = field.DefaultReadOnly,
                ["condition"] = new JsonObject()
            });
        }
        return new JsonObject
        {
            ["components"] = components
        }.ToJsonString();
    }

    private static string UniqueComponentId(
        JsonArray components,
        string seed)
    {
        var candidate = seed;
        var number = 2;
        var ids = components
            .OfType<JsonObject>()
            .Select(x => x["id"]?.GetValue<string>())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        while (ids.Contains(candidate))
        {
            candidate = $"{seed}_{number++}";
        }
        return candidate;
    }

    private static async Task SeedCustomFieldsAsync(
        ApplicationDbContext db,
        ApplicationUser administrator)
    {
        var definitions = new[]
        {
            new CustomFieldSeed(
                PermissionResources.BusinessPartner,
                "marketSegment",
                "Market Segment",
                CustomFieldDataTypes.Text),
            new CustomFieldSeed(
                PermissionResources.BusinessPartnerGroup,
                "commercialPolicy",
                "Commercial Policy",
                CustomFieldDataTypes.Text),
            new CustomFieldSeed(
                PermissionResources.Product,
                "qualityScore",
                "Quality Score",
                CustomFieldDataTypes.Number,
                Precision: 10,
                Scale: 2),
            new CustomFieldSeed(
                PermissionResources.Branch,
                "operatingRegion",
                "Operating Region",
                CustomFieldDataTypes.Select,
                OptionsJson: """["North","Central","South"]"""),
            new CustomFieldSeed(
                PermissionResources.Warehouse,
                "temperatureControlled",
                "Temperature Controlled",
                CustomFieldDataTypes.Boolean),
            new CustomFieldSeed(
                PermissionResources.Department,
                "reviewDate",
                "Review Date",
                CustomFieldDataTypes.Date),
            new CustomFieldSeed(
                PermissionResources.Position,
                "certifiedAt",
                "Certified At",
                CustomFieldDataTypes.DateTime),
            new CustomFieldSeed(
                PermissionResources.Currency,
                "regulatorCompany",
                "Regulator Company",
                CustomFieldDataTypes.Reference,
                ReferenceResource: PermissionResources.Company),
            new CustomFieldSeed(
                PermissionResources.Opportunity,
                "supportingDocument",
                "Supporting Document",
                CustomFieldDataTypes.Attachment,
                NeedsIndex: false,
                AllowMultiple: true),
            new CustomFieldSeed(
                PermissionResources.Quotation,
                "externalContract",
                "External Contract",
                CustomFieldDataTypes.Text)
        };

        var now = DateTime.UtcNow;
        foreach (var seed in definitions)
        {
            var definition = await db.CustomFieldDefinitions
                .SingleOrDefaultAsync(x =>
                    x.Resource == seed.Resource &&
                    x.FieldKey == seed.Key);
            if (definition is null)
            {
                definition = new CustomFieldDefinition
                {
                    Resource = seed.Resource,
                    FieldKey = seed.Key,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.CustomFieldDefinitions.Add(definition);
            }
            definition.NormalizedFieldKey = seed.Key.ToUpperInvariant();
            definition.DataType = seed.DataType;
            definition.HasEverBeenPublished = true;
            definition.IsActive = true;
            definition.UpdatedAt = now;
            definition.UpdatedBy = administrator.Id;

            var version = await db.CustomFieldVersions
                .SingleOrDefaultAsync(x =>
                    x.CustomFieldDefinitionId == definition.Id &&
                    x.VersionNumber == 1);
            var versionCreated = false;
            if (version is null)
            {
                version = new CustomFieldVersion
                {
                    CustomFieldDefinitionId = definition.Id,
                    VersionNumber = 1,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.CustomFieldVersions.Add(version);
                versionCreated = true;
            }
            if (versionCreated)
            {
                version.Status = CustomFieldVersionStatuses.Published;
                version.Label = seed.Label;
                version.NumberPrecision = seed.Precision;
                version.NumberScale = seed.Scale;
                version.OptionsJson = seed.OptionsJson;
                version.ReferenceResource = seed.ReferenceResource;
                version.AllowMultiple = seed.AllowMultiple;
                version.IsSortable = seed.NeedsIndex;
                version.IsFilterable = seed.NeedsIndex;
                version.IsSearchable = seed.NeedsIndex;
                version.IsExportable = true;
                version.TestedAt = now;
                version.TestedBy = administrator.Id;
                version.TestResultJson =
                    """{"succeeded":true,"errors":[],"warnings":[]}""";
                version.PublishedAt = now;
                version.PublishedBy = administrator.Id;
            }
            version.IndexState = seed.NeedsIndex
                ? CustomFieldIndexStates.Completed
                : CustomFieldIndexStates.NotRequired;
            version.IndexCompletedAt = seed.NeedsIndex ? now : null;

            var order = await db.FieldDefinitions
                .Where(x => x.Resource == seed.Resource)
                .Select(x => (int?)x.DefaultFormOrder)
                .MaxAsync() ?? 0;
            var registryKey = $"custom.{seed.Key}";
            var registry = await db.FieldDefinitions
                .SingleOrDefaultAsync(x =>
                    x.Resource == seed.Resource &&
                    x.FieldKey == registryKey);
            if (registry is null)
            {
                registry = new FieldDefinition
                {
                    Resource = seed.Resource,
                    FieldKey = registryKey,
                    IsSystem = false,
                    DefaultTableOrder = order + 1,
                    DefaultFormOrder = order + 1,
                    CreatedBy = administrator.Id
                };
                db.FieldDefinitions.Add(registry);
            }
            registry.Name = seed.Label;
            registry.DataType = seed.DataType;
            registry.NumberPrecision = seed.Precision;
            registry.NumberScale = seed.Scale;
            registry.CustomFieldDefinitionId = definition.Id;
            registry.IsSortable = seed.NeedsIndex;
            registry.IsFilterable = seed.NeedsIndex;
            registry.IsSearchable = seed.NeedsIndex;
            registry.IsExportable = true;
            registry.SupportsTable =
                seed.DataType != CustomFieldDataTypes.Attachment;
            registry.SupportsForm = true;
            registry.UpdatedBy = administrator.Id;
            await db.SaveChangesAsync();

            if (seed.NeedsIndex)
            {
                var staleIndexes = await db.CustomFieldIndexes
                    .Where(x =>
                        x.CustomFieldDefinitionId == definition.Id &&
                        x.CustomFieldVersionId == version.Id)
                    .ToListAsync();
                db.CustomFieldIndexes.RemoveRange(staleIndexes);
                await db.SaveChangesAsync();
            }

            var values = await AssignDemoCustomDataAsync(
                db, seed, definition, version, now);
            version.IndexedRecordCount = values;
            version.Version++;
            await db.SaveChangesAsync();
        }
    }

    private static async Task<int> AssignDemoCustomDataAsync(
        ApplicationDbContext db,
        CustomFieldSeed seed,
        CustomFieldDefinition definition,
        CustomFieldVersion version,
        DateTime now)
    {
        var records = await LoadCustomFieldTargetsAsync(
            db, seed.Resource);
        var indexed = 0;
        for (var index = 0; index < records.Count; index++)
        {
            var target = records[index];
            var node = DemoCustomValue(
                db, seed, index, now);
            var json = JsonNode.Parse(target.CustomData) as JsonObject
                ?? new JsonObject();
            json[seed.Key] = node.DeepClone();
            target.Apply(json.ToJsonString());
            if (!seed.NeedsIndex)
            {
                continue;
            }

            var typedIndex = new CustomFieldIndex
            {
                CustomFieldDefinitionId = definition.Id,
                CustomFieldVersionId = version.Id,
                Resource = seed.Resource,
                EntityId = target.Id,
                IsRecordActive = true,
                UpdatedAt = now
            };
            ApplyTypedIndex(typedIndex, seed, node);
            db.CustomFieldIndexes.Add(typedIndex);
            indexed++;
        }
        return indexed;
    }

    private static async Task<IReadOnlyList<CustomTarget>>
        LoadCustomFieldTargetsAsync(
            ApplicationDbContext db,
            string resource) =>
        resource switch
        {
            PermissionResources.BusinessPartner =>
                (await db.BusinessPartners.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Product =>
                (await db.Products.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Branch =>
                (await db.Branches.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Warehouse =>
                (await db.Warehouses.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Department =>
                (await db.Departments.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Position =>
                (await db.Positions.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Currency =>
                (await db.Currencies.OrderBy(x => x.Code)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Opportunity =>
                (await db.Opportunities.OrderBy(x => x.Number)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.Quotation =>
                (await db.Quotations.OrderBy(x => x.Number)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            PermissionResources.SalesOrder =>
                (await db.SalesOrders.OrderBy(x => x.Number)
                    .Take(3).ToListAsync())
                .Select(x => new CustomTarget(
                    x.Id, x.CustomData, value => x.CustomData = value))
                .ToList(),
            _ => []
        };

    private static JsonNode DemoCustomValue(
        ApplicationDbContext db,
        CustomFieldSeed seed,
        int index,
        DateTime now) =>
        seed.DataType switch
        {
            CustomFieldDataTypes.Text =>
                JsonValue.Create($"{seed.Key}-{index + 1:00}")!,
            CustomFieldDataTypes.Number =>
                JsonValue.Create(10.5m + index)!,
            CustomFieldDataTypes.Select =>
                JsonValue.Create(
                    new[] { "North", "Central", "South" }[index % 3])!,
            CustomFieldDataTypes.Boolean =>
                JsonValue.Create(index % 2 == 0)!,
            CustomFieldDataTypes.Date =>
                JsonValue.Create(
                    DateOnly.FromDateTime(now.AddDays(index))
                        .ToString("yyyy-MM-dd"))!,
            CustomFieldDataTypes.DateTime =>
                JsonValue.Create(
                    new DateTimeOffset(
                        now.AddHours(index),
                        TimeSpan.Zero).ToString("O"))!,
            CustomFieldDataTypes.Reference =>
                JsonValue.Create(
                    db.Companies.AsNoTracking()
                        .Where(x => !x.IsDeleted)
                        .Select(x => x.Id)
                        .First()
                        .ToString())!,
            CustomFieldDataTypes.Attachment =>
                new JsonArray(),
            _ => JsonValue.Create(string.Empty)!
        };

    private static void ApplyTypedIndex(
        CustomFieldIndex target,
        CustomFieldSeed seed,
        JsonNode node)
    {
        switch (seed.DataType)
        {
            case CustomFieldDataTypes.Text:
            case CustomFieldDataTypes.Select:
                target.TextValueNormalized =
                    node.GetValue<string>().Trim().ToUpperInvariant();
                target.SearchValue = node.GetValue<string>();
                break;
            case CustomFieldDataTypes.Number:
                target.NumberValue = node.GetValue<decimal>();
                target.SearchValue = target.NumberValue.Value.ToString(
                    CultureInfo.InvariantCulture);
                break;
            case CustomFieldDataTypes.Date:
                target.DateValue = DateTime.SpecifyKind(
                    DateOnly.Parse(
                        node.GetValue<string>(),
                        CultureInfo.InvariantCulture)
                    .ToDateTime(TimeOnly.MinValue),
                    DateTimeKind.Utc);
                target.SearchValue = node.GetValue<string>();
                break;
            case CustomFieldDataTypes.DateTime:
                target.DateTimeValue = DateTimeOffset.Parse(
                        node.GetValue<string>(),
                        CultureInfo.InvariantCulture)
                    .UtcDateTime;
                target.SearchValue = node.GetValue<string>();
                break;
            case CustomFieldDataTypes.Boolean:
                target.BooleanValue = node.GetValue<bool>();
                target.SearchValue =
                    target.BooleanValue.Value ? "true" : "false";
                break;
            case CustomFieldDataTypes.Reference:
                target.ReferenceValueId =
                    Guid.Parse(node.GetValue<string>());
                target.SearchValue = node.GetValue<string>();
                break;
        }
        if (seed.Unique)
        {
            var canonical = target.TextValueNormalized ??
                target.NumberValue?.ToString(
                    "G29", CultureInfo.InvariantCulture) ??
                target.DateValue?.ToString("yyyy-MM-dd") ??
                target.DateTimeValue?.ToString("O") ??
                target.BooleanValue?.ToString() ??
                target.ReferenceValueId?.ToString() ??
                string.Empty;
            target.UniqueValueHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        }
    }

    private sealed record CustomFieldSeed(
        string Resource,
        string Key,
        string Label,
        string DataType,
        int? Precision = null,
        int? Scale = null,
        string OptionsJson = "[]",
        string? ReferenceResource = null,
        bool NeedsIndex = true,
        bool AllowMultiple = false,
        bool Unique = false);

    private sealed record CustomTarget(
        Guid Id,
        string CustomData,
        Action<string> Apply);

    private static async Task SeedReportingAsync(
        ApplicationDbContext db,
        IReadOnlyList<ApplicationRole> roles,
        IReadOnlyList<ApplicationUser> users,
        ApplicationUser administrator)
    {
        var now = DateTime.UtcNow;
        var demoDate = new DateOnly(2026, 7, 28);
        // Keep the existing ten demo report/view/dashboard fixtures stable.
        // Financial statements use their dedicated page and validated FIN definitions.
        var datasets = ReportDatasetCodes.All.Where(x => !SOPDB.Reporting.FinancialReports.DatasetCodes.Values.Contains(x)).ToArray();
        var reports = new List<ReportDefinition>();
        var views = new List<ReportSavedView>();
        var dashboards = new List<Dashboard>();
        // The default saved views are private to the administrator. Other recipients use
        // explicitly shared views and are always exported under their own permissions.
        var recipients = new[] { administrator.Id };

        for (var index = 0; index < datasets.Length; index++)
        {
            var code = $"RPT{index + 1:0000}";
            var dataset = datasets[index];
            var report = await db.ReportDefinitions.SingleOrDefaultAsync(
                x => x.Code == code);
            if (report is null)
            {
                report = new ReportDefinition
                {
                    Code = code,
                    Name = $"{DatasetLabel(dataset)} Standard Report",
                    Description =
                        "System report demo untuk preview, export, saved view, dashboard, dan schedule.",
                    DatasetCode = dataset,
                    RequiredResource = RequiredResource(dataset),
                    ReportType = ReportDefinitionTypes.System,
                    Status = ReportDefinitionStatuses.Published,
                    ColumnJson = DemoReportColumns(dataset),
                    FilterJson = "{}",
                    SortJson = "[]",
                    GroupJson = "[]",
                    AggregateJson = """[{"field":"count","operator":"count"}]""",
                    CalculatedFieldJson = "[]",
                    VisualizationJson =
                        """{"type":"Table","chart":"Bar","drilldown":true}""",
                    PreviewRowLimit = 100,
                    IsSystem = true,
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id,
                    TestedAt = now,
                    TestedBy = administrator.Id,
                    TestResultJson =
                        """{"succeeded":true,"errors":[],"warnings":[]}""",
                    PublishedAt = now,
                    PublishedBy = administrator.Id
                };
                db.ReportDefinitions.Add(report);
            }
            reports.Add(report);

            var viewCode = $"RV{index + 1:00000}";
            var view = await db.ReportSavedViews.SingleOrDefaultAsync(
                x => x.Code == viewCode);
            if (view is null)
            {
                view = new ReportSavedView
                {
                    Code = viewCode,
                    ReportDefinitionId = report.Id,
                    OwnerUserId = administrator.Id,
                    Name = $"Default {DatasetLabel(dataset)}",
                    Scope = SavedViewScopes.Private,
                    FilterJson = "{}",
                    SortJson = "[]",
                    ColumnJson = report.ColumnJson,
                    IsDefault = true,
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.ReportSavedViews.Add(view);
            }
            views.Add(view);

            var dashboardCode = $"DB{index + 1:0000}";
            var dashboard = await db.Dashboards.SingleOrDefaultAsync(
                x => x.Code == dashboardCode);
            if (dashboard is null)
            {
                dashboard = new Dashboard
                {
                    Code = dashboardCode,
                    Name = $"{DatasetLabel(dataset)} Dashboard",
                    OwnerType = DashboardOwnerTypes.Role,
                    RoleId = roles[index % roles.Count].Id,
                    LayoutJson =
                        """{"columns":12,"breakpoints":["desktop","tablet","mobile"]}""",
                    IsDefault = index == 0,
                    IsActive = true,
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.Dashboards.Add(dashboard);
            }
            dashboards.Add(dashboard);

            var scheduleCode = $"RSC{index + 1:00000}";
            if (!await db.ReportSchedules.AnyAsync(x =>
                    x.Code == scheduleCode))
            {
                var frequency = (index % 4) switch
                {
                    1 => ReportScheduleFrequencies.Weekly,
                    2 => ReportScheduleFrequencies.Monthly,
                    3 => ReportScheduleFrequencies.Custom,
                    _ => ReportScheduleFrequencies.Daily
                };
                db.ReportSchedules.Add(new ReportSchedule
                {
                    Code = scheduleCode,
                    ReportDefinitionId = report.Id,
                    SavedViewId = view.Id,
                    Name = $"{DatasetLabel(dataset)} Scheduled Export",
                    Frequency = frequency,
                    Timezone = "Asia/Jakarta",
                    CronExpression = frequency == ReportScheduleFrequencies.Custom
                        ? "0 8 * * 1-5"
                        : null,
                    DeliveryTime = new TimeOnly(8, 0),
                    ValidFrom = new DateOnly(now.Year, 1, 1),
                    ValidTo = new DateOnly(now.Year, 12, 31),
                    OutputFormatsJson = JsonSerializer.Serialize(new[]
                    {
                        ReportOutputFormats.Csv,
                        ReportOutputFormats.Xlsx,
                        ReportOutputFormats.Pdf
                    }),
                    RecipientUserIdsJson = JsonSerializer.Serialize(recipients),
                    EmailAttachmentEnabled = index % 2 == 0,
                    SecureLinkExpiresInHours = 72,
                    RetryLimit = 3,
                    Status = ReportScheduleStatuses.Active,
                    NextRunAt = null,
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                });
            }
        }

        for (var dashboardIndex = 0; dashboardIndex < dashboards.Count; dashboardIndex++)
        {
            var dashboard = dashboards[dashboardIndex];
            for (var widgetIndex = 0; widgetIndex < 3; widgetIndex++)
            {
                var key = $"W{widgetIndex + 1:000}";
                if (await db.DashboardWidgets.AnyAsync(x =>
                        x.DashboardId == dashboard.Id &&
                        x.WidgetKey == key))
                {
                    continue;
                }
                var report = reports[(dashboardIndex + widgetIndex) %
                    reports.Count];
                var view = views[(dashboardIndex + widgetIndex) %
                    views.Count];
                db.DashboardWidgets.Add(new DashboardWidget
                {
                    DashboardId = dashboard.Id,
                    WidgetKey = key,
                    WidgetType = widgetIndex switch
                    {
                        0 => DashboardWidgetTypes.Kpi,
                        1 => DashboardWidgetTypes.Table,
                        _ => DashboardWidgetTypes.Chart
                    },
                    ReportDefinitionId = report.Id,
                    SavedViewId = view.Id,
                    Title = $"{DatasetLabel(report.DatasetCode)} {key}",
                    PositionJson = JsonSerializer.Serialize(new
                    {
                        x = widgetIndex * 4,
                        y = 0,
                        w = 4,
                        h = 3
                    }),
                    ConfigurationJson = JsonSerializer.Serialize(new
                    {
                        drilldown = true,
                        dataset = report.DatasetCode,
                        route = "/Reports/Overview"
                    }),
                    DrilldownRoute = $"/Reports/Overview?id={report.Id}",
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                });
            }
        }

        for (var index = 0; index < 5; index++)
        {
            var number = $"REX{index + 1:000000}";
            var execution = await db.ReportExecutions.SingleOrDefaultAsync(
                x => x.Number == number);
            if (execution is null)
            {
                var report = reports[index % reports.Count];
                var view = views[index % views.Count];
                execution = new ReportExecution
                {
                    Number = number,
                    ReportDefinitionId = report.Id,
                    SavedViewId = view.Id,
                    RequestedBy = administrator.Id,
                    RequestedAt = now.AddMinutes(index),
                    AsOfDate = demoDate.AddDays(-index),
                    SnapshotKey = DemoHash(
                        $"{report.Id:N}:{view.Id:N}:{demoDate.AddDays(-index)}"),
                    ParameterJson = "{}",
                    EffectiveFilterJson = report.FilterJson,
                    OutputFormat = ReportOutputFormats.Screen,
                    Status = ReportExecutionStatuses.Completed,
                    RowCount = 10 + index,
                    CompletedAt = now.AddMinutes(index).AddSeconds(10),
                    PermissionScopeHash = DemoHash(
                        $"{report.RequiredResource}:{administrator.Id:N}")
                };
                db.ReportExecutions.Add(execution);
            }

            var formats = new[]
            {
                ReportOutputFormats.Csv,
                ReportOutputFormats.Xlsx,
                ReportOutputFormats.Pdf
            };
            foreach (var format in formats)
            {
                if (await db.ReportExports.AnyAsync(x =>
                        x.ReportExecutionId == execution.Id &&
                        x.ExportFormat == format))
                {
                    continue;
                }
                db.ReportExports.Add(new ReportExport
                {
                    ReportExecutionId = execution.Id,
                    ExportFormat = format,
                    FileName = $"{number}.{format.ToLowerInvariant()}",
                    StorageKey =
                        $"demo/reports/{execution.Id:N}.{format.ToLowerInvariant()}",
                    RowCount = execution.RowCount,
                    MaskingApplied = true,
                    SensitiveFieldsSuppressed = true,
                    DownloadTokenHash = DemoHash(
                        $"{number}:{format}:{administrator.Id:N}"),
                    ExpiresAt = now.AddDays(14),
                    RequestedBy = administrator.Id,
                    CreatedAt = now
                });
            }
        }

        if (!await db.AuditLogs.AnyAsync(x =>
                x.Action == "REPORTING_DEMO_SEED"))
        {
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = administrator.Id,
                ActorName = administrator.FullName,
                Action = "REPORTING_DEMO_SEED",
                Resource = PermissionResources.Reporting,
                Summary =
                    "Dataset demo reporting dibuat: 10 report, 10 saved view/dashboard/schedule, 5 execution, dan 3 export per execution."
            });
        }

        await db.SaveChangesAsync();
    }

    private static string DatasetLabel(string datasetCode) => datasetCode switch
    {
        ReportDatasetCodes.BusinessPartner => "Business Partner",
        ReportDatasetCodes.InventoryStock => "Inventory Stock",
        ReportDatasetCodes.OpportunityPipeline => "Opportunity Pipeline",
        ReportDatasetCodes.FinanceReference => "Finance Reference",
        _ => datasetCode
    };

    private static string RequiredResource(string datasetCode) => datasetCode switch
    {
        ReportDatasetCodes.Company => PermissionResources.Company,
        ReportDatasetCodes.BusinessPartner => PermissionResources.BusinessPartner,
        ReportDatasetCodes.Product => PermissionResources.Product,
        ReportDatasetCodes.InventoryStock => PermissionResources.Inventory,
        ReportDatasetCodes.OpportunityPipeline => PermissionResources.Opportunity,
        ReportDatasetCodes.Quotation => PermissionResources.Quotation,
        ReportDatasetCodes.SalesOrder => PermissionResources.SalesOrder,
        ReportDatasetCodes.Purchasing => PermissionResources.Purchasing,
        ReportDatasetCodes.Payment => PermissionResources.Payment,
        ReportDatasetCodes.FinanceReference => PermissionResources.FinanceAccount,
        _ => PermissionResources.Reporting
    };

    private static string DemoReportColumns(string datasetCode) =>
        JsonSerializer.Serialize(new[]
        {
            new
            {
                field = "code",
                label = "Kode",
                sortable = true,
                filterable = true
            },
            new
            {
                field = "name",
                label = "Nama",
                sortable = true,
                filterable = true
            },
            new
            {
                field = "status",
                label = "Status",
                sortable = true,
                filterable = true
            },
            new
            {
                field = "dataset",
                label = datasetCode,
                sortable = false,
                filterable = false
            }
        });

    private static async Task SeedIntegrationAsync(
        ApplicationDbContext db,
        IReadOnlyList<ApplicationRole> roles,
        ApplicationUser administrator,
        IWebhookSecretProtector webhookSecretProtector)
    {
        var now = DateTime.UtcNow;
        var rolePool = roles.Count == 0
            ? await db.Roles
                .Where(x => !x.IsDeleted)
                .OrderByDescending(x => x.Priority)
                .ToListAsync()
            : roles.ToList();
        if (rolePool.Count == 0)
        {
            return;
        }

        var clients = new List<ApiClient>();
        for (var index = 0; index < 10; index++)
        {
            var clientId = $"demo-client-{index + 1:00}";
            var secret = $"DemoApiSecret{index + 1:00}!";
            var client = await db.ApiClients.SingleOrDefaultAsync(
                x => x.ClientId == clientId);
            if (client is null)
            {
                client = new ApiClient
                {
                    ClientId = clientId,
                    SecretHash = IntegrationApiService.HashSecret(secret),
                    SecretHint = secret.Length <= 4
                        ? secret
                        : $"...{secret[^4..]}",
                    CreatedAt = now.AddMinutes(-index),
                    CreatedBy = administrator.Id,
                    SecretRotatedAt = now.AddMinutes(-index)
                };
                db.ApiClients.Add(client);
            }

            client.Name = $"Demo Integration Client {index + 1:00}";
            client.Description =
                $"Client demo untuk kontrak API v1 dan permission Role {rolePool[index % rolePool.Count].Name}.";
            client.RoleId = rolePool[index % rolePool.Count].Id;
            client.ScopeJson = JsonSerializer.Serialize(new[]
            {
                "api:v1",
                $"resource:{PermissionResources.Label(PermissionResources.All[index % PermissionResources.All.Length]).ToLowerInvariant().Replace(' ', '-')}"
            });
            client.AllowedIpRangesJson = JsonSerializer.Serialize(new[]
            {
                "10.70.75.0/24",
                "127.0.0.1/32"
            });
            client.RateLimitPerMinute = 60 + index * 10;
            client.MaxRequestBodyBytes = 1_048_576;
            client.ValidFrom = now.AddDays(-30);
            client.ValidUntil = index == 9 ? now.AddDays(365) : null;
            client.Status = ApiClientStatuses.Active;
            client.UpdatedAt = now;
            client.UpdatedBy = administrator.Id;
            clients.Add(client);
        }
        await db.SaveChangesAsync();

        var subscriptions = new List<WebhookSubscription>();
        var eventTypes = new[]
        {
            "finance.general_journal.created",
            "sales.quotation.accepted",
            "sales.sales_order.confirmed",
            "sales.sales_invoice.approved",
            "payment.payment.approved"
        };
        for (var index = 0; index < 10; index++)
        {
            var code = $"WHDEMO{index + 1:000}";
            var secret = $"DemoWebhookSecret{index + 1:00}!";
            var subscription = await db.WebhookSubscriptions
                .SingleOrDefaultAsync(x => x.Code == code);
            if (subscription is not null) { subscriptions.Add(subscription); continue; }
            if (subscription is null)
            {
                var protectedSecret = webhookSecretProtector.Protect(secret);
                subscription = new WebhookSubscription
                {
                    Code = code,
                    SecretHash = protectedSecret.Hash,
                    SigningSecretEncrypted = protectedSecret.Ciphertext,
                    SigningSecretKeyReference =
                        protectedSecret.EncryptionKeyReference,
                    SecretHint = protectedSecret.Hint,
                    CreatedAt = now.AddMinutes(-index),
                    CreatedBy = administrator.Id
                };
                db.WebhookSubscriptions.Add(subscription);
            }
            else if (subscription.SigningSecretEncrypted.Length == 0 ||
                     string.IsNullOrWhiteSpace(
                         subscription.SigningSecretKeyReference) ||
                     !string.Equals(
                         subscription.SecretHash,
                         webhookSecretProtector.Hash(secret),
                         StringComparison.OrdinalIgnoreCase))
            {
                var protectedSecret = webhookSecretProtector.Protect(secret);
                subscription.SecretHash = protectedSecret.Hash;
                subscription.SigningSecretEncrypted = protectedSecret.Ciphertext;
                subscription.SigningSecretKeyReference =
                    protectedSecret.EncryptionKeyReference;
                subscription.SecretHint = protectedSecret.Hint;
            }

            subscription.ApiClientId = clients[index % clients.Count].Id;
            subscription.Name = $"Demo Webhook {index + 1:00}";
            subscription.EndpointUrl =
                $"https://integrations.example.test/webhooks/{index + 1:00}";
            subscription.EventTypesJson = JsonSerializer.Serialize(
                eventTypes.Skip(index % eventTypes.Length)
                    .Concat(eventTypes.Take(index % eventTypes.Length))
                    .Take(3)
                    .ToArray());
            subscription.FilterJson = JsonSerializer.Serialize(new
            {
                company = "CMP0001",
                demo = true
            });
            subscription.Status = WebhookSubscriptionStatuses.Paused;
            subscription.IncludePayload = index % 3 != 0;
            subscription.ValidFrom = now.AddDays(-30);
            subscription.ValidUntil = null;
            subscription.UpdatedAt = now;
            subscription.UpdatedBy = administrator.Id;
            subscriptions.Add(subscription);
        }
        await db.SaveChangesAsync();

        // Business event history is produced by audited domain actions. Do not
        // fabricate posted outbox messages or successful HTTP delivery attempts.
        // Existing examples are retained for explicit administrator reconciliation.

    }

    private static string DemoHash(string value) =>
        Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant();

    private static async Task<IReadOnlyList<ApplicationRole>> SeedRolesAsync(
        ApplicationDbContext db,
        RoleManager<ApplicationRole> roleManager)
    {
        var definitions = new[]
        {
            new DemoRole("RL0004", "Sales Manager", 90,
                [PermissionResources.BusinessPartner, PermissionResources.BusinessPartnerGroup, PermissionResources.HolidayCalendar, PermissionResources.Product, PermissionResources.Opportunity, PermissionResources.Quotation, PermissionResources.SalesOrder, PermissionResources.Payment, PermissionResources.Reporting], true),
            new DemoRole("RL0005", "Sales Representative", 80,
                [PermissionResources.BusinessPartner, PermissionResources.BusinessPartnerGroup, PermissionResources.HolidayCalendar, PermissionResources.Product, PermissionResources.Opportunity, PermissionResources.Quotation, PermissionResources.SalesOrder, PermissionResources.Payment, PermissionResources.Reporting], true),
            new DemoRole("RL0006", "Purchasing Manager", 70,
                [PermissionResources.BusinessPartner, PermissionResources.BusinessPartnerGroup, PermissionResources.HolidayCalendar, PermissionResources.Product, PermissionResources.Inventory, PermissionResources.Purchasing, PermissionResources.Payment, PermissionResources.Reporting], true),
            new DemoRole("RL0007", "Warehouse Operator", 60,
                [PermissionResources.HolidayCalendar, PermissionResources.Product, PermissionResources.Inventory, PermissionResources.Reporting], true),
            new DemoRole("RL0008", "Finance Manager", 70,
                [
                    PermissionResources.BusinessPartner,
                    PermissionResources.BusinessPartnerGroup,
                    PermissionResources.HolidayCalendar,
                    PermissionResources.Currency,
                    PermissionResources.ExchangeRate,
                    PermissionResources.SalesPriceList,
                    PermissionResources.PurchasePriceList,
                    PermissionResources.Bank,
                    PermissionResources.PartnerBankAccount,
                    PermissionResources.PaymentTerm,
                    PermissionResources.PaymentMethod,
                    PermissionResources.Payment,
                    PermissionResources.GeneralJournal,
                    PermissionResources.Purchasing,
                    PermissionResources.Reporting,
                    PermissionResources.FinanceAccount,
                    PermissionResources.TaxCode,
                    PermissionResources.FiscalPeriod,
                    PermissionResources.Quotation,
                    PermissionResources.SalesOrder
                ], false),
            new DemoRole("RL0009", "Approver", 75,
                [PermissionResources.Opportunity, PermissionResources.Quotation, PermissionResources.SalesOrder], true),
            new DemoRole("RL0010", "Auditor", 65,
                PermissionResources.All, false)
        };

        var result = new List<ApplicationRole>();
        foreach (var definition in definitions)
        {
            var role = await roleManager.FindByNameAsync(definition.Name);
            if (role is null)
            {
                role = new ApplicationRole
                {
                    Id = Guid.NewGuid(),
                    Code = definition.Code,
                    Name = definition.Name,
                    Description = $"Role demo untuk fungsi {definition.Name}.",
                    IsSystem = false,
                    IsDefault = false,
                    Priority = definition.Priority
                };
                EnsureSuccess(await roleManager.CreateAsync(role), $"membuat role demo {definition.Name}");
            }

            await EnsurePermissionsAsync(
                db,
                role.Id,
                definition.Resources
                    .Append(PermissionResources.Task)
                    .Append(PermissionResources.Position)
                    .Append(PermissionResources.Workflow)
                    .Distinct()
                    .ToArray(),
                definition.AllowWrite);
            result.Add(role);
        }

        return result;
    }

    private static async Task<IReadOnlyList<ApplicationUser>> SeedUsersAsync(
        UserManager<ApplicationUser> userManager,
        IReadOnlyList<ApplicationRole> roles)
    {
        var fullNames = new[]
        {
            "Andi Pratama", "Budi Santoso", "Citra Lestari",
            "Dewi Anggraini", "Eko Saputra", "Fitri Handayani",
            "Gilang Ramadhan", "Hana Permata", "Indra Wijaya"
        };

        var users = new List<ApplicationUser>();
        for (var index = 0; index < fullNames.Length; index++)
        {
            var sequence = index + 1;
            var email = $"demo.user{sequence:00}@example.co.id";
            var user = await userManager.FindByEmailAsync(email);
            var role = roles[index % roles.Count];
            if (user is null)
            {
                user = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = $"demo.user{sequence:00}",
                    Email = email,
                    EmailCanonical = EmailCanonicalizer.Canonicalize(email),
                    EmailConfirmed = true,
                    FullName = fullNames[index],
                    PhoneNumber = $"+628120000{sequence:000}",
                    Status = UserStatuses.Active,
                    PreferredLanguage = "id-ID",
                    PreferredTimezone = "Asia/Jakarta",
                    PrimaryRoleId = role.Id,
                    InternalNote = "Akun demo otomatis; bukan data produksi."
                };
                user.PasswordHash = userManager.PasswordHasher.HashPassword(
                    user,
                    DemoUserPassword);
                EnsureSuccess(
                    await userManager.CreateAsync(user),
                    $"membuat user demo {email}");
            }
            else if (!await userManager.CheckPasswordAsync(
                         user,
                         DemoUserPassword) &&
                     (await userManager.CheckPasswordAsync(
                          user,
                          LegacyDemoUserPassword) ||
                      !await userManager.HasPasswordAsync(user)))
            {
                user.PasswordHash = userManager.PasswordHasher.HashPassword(
                    user,
                    DemoUserPassword);
                user.SecurityStamp = Guid.NewGuid().ToString("N");
                EnsureSuccess(
                    await userManager.UpdateAsync(user),
                    $"memigrasikan password default user demo {email}");
            }

            if (!await userManager.IsInRoleAsync(user, role.Name!))
            {
                EnsureSuccess(
                    await userManager.AddToRoleAsync(user, role.Name!),
                    $"memberikan role {role.Name} ke {email}");
            }

            users.Add(user);
        }

        return users;
    }

    private static async Task SeedSettingsAsync(ApplicationDbContext db)
    {
        var settings = new[]
        {
            new SystemSetting
            {
                Module = "Inventory",
                SettingKey = "inventory.allow_negative_stock",
                Label = "Izinkan stok negatif",
                Description = "Default global untuk transaksi stok demo.",
                DataType = "Boolean",
                Scope = "Company",
                Value = "false",
                IsSystem = true,
                IsCritical = true
            },
            new SystemSetting
            {
                Module = "Sales",
                SettingKey = "sales.quotation_valid_days",
                Label = "Masa berlaku quotation",
                Description = "Jumlah hari default masa berlaku quotation.",
                DataType = "Integer",
                Scope = "Company",
                Value = "14",
                IsSystem = true
            },
            new SystemSetting
            {
                Module = "Sales",
                SettingKey = "sales.quotation_discount_approval_percent",
                Label = "Batas approval diskon quotation",
                Description = "Diskon line quotation di atas batas ini akan masuk status PendingApproval.",
                DataType = "Decimal",
                Scope = "Company",
                Value = "10",
                IsSystem = true
            }
        };

        foreach (var setting in settings)
        {
            if (!await db.SystemSettings.AnyAsync(x => x.SettingKey == setting.SettingKey))
            {
                db.SystemSettings.Add(setting);
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<Position>> SeedPositionsAsync(
        ApplicationDbContext db,
        Company company,
        IReadOnlyList<ApplicationUser> users,
        ApplicationUser administrator)
    {
        var departments = await db.Departments
            .OrderBy(x => x.Code)
            .Take(10)
            .ToListAsync();
        var names = new[]
        {
            "Chief Executive Officer",
            "Sales Director",
            "Purchasing Director",
            "Finance Manager",
            "Warehouse Manager",
            "Sales Supervisor",
            "Purchasing Supervisor",
            "Accounting Supervisor",
            "Inventory Controller",
            "Internal Auditor"
        };
        var positions = new List<Position>();
        for (var index = 0; index < names.Length; index++)
        {
            var code = $"POS{index + 1:0000}";
            var position = await db.Positions.SingleOrDefaultAsync(
                x => x.Code == code);
            if (position is null)
            {
                position = new Position
                {
                    CompanyId = company.Id,
                    DepartmentId = departments[index % departments.Count].Id,
                    Code = code,
                    ReferenceCode = $"ORG-{index + 1:000}",
                    Name = names[index],
                    Description =
                        "Position demo untuk hierarchy, acting position, dan workflow approval.",
                    Level = index == 0 ? 1 : index < 5 ? 2 : 3,
                    IsManagerial = index < 8,
                    InternalNote = "Position demo otomatis.",
                    CreatedBy = administrator.Id,
                    UpdatedBy = administrator.Id
                };
                db.Positions.Add(position);
                await db.SaveChangesAsync();
            }
            positions.Add(position);

            for (var detail = 0; detail < 3; detail++)
            {
                var userIndex = (index + detail) % users.Count;
                var user = users[userIndex];
                if (!await db.UserPositions.AnyAsync(x =>
                        x.PositionId == position.Id &&
                        x.UserId == user.Id))
                {
                    db.UserPositions.Add(new UserPosition
                    {
                        PositionId = position.Id,
                        UserId = user.Id,
                        DepartmentId = position.DepartmentId,
                        IsPrimary = detail == 0 && index < users.Count,
                        ValidFrom = new DateOnly(2026, 1, 1),
                        ValidTo = new DateOnly(9999, 12, 31),
                        CreatedBy = administrator.Id
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        for (var index = 1; index < positions.Count; index++)
        {
            var parent = index <= 4 ? positions[0] : positions[(index - 1) % 5];
            if (!await db.PositionParents.AnyAsync(x =>
                    x.ChildPositionId == positions[index].Id &&
                    x.ParentPositionId == parent.Id))
            {
                db.PositionParents.Add(new PositionParent
                {
                    ChildPositionId = positions[index].Id,
                    ParentPositionId = parent.Id,
                    ValidFrom = new DateOnly(2026, 1, 1),
                    ValidTo = new DateOnly(9999, 12, 31),
                    CreatedBy = administrator.Id
                });
            }
        }
        var sequence = await db.CodeSequences.SingleOrDefaultAsync(
            x => x.EntityType == "POSITION");
        if (sequence is not null && sequence.NextNumber < 11)
        {
            sequence.NextNumber = 11;
            sequence.UpdatedAt = DateTime.UtcNow;
            sequence.Version++;
        }
        await db.SaveChangesAsync();
        return positions;
    }

    private static async Task<IReadOnlyList<Currency>> SeedCurrenciesAsync(
        ApplicationDbContext db,
        ApplicationUser administrator)
    {
        var definitions = new[]
        {
            ("IDR", "360", "Indonesian Rupiah", "Rp", 2),
            ("USD", "840", "US Dollar", "$", 2),
            ("SGD", "702", "Singapore Dollar", "S$", 2),
            ("EUR", "978", "Euro", "€", 2),
            ("JPY", "392", "Japanese Yen", "¥", 0),
            ("GBP", "826", "Pound Sterling", "£", 2),
            ("AUD", "036", "Australian Dollar", "A$", 2),
            ("CNY", "156", "Chinese Yuan", "¥", 2),
            ("MYR", "458", "Malaysian Ringgit", "RM", 2),
            ("THB", "764", "Thai Baht", "฿", 2)
        };
        var demoCodes = definitions.Select(x => x.Item1).ToArray();

        for (var index = 0; index < definitions.Length; index++)
        {
            var item = definitions[index];
            var currency = await db.Currencies.SingleOrDefaultAsync(x =>
                x.CurrencyCode == item.Item1 ||
                (x.CurrencyCode == string.Empty &&
                 x.Code == item.Item1));
            if (currency is null)
            {
                currency = new Currency
                {
                    Code = $"CUR{index + 1:0000}",
                    CurrencyCode = item.Item1,
                    CreatedBy = administrator.Id
                };
                db.Currencies.Add(currency);
            }
            currency.Code = $"CUR{index + 1:0000}";
            currency.CurrencyCode = item.Item1;
            currency.IsoCode = item.Item1;
            currency.IsoNumericCode = item.Item2;
            currency.Name = item.Item3;
            currency.Symbol = item.Item4;
            currency.MinorUnitDigits = item.Item5;
            currency.RoundingIncrement = item.Item5 == 0
                ? 1m
                : 0.01m;
            currency.SymbolPosition =
                CurrencySymbolPositions.Before;
            currency.IsIsoCurrency = true;
            currency.IsSalesEnabled = true;
            currency.IsPurchaseEnabled = true;
            currency.IsActive = true;
            currency.IsDeleted = false;
            currency.UpdatedAt = DateTime.UtcNow;
            currency.UpdatedBy = administrator.Id;
        }

        await db.SaveChangesAsync();
        return await db.Currencies
            .Where(x => demoCodes.Contains(x.CurrencyCode))
            .OrderBy(x => x.CurrencyCode == "IDR" ? 0 : 1)
            .ThenBy(x => x.CurrencyCode)
            .Take(10)
            .ToListAsync();
    }

    private static async Task SeedExchangeRatesAsync(
        ApplicationDbContext db,
        IReadOnlyList<Currency> currencies,
        ApplicationUser administrator)
    {
        var baseCurrency = currencies.Single(
            x => x.CurrencyCode == "IDR");
        var values = new Dictionary<string, decimal>(
            StringComparer.Ordinal)
        {
            ["USD"] = 16250m,
            ["SGD"] = 12650m,
            ["EUR"] = 19050m,
            ["JPY"] = 109.5m,
            ["GBP"] = 22000m,
            ["AUD"] = 10650m,
            ["CNY"] = 2260m,
            ["MYR"] = 3830m,
            ["THB"] = 502m
        };
        var definitions = currencies
            .Where(x => x.Id != baseCurrency.Id)
            .Select(x => (
                Currency: x,
                Date: new DateOnly(2026, 7, 1),
                Rate: values[x.CurrencyCode]))
            .Append((
                Currency: currencies.Single(x => x.CurrencyCode == "USD"),
                Date: new DateOnly(2026, 7, 2),
                Rate: 16275m))
            .ToList();

        foreach (var definition in definitions)
        {
            if (await db.ExchangeRates.AnyAsync(x =>
                    x.CurrencyId == definition.Currency.Id &&
                    x.BaseCurrencyId == baseCurrency.Id &&
                    x.RateDate == definition.Date &&
                    x.VersionNo == 1))
            {
                continue;
            }
            db.ExchangeRates.Add(new ExchangeRate
            {
                CurrencyId = definition.Currency.Id,
                BaseCurrencyId = baseCurrency.Id,
                RateDate = definition.Date,
                Rate = definition.Rate,
                SourceType = ExchangeRateSourceTypes.Manual,
                VersionNo = 1,
                EffectiveAt = new DateTime(
                    definition.Date.Year,
                    definition.Date.Month,
                    definition.Date.Day,
                    0,
                    0,
                    0,
                    DateTimeKind.Utc),
                IsCurrent = true,
                CurrentKey =
                    $"{definition.Currency.Id:N}:{baseCurrency.Id:N}:{definition.Date:yyyyMMdd}",
                InternalNote = "Demo standard daily rate",
                CreatedBy = administrator.Id
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<Branch>> SeedBranchesAsync(
        ApplicationDbContext db,
        Company company)
    {
        var names = new[]
        {
            "Jakarta Head Office", "Surabaya", "Bandung", "Medan", "Makassar",
            "Semarang", "Palembang", "Denpasar", "Balikpapan", "Yogyakarta"
        };
        var demoCodes = Enumerable.Range(1, names.Length)
            .Select(x => $"BR{x:0000}")
            .ToArray();

        for (var index = 0; index < names.Length; index++)
        {
            var code = $"BR{index + 1:0000}";
            if (!await db.Branches.AnyAsync(x => x.Code == code))
            {
                db.Branches.Add(new Branch
                {
                    CompanyId = company.Id,
                    Code = code,
                    Name = names[index],
                    Address = $"Alamat operasional {names[index]}, Indonesia",
                    Phone = $"+62210000{index + 1:000}",
                    Email = $"branch{index + 1:00}@example.co.id",
                    IsHeadOffice = index == 0
                });
            }
        }

        await db.SaveChangesAsync();
        return await db.Branches.Where(x => demoCodes.Contains(x.Code))
            .OrderBy(x => x.Code).ToListAsync();
    }

    private static async Task SeedHolidayCalendarAsync(
        ApplicationDbContext db,
        Company company,
        IReadOnlyList<Branch> branches,
        ApplicationUser administrator)
    {
        var companyDates = new[]
        {
            new
            {
                Code = "HLD0001",
                Date = new DateOnly(2026, 1, 1),
                Name = "Tahun Baru",
                Type = HolidayCalendarEventTypes.PublicHoliday,
                Recurring = true
            },
            new
            {
                Code = "HLD0002",
                Date = new DateOnly(2026, 5, 1),
                Name = "Hari Buruh",
                Type = HolidayCalendarEventTypes.PublicHoliday,
                Recurring = true
            },
            new
            {
                Code = "HLD0003",
                Date = new DateOnly(2026, 8, 17),
                Name = "Hari Kemerdekaan",
                Type = HolidayCalendarEventTypes.PublicHoliday,
                Recurring = true
            },
            new
            {
                Code = "HLD0004",
                Date = new DateOnly(2026, 12, 25),
                Name = "Libur Natal",
                Type = HolidayCalendarEventTypes.PublicHoliday,
                Recurring = true
            },
            new
            {
                Code = "HLD0005",
                Date = new DateOnly(2026, 12, 31),
                Name = "Stock Take Nasional",
                Type = HolidayCalendarEventTypes.CutOff,
                Recurring = false
            }
        };
        var now = DateTime.UtcNow;
        foreach (var definition in companyDates)
        {
            var item = await db.HolidayCalendarEvents.SingleOrDefaultAsync(
                x => x.Code == definition.Code);
            if (item is null)
            {
                item = new HolidayCalendarEvent
                {
                    Code = definition.Code,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.HolidayCalendarEvents.Add(item);
            }
            item.CompanyId = company.Id;
            item.BranchId = null;
            item.HolidayDate = definition.Date;
            item.ReferenceCode = $"DEMO-{definition.Code}";
            item.Name = definition.Name;
            item.HolidayType = definition.Type;
            item.IsRecurringAnnual = definition.Recurring;
            item.IsActive = true;
            item.IsDeleted = false;
            item.Description = "Demo operational non-business day Company.";
            item.UpdatedAt = now;
            item.UpdatedBy = administrator.Id;
            if (item.Version > 0)
            {
                item.Version++;
            }
        }

        var branchDefinitions = branches.Take(5)
            .Select((branch, index) => new
            {
                Code = $"HLD{index + 6:0000}",
                Branch = branch,
                Date = new DateOnly(2026, 2 + index, 15),
                Name = $"Libur Operasional {branch.Code}",
                Type = HolidayCalendarEventTypes.BranchHoliday
            })
            .ToArray();
        foreach (var definition in branchDefinitions)
        {
            var item = await db.HolidayCalendarEvents.SingleOrDefaultAsync(
                x => x.Code == definition.Code);
            if (item is null)
            {
                item = new HolidayCalendarEvent
                {
                    Code = definition.Code,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.HolidayCalendarEvents.Add(item);
            }
            item.CompanyId = company.Id;
            item.BranchId = definition.Branch.Id;
            item.HolidayDate = definition.Date;
            item.ReferenceCode = $"DEMO-{definition.Code}";
            item.Name = definition.Name;
            item.HolidayType = definition.Type;
            item.IsRecurringAnnual = false;
            item.IsActive = true;
            item.IsDeleted = false;
            item.Description = $"Demo non-business day khusus {definition.Branch.Name}.";
            item.UpdatedAt = now;
            item.UpdatedBy = administrator.Id;
            if (item.Version > 0)
            {
                item.Version++;
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<Warehouse>> SeedWarehousesAsync(
        ApplicationDbContext db,
        IReadOnlyList<Branch> branches)
    {
        var demoCodes = Enumerable.Range(1, branches.Count)
            .Select(x => $"WH{x:0000}")
            .ToArray();

        for (var index = 0; index < branches.Count; index++)
        {
            var code = $"WH{index + 1:0000}";
            if (!await db.Warehouses.AnyAsync(x => x.Code == code))
            {
                db.Warehouses.Add(new Warehouse
                {
                    BranchId = branches[index].Id,
                    Code = code,
                    Name = $"Gudang Utama {branches[index].Name}",
                    WarehouseType = "Physical",
                    Address = branches[index].Address,
                    AllowNegativeStock = index % 3 == 0,
                    IsDefaultReceipt = true,
                    IsDefaultIssue = true
                });
            }
        }

        await db.SaveChangesAsync();
        return await db.Warehouses.Where(x => demoCodes.Contains(x.Code))
            .OrderBy(x => x.Code).ToListAsync();
    }

    private static async Task<IReadOnlyList<Department>> SeedDepartmentsAsync(
        ApplicationDbContext db,
        Company company,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<ApplicationUser> users)
    {
        var names = new[]
        {
            "Sales", "Purchasing", "Warehouse", "Finance", "Accounting",
            "Human Resources", "Information Technology", "Customer Service",
            "Management", "Internal Audit"
        };

        for (var index = 0; index < names.Length; index++)
        {
            var code = $"DP{index + 1:0000}";
            if (!await db.Departments.AnyAsync(x => x.Code == code))
            {
                db.Departments.Add(new Department
                {
                    CompanyId = company.Id,
                    BranchId = index < branches.Count ? branches[index].Id : null,
                    ManagerUserId = users[index % users.Count].Id,
                    Code = code,
                    Name = names[index],
                    InternalNote = "Department demo otomatis."
                });
            }
        }

        await db.SaveChangesAsync();
        var demoCodes = Enumerable.Range(1, names.Length)
            .Select(x => $"DP{x:0000}")
            .ToArray();
        return await db.Departments
            .Where(x => demoCodes.Contains(x.Code))
            .OrderBy(x => x.Code)
            .ToListAsync();
    }

    private static async Task<IReadOnlyList<BusinessPartner>> SeedBusinessPartnersAsync(
        ApplicationDbContext db)
    {
        var definitions = new[]
        {
            ("PT Nusantara Retail", "Customer"),
            ("CV Maju Bersama", "Both"),
            ("PT Sumber Teknologi", "Customer"),
            ("PT Karya Distribusi", "Both"),
            ("CV Berkah Utama", "Customer"),
            ("PT Global Supplier", "Supplier"),
            ("PT Sentosa Logistik", "Supplier"),
            ("CV Prima Packaging", "Supplier"),
            ("PT Mitra Nasional", "Both"),
            ("Koperasi Sejahtera", "Customer")
        };
        var demoCodes = Enumerable.Range(1, definitions.Length)
            .Select(x => $"BP{x:0000}")
            .ToArray();

        for (var index = 0; index < definitions.Length; index++)
        {
            var code = $"BP{index + 1:0000}";
            if (!await db.BusinessPartners.AnyAsync(x => x.Code == code))
            {
                db.BusinessPartners.Add(new BusinessPartner
                {
                    Code = code,
                    Name = definitions[index].Item1,
                    PartnerType = definitions[index].Item2,
                    TaxId = $"01000000{index + 1:02}000",
                    Phone = $"+62215550{index + 1:000}",
                    Email = $"partner{index + 1:00}@example.co.id",
                    Address = $"Alamat business partner {index + 1}, Indonesia"
                });
            }
        }

        await db.SaveChangesAsync();
        return await db.BusinessPartners.Where(x => demoCodes.Contains(x.Code))
            .OrderBy(x => x.Code).ToListAsync();
    }

    private static async Task SeedBankingAsync(
        ApplicationDbContext db,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<Currency> currencies,
        ApplicationUser administrator,
        IPartnerBankAccountProtector protector)
    {
        var definitions = new[]
        {
            ("002", "Bank Rakyat Indonesia", "BRI", BankTypes.Commercial, "BRINIDJA"),
            ("008", "Bank Mandiri", "Mandiri", BankTypes.Commercial, "BMRIIDJA"),
            ("009", "Bank Negara Indonesia", "BNI", BankTypes.Commercial, "BNINIDJA"),
            ("014", "Bank Central Asia", "BCA", BankTypes.Commercial, "CENAIDJA"),
            ("022", "Bank CIMB Niaga", "CIMB Niaga", BankTypes.Commercial, "BNIAIDJA"),
            ("011", "Bank Danamon Indonesia", "Danamon", BankTypes.Commercial, "BDINIDJA"),
            ("013", "Bank Permata", "Permata", BankTypes.Commercial, "BBBAIDJA"),
            ("200", "Bank Tabungan Negara", "BTN", BankTypes.Commercial, "BTANIDJA"),
            ("426", "Bank Mega", "Mega", BankTypes.Commercial, "MEGAIDJA"),
            ("950", "Bank Digital Demo", "Digital Demo", BankTypes.Digital, "DEMOIDJ1")
        };
        var now = DateTime.UtcNow;
        for (var index = 0; index < definitions.Length; index++)
        {
            var code = $"BNK{index + 1:0000}";
            if (!await db.Banks.AnyAsync(x => x.Code == code))
            {
                var definition = definitions[index];
                db.Banks.Add(new Bank
                {
                    Code = code,
                    BankCode = definition.Item1,
                    Name = definition.Item2,
                    ShortName = definition.Item3,
                    BankType = definition.Item4,
                    CountryCode = "ID",
                    SwiftBic = definition.Item5,
                    Website = $"https://bank-demo-{index + 1}.example",
                    IsActive = true,
                    InternalNote = "Bank demo; bukan instruksi pembayaran.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                });
            }
        }
        await db.SaveChangesAsync();

        var banks = await db.Banks
            .Where(x => x.Code.StartsWith("BNK"))
            .OrderBy(x => x.Code)
            .Take(10)
            .ToListAsync();
        var purposes = new[]
        {
            BankAccountPurposes.Both,
            BankAccountPurposes.Payment,
            BankAccountPurposes.Receipt
        };
        for (var partnerIndex = 0;
             partnerIndex < partners.Count;
             partnerIndex++)
        {
            for (var sequence = 0; sequence < 3; sequence++)
            {
                var ordinal = (partnerIndex * 3) + sequence + 1;
                var code = $"PBA{ordinal:00000}";
                if (await db.PartnerBankAccounts.AnyAsync(
                        x => x.Code == code))
                {
                    continue;
                }
                var protectedNumber = protector.Protect(
                    $"701{partnerIndex + 1:00}{sequence + 1:00}260727");
                var verification = sequence switch
                {
                    0 => BankAccountVerificationStatuses.Verified,
                    1 => BankAccountVerificationStatuses.Pending,
                    _ => BankAccountVerificationStatuses.Unverified
                };
                db.PartnerBankAccounts.Add(new PartnerBankAccount
                {
                    BusinessPartnerId = partners[partnerIndex].Id,
                    Code = code,
                    BankId = banks[
                        (partnerIndex + sequence) % banks.Count].Id,
                    BankBranchName =
                        $"Cabang Demo {partnerIndex + 1:00}-{sequence + 1}",
                    AccountNumberEncrypted =
                        protectedNumber.Ciphertext,
                    EncryptionKeyReference =
                        protectedNumber.EncryptionKeyReference,
                    AccountNumberHash = protectedNumber.Hash,
                    AccountNumberLast4 = protectedNumber.Last4,
                    AccountHolderName = partners[partnerIndex].Name,
                    CurrencyId = currencies[
                        sequence % currencies.Count].Id,
                    SwiftBic = banks[
                        (partnerIndex + sequence) % banks.Count].SwiftBic,
                    Purpose = purposes[sequence],
                    VerificationStatus = verification,
                    VerifiedAt = verification ==
                        BankAccountVerificationStatuses.Verified
                            ? now
                            : null,
                    VerifiedBy = verification ==
                        BankAccountVerificationStatuses.Verified
                            ? administrator.Id
                            : null,
                    IsActive = true,
                    InternalNote =
                        "Rekening demo terenkripsi; bukan rekening riil.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                });
            }
        }
        await db.SaveChangesAsync();

        foreach (var partner in partners)
        {
            var primaryAccount = await db.PartnerBankAccounts
                .Where(x =>
                    x.BusinessPartnerId == partner.Id &&
                    x.Purpose == BankAccountPurposes.Both &&
                    x.IsActive &&
                    !x.IsDeleted)
                .OrderBy(x => x.Code)
                .FirstAsync();
            foreach (var direction in BankAccountDirections.All)
            {
                if (!await db.PartnerBankAccountPrimaries.AnyAsync(x =>
                        x.BusinessPartnerId == partner.Id &&
                        x.CurrencyId == primaryAccount.CurrencyId &&
                        x.Direction == direction))
                {
                    db.PartnerBankAccountPrimaries.Add(
                        new PartnerBankAccountPrimary
                        {
                            BusinessPartnerId = partner.Id,
                            CurrencyId = primaryAccount.CurrencyId,
                            Direction = direction,
                            PartnerBankAccountId = primaryAccount.Id,
                            CreatedAt = now,
                            CreatedBy = administrator.Id,
                            UpdatedAt = now,
                            UpdatedBy = administrator.Id
                        });
                }
            }
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedPaymentTermsAsync(
        ApplicationDbContext db,
        ApplicationUser administrator)
    {
        var definitions = new[]
        {
            ("Net 30", PaymentTermAppliesTo.Both),
            ("Net 45 Sales", PaymentTermAppliesTo.Sales),
            ("Net 60 Purchase", PaymentTermAppliesTo.Purchase),
            ("Monthly Three Stage", PaymentTermAppliesTo.Both),
            ("Customer Milestone", PaymentTermAppliesTo.Sales),
            ("Supplier Milestone", PaymentTermAppliesTo.Purchase),
            ("End of Month", PaymentTermAppliesTo.Both),
            ("Next Month 15", PaymentTermAppliesTo.Both),
            ("Quarter Split", PaymentTermAppliesTo.Sales),
            ("Procurement Split", PaymentTermAppliesTo.Purchase)
        };
        var now = DateTime.UtcNow;
        var terms = new List<PaymentTerm>();
        for (var index = 0; index < definitions.Length; index++)
        {
            var code = $"PTM{index + 1:0000}";
            var term = await db.PaymentTerms.SingleOrDefaultAsync(
                x => x.Code == code);
            if (term is null)
            {
                term = new PaymentTerm
                {
                    Code = code,
                    Name = definitions[index].Item1,
                    AppliesTo = definitions[index].Item2,
                    BusinessDayAdjustment =
                        PaymentTermBusinessDayAdjustments.NextBusinessDay,
                    Description =
                        $"Termin demo {definitions[index].Item1}.",
                    IsActive = false,
                    InternalNote =
                        "Payment Term demo; berlaku untuk dokumen baru.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.PaymentTerms.Add(term);
            }
            else
            {
                var expectedLines =
                    PaymentTermLineSeeds(index);
                var existingLines = await db.PaymentTermLines
                    .Where(x => x.PaymentTermId == term.Id)
                    .OrderBy(x => x.SequenceNo)
                    .ToListAsync();
                var needsRepair =
                    existingLines.Count != expectedLines.Count ||
                    existingLines.Sum(x => x.Percentage) != 100m ||
                    expectedLines.Any(expected =>
                        !existingLines.Any(existing =>
                            existing.SequenceNo ==
                                expected.SequenceNo &&
                            existing.Percentage ==
                                expected.Percentage &&
                            existing.DueBasis ==
                                expected.DueBasis &&
                            existing.DueDays ==
                                expected.DueDays &&
                            existing.DayOfMonth ==
                                expected.DayOfMonth &&
                            existing.Description ==
                                expected.Description));
                if (needsRepair && term.IsActive)
                {
                    term.IsActive = false;
                    term.UpdatedAt = now;
                    term.UpdatedBy = administrator.Id;
                    term.Version++;
                }
            }
            terms.Add(term);
        }
        await db.SaveChangesAsync();

        for (var index = 0; index < terms.Count; index++)
        {
            var term = terms[index];
            var expectedLines = PaymentTermLineSeeds(index);
            var existingLines = await db.PaymentTermLines
                .Where(x => x.PaymentTermId == term.Id)
                .ToListAsync();
            var changed = false;
            foreach (var extra in existingLines.Where(existing =>
                         expectedLines.All(expected =>
                             expected.SequenceNo !=
                             existing.SequenceNo)))
            {
                extra.IsDeleted = true;
                extra.DeletedAt = now;
                extra.DeletedBy = administrator.Id;
                extra.UpdatedAt = now;
                extra.UpdatedBy = administrator.Id;
                extra.Version++;
                changed = true;
            }
            foreach (var expected in expectedLines)
            {
                var line = existingLines.SingleOrDefault(x =>
                    x.SequenceNo == expected.SequenceNo);
                if (line is null)
                {
                    db.PaymentTermLines.Add(new PaymentTermLine
                    {
                        PaymentTermId = term.Id,
                        SequenceNo = expected.SequenceNo,
                        Percentage = expected.Percentage,
                        DueBasis = expected.DueBasis,
                        DueDays = expected.DueDays,
                        DayOfMonth = expected.DayOfMonth,
                        Description = expected.Description,
                        CreatedAt = now,
                        CreatedBy = administrator.Id,
                        UpdatedAt = now,
                        UpdatedBy = administrator.Id
                    });
                    changed = true;
                    continue;
                }
                if (line.Percentage == expected.Percentage &&
                    line.DueBasis == expected.DueBasis &&
                    line.DueDays == expected.DueDays &&
                    line.DayOfMonth == expected.DayOfMonth &&
                    line.Description == expected.Description)
                {
                    continue;
                }
                line.Percentage = expected.Percentage;
                line.DueBasis = expected.DueBasis;
                line.DueDays = expected.DueDays;
                line.DayOfMonth = expected.DayOfMonth;
                line.Description = expected.Description;
                line.UpdatedAt = now;
                line.UpdatedBy = administrator.Id;
                line.Version++;
                changed = true;
            }
            if (changed)
            {
                term.UpdatedAt = now;
                term.UpdatedBy = administrator.Id;
                term.Version++;
            }
        }
        await db.SaveChangesAsync();

        foreach (var term in terms.Where(x => !x.IsActive))
        {
            term.IsActive = true;
            term.UpdatedAt = now;
            term.UpdatedBy = administrator.Id;
            term.Version++;
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedFinanceAccountsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Currency> currencies,
        ApplicationUser administrator)
    {
        var now = DateTime.UtcNow;
        var typeSeeds = new[]
        {
            ("AST", "Assets", FinanceAccountSystemTypes.Asset),
            ("LIA", "Liabilities", FinanceAccountSystemTypes.Liability),
            ("EQT", "Equity", FinanceAccountSystemTypes.Equity),
            ("REV", "Revenue", FinanceAccountSystemTypes.Revenue),
            ("EXP", "Expenses", FinanceAccountSystemTypes.Expense)
        };
        var types = new Dictionary<string, FinanceAccountType>(
            StringComparer.Ordinal);
        foreach (var seed in typeSeeds)
        {
            var type = await db.FinanceAccountTypes.SingleOrDefaultAsync(
                x => x.SystemType == seed.Item3);
            if (type is null)
            {
                type = new FinanceAccountType
                {
                    Code = seed.Item1,
                    SystemType = seed.Item3,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.FinanceAccountTypes.Add(type);
            }
            type.Name = seed.Item2;
            type.NormalBalance =
                FinanceAccountSystemTypes.NormalBalance(seed.Item3);
            type.IsSystem = true;
            type.IsActive = true;
            type.UpdatedAt = now;
            type.UpdatedBy = administrator.Id;
            types[seed.Item3] = type;
        }
        await db.SaveChangesAsync();

        var subtypeSeeds = new[]
        {
            ("AST-HDR", "Asset Header", FinanceAccountSystemTypes.Asset, "ASSET_HEADER"),
            ("CASH", "Cash and Bank", FinanceAccountSystemTypes.Asset, "CASH"),
            ("LIA-HDR", "Liability Header", FinanceAccountSystemTypes.Liability, "LIABILITY_HEADER"),
            ("AP", "Accounts Payable", FinanceAccountSystemTypes.Liability, "ACCOUNTS_PAYABLE"),
            ("EQT-HDR", "Equity Header", FinanceAccountSystemTypes.Equity, "EQUITY_HEADER"),
            ("RETAINED", "Retained Earnings", FinanceAccountSystemTypes.Equity, "RETAINED_EARNINGS"),
            ("REV-HDR", "Revenue Header", FinanceAccountSystemTypes.Revenue, "REVENUE_HEADER"),
            ("SALES", "Sales Revenue", FinanceAccountSystemTypes.Revenue, "SALES_REVENUE"),
            ("EXP-HDR", "Expense Header", FinanceAccountSystemTypes.Expense, "EXPENSE_HEADER"),
            ("COGS", "Cost of Goods Sold", FinanceAccountSystemTypes.Expense, "COST_OF_GOODS_SOLD")
        };
        var subtypes = new Dictionary<string, FinanceAccountSubtype>(
            StringComparer.Ordinal);
        foreach (var seed in subtypeSeeds)
        {
            var subtype = await db.FinanceAccountSubtypes
                .SingleOrDefaultAsync(
                    x => x.SystemBehaviorKey == seed.Item4);
            if (subtype is null)
            {
                subtype = new FinanceAccountSubtype
                {
                    Code = seed.Item1,
                    SystemBehaviorKey = seed.Item4,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.FinanceAccountSubtypes.Add(subtype);
            }
            subtype.Name = seed.Item2;
            subtype.AccountTypeId = types[seed.Item3].Id;
            subtype.IsSystem = true;
            subtype.IsActive = true;
            subtype.UpdatedAt = now;
            subtype.UpdatedBy = administrator.Id;
            subtypes[seed.Item4] = subtype;
        }
        await db.SaveChangesAsync();

        var accountSeeds = new[]
        {
            new FinanceAccountSeed("1000", "Assets", "ASSET_HEADER", null, false, false, null),
            new FinanceAccountSeed("1100", "Cash and Bank", "CASH", "1000", true, false, "CASH"),
            new FinanceAccountSeed("2000", "Liabilities", "LIABILITY_HEADER", null, false, false, null),
            new FinanceAccountSeed("2100", "Accounts Payable", "ACCOUNTS_PAYABLE", "2000", true, true, "AP"),
            new FinanceAccountSeed("3000", "Equity", "EQUITY_HEADER", null, false, false, null),
            new FinanceAccountSeed("3100", "Retained Earnings", "RETAINED_EARNINGS", "3000", true, true, "RETAINED_EARNINGS"),
            new FinanceAccountSeed("4000", "Revenue", "REVENUE_HEADER", null, false, false, null),
            new FinanceAccountSeed("4100", "Sales Revenue", "SALES_REVENUE", "4000", true, false, "SALES_REVENUE"),
            new FinanceAccountSeed("5000", "Expenses", "EXPENSE_HEADER", null, false, false, null),
            new FinanceAccountSeed("5100", "Cost of Goods Sold", "COST_OF_GOODS_SOLD", "5000", true, false, "COGS")
        };
        var accounts = new Dictionary<string, FinanceAccount>(
            StringComparer.Ordinal);
        for (var index = 0; index < accountSeeds.Length; index++)
        {
            var seed = accountSeeds[index];
            var account = await db.FinanceAccounts.SingleOrDefaultAsync(
                x => x.AccountNumber == seed.AccountNumber);
            if (account is null)
            {
                account = new FinanceAccount
                {
                    Code = $"ACC{index + 1:00000}",
                    AccountNumber = seed.AccountNumber,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.FinanceAccounts.Add(account);
            }
            var subtype = subtypes[seed.BehaviorKey];
            var type = types.Values.Single(x =>
                x.Id == subtype.AccountTypeId);
            account.Code = $"ACC{index + 1:00000}";
            account.ReferenceCode = $"LEGACY-{seed.AccountNumber}";
            account.Name = seed.Name;
            account.ParentAccountId =
                seed.ParentAccountNumber is null
                    ? null
                    : accounts[seed.ParentAccountNumber].Id;
            account.AccountTypeId = type.Id;
            account.AccountSubtypeId = subtype.Id;
            account.NormalBalance = type.NormalBalance;
            account.IsPostable = seed.IsPostable;
            account.IsControlAccount = seed.IsControlAccount;
            account.AllowManualJournal =
                seed.IsPostable && !seed.IsControlAccount;
            account.RequiresReconciliation = seed.IsControlAccount;
            account.CurrencyId = seed.IsPostable
                ? currencies.Single(x => x.CurrencyCode == "IDR").Id
                : null;
            account.SystemAccountKey = seed.SystemAccountKey;
            account.Status = FinanceAccountStatuses.Active;
            account.InternalNote =
                "Chart of Accounts demo yang telah melalui approval.";
            account.IsDeleted = false;
            account.UpdatedAt = now;
            account.UpdatedBy = administrator.Id;
            accounts[seed.AccountNumber] = account;
        }
        await db.SaveChangesAsync();

        foreach (var account in accounts.Values)
        {
            var payload = new FinanceAccountDraftData(
                account.ReferenceCode,
                account.AccountNumber,
                account.Name,
                account.ParentAccountId,
                account.AccountTypeId,
                account.AccountSubtypeId,
                account.IsPostable,
                account.IsControlAccount,
                account.AllowManualJournal,
                account.RequiresReconciliation,
                account.CurrencyId,
                account.SystemAccountKey,
                account.Status,
                account.InternalNote);
            for (var revisionNo = 1; revisionNo <= 3; revisionNo++)
            {
                if (await db.FinanceAccountChangeRequests.AnyAsync(
                        x => x.FinanceAccountId == account.Id &&
                             x.RevisionNo == revisionNo))
                {
                    continue;
                }
                db.FinanceAccountChangeRequests.Add(
                    new FinanceAccountChangeRequest
                    {
                        FinanceAccountId = account.Id,
                        RevisionNo = revisionNo,
                        ChangeType = revisionNo == 1
                            ? FinanceAccountChangeTypes.Create
                            : FinanceAccountChangeTypes.Update,
                        Status = FinanceAccountApprovalStatuses.Approved,
                        ProposedDataJson =
                            FinanceAccountService.Serialize(payload),
                        CreatedAt = now.AddMinutes(-revisionNo),
                        CreatedBy = administrator.Id,
                        UpdatedAt = now,
                        UpdatedBy = administrator.Id,
                        SubmittedAt = now.AddMinutes(-revisionNo),
                        SubmittedBy = administrator.Id,
                        DecidedAt = now.AddMinutes(-revisionNo + 1),
                        DecidedBy = administrator.Id,
                        DecisionNote =
                            "Approved during deterministic demo bootstrap."
                    });
            }
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedTaxCodesAsync(
        ApplicationDbContext db,
        ApplicationUser administrator)
    {
        var accounts = await db.FinanceAccounts
            .Where(x => !x.IsDeleted &&
                x.Status == FinanceAccountStatuses.Active &&
                x.IsPostable)
            .OrderBy(x => x.AccountNumber)
            .ToListAsync();
        if (accounts.Count < 5)
            throw new InvalidOperationException(
                "Chart of Accounts demo belum cukup untuk Tax Code mapping.");
        var input = accounts.Single(x => x.AccountNumber == "5100");
        var output = accounts.Single(x => x.AccountNumber == "2100");
        var payable = accounts.Single(x => x.AccountNumber == "2100");
        var receivable = accounts.Single(x => x.AccountNumber == "1100");
        var seeds = new[]
        {
            ("PPN11", "PPN 11%", TaxTypes.Ppn, TaxAppliesTo.Both, false, true, 11m),
            ("PPN12", "PPN 12%", TaxTypes.Ppn, TaxAppliesTo.Both, false, true, 12m),
            ("PPNBM", "PPnBM", TaxTypes.PpnBm, TaxAppliesTo.Sales, false, false, 20m),
            ("PPH21", "PPh 21", TaxTypes.Pph, TaxAppliesTo.Purchase, true, false, 5m),
            ("PPH22", "PPh 22", TaxTypes.Pph, TaxAppliesTo.Both, true, false, 1.5m),
            ("PPH23", "PPh 23", TaxTypes.Pph, TaxAppliesTo.Both, true, false, 2m),
            ("PPH42", "PPh 4(2)", TaxTypes.Pph, TaxAppliesTo.Both, true, false, 10m),
            ("PPH26", "PPh 26", TaxTypes.Pph, TaxAppliesTo.Purchase, true, false, 20m),
            ("VAT0", "PPN 0%", TaxTypes.Ppn, TaxAppliesTo.Both, false, true, 0m),
            ("TAXOTH", "Pajak Lainnya", TaxTypes.Other, TaxAppliesTo.Both, false, false, 1m)
        };
        var now = DateTime.UtcNow;
        for (var index = 0; index < seeds.Length; index++)
        {
            var seed = seeds[index];
            var code = $"TAX{index + 1:0000}";
            var taxCode = await db.TaxCodes.SingleOrDefaultAsync(x => x.Code == code);
            if (taxCode is null)
            {
                taxCode = new TaxCode
                {
                    Code = code,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.TaxCodes.Add(taxCode);
            }
            taxCode.ReferenceCode = $"LEGACY-{seed.Item1}";
            taxCode.GovernmentCode = seed.Item1;
            taxCode.Name = seed.Item2;
            taxCode.TaxType = seed.Item3;
            taxCode.AppliesTo = seed.Item4;
            taxCode.CalculationMethod = TaxCalculationMethods.Percentage;
            taxCode.RoundingLevel = index % 3 == 0
                ? TaxRoundingLevels.Document
                : TaxRoundingLevels.Line;
            taxCode.CalculationSequence = index + 1;
            taxCode.IsWithholding = seed.Item5;
            taxCode.IsRecoverable = seed.Item6;
            taxCode.InputTaxAccountId =
                seed.Item4 != TaxAppliesTo.Sales && seed.Item6 ? input.Id : null;
            taxCode.OutputTaxAccountId =
                seed.Item4 != TaxAppliesTo.Purchase && !seed.Item5 ? output.Id : null;
            taxCode.PayableAccountId = seed.Item5 ? payable.Id : null;
            taxCode.ReceivableAccountId =
                seed.Item5 && seed.Item4 != TaxAppliesTo.Purchase ? receivable.Id : null;
            taxCode.IsActive = true;
            taxCode.InternalNote = "Seed pajak Indonesia untuk demo.";
            taxCode.IsDeleted = false;
            taxCode.UpdatedAt = now;
            taxCode.UpdatedBy = administrator.Id;
            await db.SaveChangesAsync();

            var versionSeeds = new[]
            {
                (1, seed.Item7, new DateOnly(2023, 1, 1),
                    new DateOnly(2023, 12, 31), TaxRateStatuses.Superseded),
                (2, seed.Item7, new DateOnly(2024, 1, 1),
                    new DateOnly(2024, 12, 31), TaxRateStatuses.Superseded),
                (3, seed.Item7, new DateOnly(2025, 1, 1),
                    new DateOnly(9999, 12, 31), TaxRateStatuses.Published)
            };
            foreach (var versionSeed in versionSeeds)
            {
                var rate = await db.TaxRateVersions.SingleOrDefaultAsync(x =>
                    x.TaxCodeId == taxCode.Id &&
                    x.VersionNo == versionSeed.Item1);
                if (rate is null)
                {
                    rate = new TaxRateVersion
                    {
                        TaxCodeId = taxCode.Id,
                        VersionNo = versionSeed.Item1,
                        CreatedAt = now.AddYears(-4 + versionSeed.Item1),
                        CreatedBy = administrator.Id
                    };
                    db.TaxRateVersions.Add(rate);
                }
                rate.RatePercentage = versionSeed.Item2;
                rate.FixedAmount = null;
                rate.ValidFrom = versionSeed.Item3;
                rate.ValidTo = versionSeed.Item4;
                rate.Status = versionSeed.Item5;
                rate.SubmittedAt = rate.CreatedAt.AddMinutes(1);
                rate.SubmittedBy = administrator.Id;
                rate.PublishedAt = rate.CreatedAt.AddMinutes(2);
                rate.PublishedBy = administrator.Id;
                rate.UpdatedAt = now;
                rate.UpdatedBy = administrator.Id;
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedFiscalCalendarAsync(
        ApplicationDbContext db,
        IReadOnlyList<ApplicationUser> users,
        ApplicationUser administrator)
    {
        if (await db.FiscalYears.AnyAsync(x =>
                x.Code.StartsWith("FY") && !x.IsDeleted))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var fiscalYears = new List<FiscalYear>();
        for (var yearIndex = 0; yearIndex < 10; yearIndex++)
        {
            // Keep an active working year and a separate future Draft year in
            // a newly created demo. Existing calendars are preserved above.
            var calendarYear = now.Year - 8 + yearIndex;
            var fiscalYear = new FiscalYear
            {
                Code = $"FY{yearIndex + 1:0000}",
                ReferenceCode = $"FISCAL-{calendarYear}",
                Name = $"Fiscal Year {calendarYear}",
                CalendarType = FiscalCalendarTypes.Monthly,
                StartDate = new DateOnly(calendarYear, 1, 1),
                EndDate = new DateOnly(calendarYear, 12, 31),
                Status = yearIndex < 8
                    ? FiscalYearStatuses.Closed
                    : yearIndex == 8
                        ? FiscalYearStatuses.Open
                        : FiscalYearStatuses.Draft,
                ClosedAt = yearIndex < 8
                    ? new DateTime(calendarYear, 12, 31, 18, 0, 0, DateTimeKind.Utc)
                    : null,
                ClosedBy = yearIndex < 8 ? administrator.Id : null,
                CreatedAt = now.AddDays(-(3650 - yearIndex)),
                CreatedBy = administrator.Id,
                UpdatedAt = now,
                UpdatedBy = administrator.Id
            };
            db.FiscalYears.Add(fiscalYear);
            fiscalYears.Add(fiscalYear);

            for (var month = 1; month <= 12; month++)
            {
                var start = new DateOnly(calendarYear, month, 1);
                var end = start.AddMonths(1).AddDays(-1);
                var periodStatus = fiscalYear.Status == FiscalYearStatuses.Closed
                    ? FiscalPeriodStatuses.HardClosed
                    : fiscalYear.Status == FiscalYearStatuses.Open && month <= 3
                        ? FiscalPeriodStatuses.HardClosed
                        : fiscalYear.Status == FiscalYearStatuses.Open && month == 4
                            ? FiscalPeriodStatuses.SoftClosed
                            : FiscalPeriodStatuses.Open;
                var period = new FiscalPeriod
                {
                    FiscalYearId = fiscalYear.Id,
                    PeriodNo = month,
                    Name = $"{calendarYear} Period {month:00}",
                    StartDate = start,
                    EndDate = end,
                    Status = periodStatus,
                    SoftClosedAt = periodStatus != FiscalPeriodStatuses.Open
                        ? end.ToDateTime(new TimeOnly(17, 0), DateTimeKind.Utc)
                        : null,
                    SoftClosedBy = periodStatus != FiscalPeriodStatuses.Open
                        ? administrator.Id
                        : null,
                    HardClosedAt = periodStatus == FiscalPeriodStatuses.HardClosed
                        ? end.ToDateTime(new TimeOnly(18, 0), DateTimeKind.Utc)
                        : null,
                    HardClosedBy = periodStatus == FiscalPeriodStatuses.HardClosed
                        ? administrator.Id
                        : null,
                    CloseNote = periodStatus == FiscalPeriodStatuses.Open
                        ? null
                        : "Demo fiscal period closing.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.FiscalPeriods.Add(period);

                foreach (var module in FiscalModules.All)
                {
                    var lockStatus = periodStatus;
                    if (fiscalYear.Status == FiscalYearStatuses.Open &&
                        month == 4 &&
                        module != FiscalModules.Finance)
                    {
                        lockStatus = FiscalPeriodStatuses.Open;
                    }
                    db.FiscalPeriodModuleLocks.Add(new FiscalPeriodModuleLock
                    {
                        FiscalPeriodId = period.Id,
                        Module = module,
                        Status = lockStatus,
                        ClosedAt = lockStatus == FiscalPeriodStatuses.Open
                            ? null
                            : end.ToDateTime(new TimeOnly(18, 0), DateTimeKind.Utc),
                        ClosedBy = lockStatus == FiscalPeriodStatuses.Open
                            ? null
                            : administrator.Id,
                        Reason = lockStatus == FiscalPeriodStatuses.Open
                            ? null
                            : "Demo module lock closing.",
                        UpdatedAt = now,
                        UpdatedBy = administrator.Id
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        var periods = await db.FiscalPeriods
            .Where(x => fiscalYears.Select(y => y.Id).Contains(x.FiscalYearId))
            .OrderBy(x => x.StartDate)
            .ToListAsync();
        var locks = await db.FiscalPeriodModuleLocks
            .Where(x => periods.Select(period => period.Id)
                .Contains(x.FiscalPeriodId))
            .ToListAsync();

        var detailNo = 0;
        foreach (var fiscalYear in fiscalYears)
        {
            var yearPeriods = periods
                .Where(x => x.FiscalYearId == fiscalYear.Id)
                .OrderBy(x => x.PeriodNo)
                .Take(3)
                .ToList();
            foreach (var period in yearPeriods)
            {
                var financeLock = locks.Single(x =>
                    x.FiscalPeriodId == period.Id &&
                    x.Module == FiscalModules.Finance);
                db.FiscalPeriodReopenRequests.Add(
                    new FiscalPeriodReopenRequest
                    {
                        FiscalPeriodModuleLockId = financeLock.Id,
                        FromStatus = FiscalPeriodStatuses.HardClosed,
                        TargetStatus = FiscalPeriodStatuses.Open,
                        Reason = "Demo approved reopen for audit history.",
                        Status = FiscalReopenStatuses.Approved,
                        RequestedAt = now.AddDays(-30 - detailNo),
                        RequestedBy = users[detailNo % users.Count].Id,
                        DecidedAt = now.AddDays(-29 - detailNo),
                        DecidedBy = administrator.Id,
                        DecisionNote =
                            "Approved during deterministic demo bootstrap."
                    });
                db.FiscalPostingExceptions.Add(
                    new FiscalPostingException
                    {
                        FiscalPeriodId = period.Id,
                        Module = FiscalModules.Finance,
                        PostingDate = period.EndDate,
                        Reason = "Demo SoftClosed override dengan alasan bisnis.",
                        Resource = PermissionResources.FiscalPeriod,
                        EntityId = period.Id,
                        CreatedAt = now.AddDays(-20 - detailNo),
                        CreatedBy = users[detailNo % users.Count].Id
                    });

                var task = new WorkTask
                {
                    Number = $"TSKFY{++detailNo:0000}",
                    Title = $"Closing checklist {fiscalYear.Code} P{period.PeriodNo:00}",
                    Description =
                        "Task demo closing fiscal untuk reminder, assignee, checklist, komentar, dan bell notification.",
                    SourceType = TaskSourceTypes.System,
                    Resource = PermissionResources.FiscalPeriod,
                    EntityId = period.Id,
                    Priority = TaskPriorities.High,
                    Status = TaskStatuses.Done,
                    StartAt = now.AddDays(-10),
                    DueAt = now.AddDays(-7),
                    CompletedAt = now.AddDays(-6),
                    CompletedBy = users[0].Id,
                    CreatedBy = administrator.Id
                };
                db.WorkTasks.Add(task);
                db.FiscalClosingChecklistItems.Add(
                    new FiscalClosingChecklistItem
                    {
                        FiscalPeriodId = period.Id,
                        Module = FiscalModules.Finance,
                        ChecklistKey = FiscalClosingChecklistKeys.Journal,
                        Title = "Journal closing reviewed",
                        Status = FiscalClosingChecklistStatuses.Cleared,
                        IssueCount = 0,
                        Details = "Demo closing checklist sudah clear.",
                        TaskId = task.Id,
                        DueAt = task.DueAt,
                        CreatedAt = now.AddDays(-10),
                        CreatedBy = administrator.Id,
                        ResolvedAt = now.AddDays(-6),
                        ResolvedBy = users[0].Id
                    });
                for (var child = 0; child < 3; child++)
                {
                    var assignee = users[(detailNo + child) % users.Count];
                    db.TaskAssignees.Add(new TaskAssignee
                    {
                        TaskId = task.Id,
                        UserId = assignee.Id,
                        AssignedBy = administrator.Id,
                        ReadAt = now.AddDays(-9),
                        StartedAt = now.AddDays(-8)
                    });
                    db.TaskChecklists.Add(new TaskChecklist
                    {
                        TaskId = task.Id,
                        SortOrder = child + 1,
                        Title = $"Fiscal checklist step {child + 1}",
                        IsRequired = true,
                        AssignedUserId = assignee.Id,
                        DueAt = task.DueAt,
                        CompletedAt = task.CompletedAt,
                        CompletedBy = assignee.Id
                    });
                    db.TaskComments.Add(new TaskComment
                    {
                        TaskId = task.Id,
                        CreatedBy = assignee.Id,
                        Body = $"Catatan closing fiscal {child + 1}",
                        CreatedAt = now.AddDays(-8).AddMinutes(child)
                    });
                    db.Notifications.Add(new Notification
                    {
                        RecipientUserId = assignee.Id,
                        EventCode = "FISCAL_CLOSING_TASK",
                        Title = "Fiscal closing task selesai",
                        Message = $"{task.Number} - {task.Title}",
                        Severity = NotificationSeverities.Success,
                        Resource = PermissionResources.FiscalPeriod,
                        EntityId = period.Id,
                        TaskId = task.Id,
                        DeepLink = $"/Tasks/Overview?id={task.Id}",
                        DeduplicationKey =
                            $"demo-fiscal-closing:{task.Id}:{assignee.Id}"
                    });
                }
            }
        }

        var fiscalSequence = await db.CodeSequences.SingleOrDefaultAsync(
            x => x.EntityType == PermissionResources.FiscalPeriod);
        if (fiscalSequence is not null && fiscalSequence.NextNumber < 11)
        {
            fiscalSequence.NextNumber = 11;
            fiscalSequence.UpdatedAt = DateTime.UtcNow;
            fiscalSequence.Version++;
        }
        await db.SaveChangesAsync();
    }

    private static IReadOnlyList<PaymentTermLineSeed>
        PaymentTermLineSeeds(int index)
    {
        var firstDays = (index % 3) * 15;
        return
        [
            new(
                1,
                34m,
                PaymentTermDueBases.InvoiceDate,
                firstDays,
                null,
                "Tahap 1"),
            new(
                2,
                33m,
                PaymentTermDueBases.EndOfMonth,
                index % 2 == 0 ? 0 : 10,
                null,
                "Tahap 2"),
            new(
                3,
                33m,
                PaymentTermDueBases.NextMonthDay,
                0,
                index % 2 == 0 ? 15 : 25,
                "Tahap 3")
        ];
    }

    private static async Task<ProductCatalogSeed> SeedProductCatalogAsync(
        ApplicationDbContext db)
    {
        var categoryNames = new[]
        {
            "Computer", "Display", "Peripheral", "Networking", "Printing",
            "Consumable", "Cable", "Software", "Professional Service", "Maintenance"
        };
        var brandNames = new[]
        {
            "Nusantara Tech", "Vision Pro", "InputWorks", "NetLink", "PrintMaster",
            "OfficeSupply", "CablePro", "SoftWorks", "IKS Services", "CarePlus"
        };
        var typeNames = new[]
        {
            "Finished Goods", "Merchandise", "Peripheral", "Network Equipment", "Office Equipment",
            "Consumable", "Accessory", "License", "Service", "Service Contract"
        };
        var uomCategoryNames = new[]
        {
            "Quantity", "Weight", "Length", "Volume", "Area",
            "Time", "Packaging", "Digital", "Service", "Custom"
        };

        for (var index = 0; index < 10; index++)
        {
            var categoryCode = $"PC{index + 1:0000}";
            if (!await db.ProductCategories.AnyAsync(x => x.Code == categoryCode))
            {
                db.ProductCategories.Add(new ProductCategory
                {
                    Code = categoryCode,
                    Name = categoryNames[index],
                    Description = $"Kategori demo {categoryNames[index]}"
                });
            }

            var brandCode = $"PB{index + 1:0000}";
            if (!await db.ProductBrands.AnyAsync(x => x.Code == brandCode))
            {
                db.ProductBrands.Add(new ProductBrand
                {
                    Code = brandCode,
                    Name = brandNames[index],
                    Description = $"Brand demo {brandNames[index]}"
                });
            }

            var typeCode = $"PT{index + 1:0000}";
            if (!await db.ProductTypes.AnyAsync(x => x.Code == typeCode))
            {
                var service = index >= 8;
                db.ProductTypes.Add(new ProductTypeMaster
                {
                    Code = typeCode,
                    Name = typeNames[index],
                    AllowedItemKind = service ? "Service" : "Stock",
                    DefaultInventoryItem = !service,
                    DefaultPurchasable = index != 8
                });
            }

            var uomCategoryCode = $"UC{index + 1:0000}";
            if (!await db.UomCategories.AnyAsync(x => x.Code == uomCategoryCode))
            {
                db.UomCategories.Add(new UomCategory
                {
                    Code = uomCategoryCode,
                    Name = uomCategoryNames[index]
                });
            }
        }
        await db.SaveChangesAsync();

        var categories = await db.ProductCategories
            .Where(x => x.Code.StartsWith("PC"))
            .OrderBy(x => x.Code).Take(10).ToListAsync();
        var brands = await db.ProductBrands
            .Where(x => x.Code.StartsWith("PB"))
            .OrderBy(x => x.Code).Take(10).ToListAsync();
        var types = await db.ProductTypes
            .Where(x => x.Code.StartsWith("PT"))
            .OrderBy(x => x.Code).Take(10).ToListAsync();
        var uomCategories = await db.UomCategories
            .Where(x => x.Code.StartsWith("UC"))
            .OrderBy(x => x.Code).Take(10).ToListAsync();

        var unitDefinitions = new[]
        {
            ("PCS", "Piece", "pcs", 0, 0, false, 1m),
            ("BOX", "Box", "box", 6, 0, false, (decimal?)null),
            ("PALLET", "Pallet", "plt", 6, 0, false, (decimal?)null),
            ("KG", "Kilogram", "kg", 1, 3, true, 1m),
            ("GRAM", "Gram", "g", 1, 3, true, 0.001m),
            ("METER", "Meter", "m", 2, 3, true, 1m),
            ("LITER", "Liter", "L", 3, 3, true, 1m),
            ("HOUR", "Hour", "hour", 5, 2, true, 1m),
            ("DAY", "Day", "day", 5, 2, true, 24m),
            ("MONTH", "Month", "month", 8, 2, true, 1m)
        };
        foreach (var definition in unitDefinitions)
        {
            if (!await db.UnitsOfMeasure.AnyAsync(x => x.Code == definition.Item1))
            {
                db.UnitsOfMeasure.Add(new UnitOfMeasure
                {
                    UomCategoryId = uomCategories[definition.Item4].Id,
                    Code = definition.Item1,
                    Name = definition.Item2,
                    Symbol = definition.Item3,
                    DecimalPrecision = definition.Item5,
                    AllowFraction = definition.Item6,
                    IsReferenceUom = definition.Item7 == 1m,
                    FactorToReference = definition.Item7
                });
            }
        }
        await db.SaveChangesAsync();
        var units = await db.UnitsOfMeasure
            .Where(x => unitDefinitions.Select(d => d.Item1).Contains(x.Code))
            .OrderBy(x => x.Code).ToListAsync();
        return new ProductCatalogSeed(categories, brands, types, units);
    }

    private static async Task<IReadOnlyList<Product>> SeedProductsAsync(
        ApplicationDbContext db,
        ProductCatalogSeed catalog)
    {
        var definitions = new[]
        {
            ("Laptop Business 14", "Stock", "PCS", "Serial", 14500000m),
            ("Monitor 24 Inch", "Stock", "PCS", "Serial", 2850000m),
            ("Keyboard Wireless", "Stock", "PCS", "None", 650000m),
            ("Mouse Ergonomic", "Stock", "PCS", "None", 425000m),
            ("Docking Station", "Stock", "PCS", "Serial", 1750000m),
            ("Printer Laser", "Stock", "PCS", "Serial", 4200000m),
            ("Toner Black", "Stock", "PCS", "Lot", 950000m),
            ("Kabel HDMI 2M", "Stock", "PCS", "None", 125000m),
            ("Jasa Instalasi", "Service", "HOUR", "None", 350000m),
            ("Paket Maintenance", "Service", "MONTH", "None", 2500000m)
        };
        var demoCodes = Enumerable.Range(1, definitions.Length)
            .Select(x => $"PR{x:0000}")
            .ToArray();

        for (var index = 0; index < definitions.Length; index++)
        {
            var code = $"PR{index + 1:0000}";
            var product = await db.Products.SingleOrDefaultAsync(x => x.Code == code);
            if (product is null)
            {
                product = new Product
                {
                    Code = code,
                    Name = definitions[index].Item1,
                    CategoryId = catalog.Categories[index].Id,
                    BrandId = catalog.Brands[index].Id,
                    ProductTypeMasterId = catalog.Types[index].Id,
                    ProductType = definitions[index].Item2,
                    DefaultUom = definitions[index].Item3,
                    TrackingType = definitions[index].Item4,
                    ValuationMethod = definitions[index].Item2 == "Stock" ? "FIFO" : "None",
                    PickingStrategy = definitions[index].Item4 == "Lot" ? "FEFO" : "FIFO",
                    UnitPrice = definitions[index].Item5,
                    IsInventoryItem = definitions[index].Item2 == "Stock",
                    IsSellable = true,
                    IsPurchasable = definitions[index].Item2 != "Service",
                    Description = $"Demo product {definitions[index].Item1}"
                };
                db.Products.Add(product);
            }
            else
            {
                product.CategoryId ??= catalog.Categories[index].Id;
                product.BrandId ??= catalog.Brands[index].Id;
                product.ProductTypeMasterId ??= catalog.Types[index].Id;
                product.IsInventoryItem = definitions[index].Item2 == "Stock";
            }
        }

        await db.SaveChangesAsync();
        return await db.Products.Where(x => demoCodes.Contains(x.Code))
            .OrderBy(x => x.Code).ToListAsync();
    }

    private static async Task SeedServiceAsync(
        ApplicationDbContext db,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<Product> products,
        IReadOnlyList<ApplicationUser> users,
        ApplicationUser administrator)
    {
        var customers = partners
            .Where(x => x.IsActive &&
                        x.PartnerType is "Customer" or "Both")
            .ToArray();
        var activeProducts = products.Where(x => x.IsActive).ToArray();
        var serviceProducts = activeProducts
            .Where(x => x.ProductType == "Service")
            .ToArray();
        if (branches.Count == 0 || customers.Length == 0 ||
            activeProducts.Length == 0 || serviceProducts.Length == 0 ||
            users.Count < 2)
        {
            throw new InvalidOperationException(
                "Master data demo tidak cukup untuk membuat dataset Service.");
        }

        var subjects = new[]
        {
            "Laptop tidak dapat menyala",
            "Monitor berkedip saat digunakan",
            "Keyboard sering kehilangan koneksi",
            "Mouse tidak terdeteksi",
            "Docking station gagal mengisi daya",
            "Printer menghasilkan garis hitam",
            "Toner tidak terbaca perangkat",
            "Koneksi HDMI sering terputus",
            "Permintaan instalasi perangkat baru",
            "Permintaan preventive maintenance"
        };
        var priorities = new[]
        {
            ServiceCasePriorities.Medium,
            ServiceCasePriorities.High,
            ServiceCasePriorities.Low,
            ServiceCasePriorities.Urgent
        };
        var origins = new[]
        {
            ServiceCaseOrigins.Phone,
            ServiceCaseOrigins.Email,
            ServiceCaseOrigins.Web,
            ServiceCaseOrigins.WhatsApp,
            ServiceCaseOrigins.WalkIn
        };
        var workTypes = new[]
        {
            WorkOrderTypes.Repair,
            WorkOrderTypes.Inspection,
            WorkOrderTypes.Installation,
            WorkOrderTypes.PreventiveMaintenance,
            WorkOrderTypes.CorrectiveMaintenance
        };
        var random = new Random(20260829);
        var seedDate = new DateTime(2026, 8, 29, 1, 0, 0, DateTimeKind.Utc);

        for (var caseIndex = 0; caseIndex < subjects.Length; caseIndex++)
        {
            var caseSequence = caseIndex + 1;
            var caseNumber = $"DEMO-CASE-{caseSequence:000}";
            var customer = customers[caseIndex % customers.Length];
            var owner = users[caseIndex % users.Count];
            var reportedAt = seedDate.AddDays(-caseIndex);
            var serviceCase = await db.ServiceCases.SingleOrDefaultAsync(x =>
                x.Number == caseNumber);
            if (serviceCase is null)
            {
                serviceCase = new ServiceCase
                {
                    BusinessPartnerId = customer.Id,
                    BranchId = branches[caseIndex % branches.Count].Id,
                    OwnerUserId = owner.Id,
                    Number = caseNumber,
                    Subject = subjects[caseIndex],
                    Description =
                        $"Case demo untuk {customer.Name}: {subjects[caseIndex].ToLowerInvariant()}.",
                    Status = caseIndex % 4 == 3
                        ? ServiceCaseStatuses.OnHold
                        : caseIndex % 3 == 0
                            ? ServiceCaseStatuses.New
                            : ServiceCaseStatuses.InProgress,
                    Priority = priorities[caseIndex % priorities.Length],
                    Origin = origins[caseIndex % origins.Length],
                    ContactName = $"PIC {customer.Name}",
                    ContactEmail = $"service{caseSequence:00}@example.co.id",
                    ContactPhone = $"+628130100{caseSequence:000}",
                    ReportedAt = reportedAt,
                    TargetResolutionAt = reportedAt.AddDays(
                        priorities[caseIndex % priorities.Length] ==
                        ServiceCasePriorities.Urgent ? 1 : 3),
                    CreatedAt = reportedAt,
                    CreatedBy = administrator.Id,
                    UpdatedAt = reportedAt,
                    UpdatedBy = administrator.Id
                };
                db.ServiceCases.Add(serviceCase);
                await db.SaveChangesAsync();
            }
            else if (serviceCase.IsDeleted)
            {
                serviceCase.IsDeleted = false;
                serviceCase.UpdatedAt = DateTime.UtcNow;
                serviceCase.UpdatedBy = administrator.Id;
                await db.SaveChangesAsync();
            }

            var workOrderCount = random.Next(1, 4);
            for (var workOrderIndex = 0;
                 workOrderIndex < workOrderCount;
                 workOrderIndex++)
            {
                var workOrderSequence = workOrderIndex + 1;
                var assignmentCount = random.Next(1, 3);
                var lineItemCount = random.Next(1, 5);
                var workOrderNumber =
                    $"DEMO-WO-{caseSequence:000}-{workOrderSequence:00}";
                var branch = branches[caseIndex % branches.Count];
                var workOrderOwner = users[
                    (caseIndex + workOrderIndex + 1) % users.Count];
                var scheduledStart = reportedAt
                    .AddDays(1)
                    .AddHours(workOrderIndex * 4);
                var scheduledEnd = scheduledStart.AddHours(3);
                var workOrder = await db.WorkOrders.SingleOrDefaultAsync(x =>
                    x.Number == workOrderNumber);
                if (workOrder is null)
                {
                    workOrder = new WorkOrder
                    {
                        ServiceCaseId = serviceCase.Id,
                        BranchId = branch.Id,
                        OwnerUserId = workOrderOwner.Id,
                        Number = workOrderNumber,
                        Subject = $"{subjects[caseIndex]} · pekerjaan {workOrderSequence}",
                        Description =
                            $"Diagnosis dan penanganan tahap {workOrderSequence} untuk {caseNumber}.",
                        WorkType = workTypes[
                            (caseIndex + workOrderIndex) % workTypes.Length],
                        Status = WorkOrderStatuses.Draft,
                        Priority = priorities[caseIndex % priorities.Length],
                        ServiceAddress = customer.Address ??
                            $"Lokasi service {customer.Name}",
                        ScheduledStart = scheduledStart,
                        ScheduledEnd = scheduledEnd,
                        CreatedAt = reportedAt,
                        CreatedBy = administrator.Id,
                        UpdatedAt = reportedAt,
                        UpdatedBy = administrator.Id
                    };
                    db.WorkOrders.Add(workOrder);
                    await db.SaveChangesAsync();
                }
                else if (workOrder.IsDeleted)
                {
                    workOrder.IsDeleted = false;
                    workOrder.UpdatedAt = DateTime.UtcNow;
                    workOrder.UpdatedBy = administrator.Id;
                    await db.SaveChangesAsync();
                }

                var existingAssignments = await db.ServiceAssignments
                    .Where(x => x.WorkOrderId == workOrder.Id)
                    .ToListAsync();
                for (var assignmentIndex = 0;
                     assignmentIndex < assignmentCount;
                     assignmentIndex++)
                {
                    var sequenceNumber = assignmentIndex + 1;
                    var existingAssignment = existingAssignments
                        .SingleOrDefault(x =>
                            x.SequenceNumber == sequenceNumber);
                    if (existingAssignment is not null)
                    {
                        existingAssignment.IsDeleted = false;
                        continue;
                    }
                    var technician = users[
                        (caseIndex + workOrderIndex + assignmentIndex + 2) %
                        users.Count];
                    db.ServiceAssignments.Add(new ServiceAssignment
                    {
                        WorkOrderId = workOrder.Id,
                        TechnicianUserId = technician.Id,
                        SequenceNumber = sequenceNumber,
                        Role = sequenceNumber == 1
                            ? ServiceAssignmentRoles.LeadTechnician
                            : ServiceAssignmentRoles.Technician,
                        Status = ServiceAssignmentStatuses.Assigned,
                        Instructions = sequenceNumber == 1
                            ? "Pimpin diagnosis, pelaksanaan, pengujian, dan dokumentasi hasil."
                            : "Bantu pelaksanaan pekerjaan dan dokumentasikan temuan.",
                        ScheduledStart = scheduledStart,
                        ScheduledEnd = scheduledEnd,
                        CreatedAt = reportedAt,
                        CreatedBy = administrator.Id,
                        UpdatedAt = reportedAt,
                        UpdatedBy = administrator.Id
                    });
                }

                var existingLineItems = await db.WorkOrderLineItems
                    .Where(x => x.WorkOrderId == workOrder.Id)
                    .ToListAsync();
                for (var lineIndex = 0;
                     lineIndex < lineItemCount;
                     lineIndex++)
                {
                    var lineNumber = lineIndex + 1;
                    var existingLineItem = existingLineItems
                        .SingleOrDefault(x => x.LineNumber == lineNumber);
                    if (existingLineItem is not null)
                    {
                        existingLineItem.IsDeleted = false;
                        continue;
                    }

                    var materialProduct = activeProducts[
                        (caseIndex + workOrderIndex + lineIndex) %
                        activeProducts.Length];
                    var serviceProduct = serviceProducts[
                        (caseIndex + workOrderIndex + lineIndex) %
                        serviceProducts.Length];
                    var itemType = lineIndex switch
                    {
                        0 => WorkOrderLineItemTypes.Material,
                        1 => WorkOrderLineItemTypes.Labor,
                        2 => WorkOrderLineItemTypes.Service,
                        _ => WorkOrderLineItemTypes.Expense
                    };
                    var product = itemType switch
                    {
                        WorkOrderLineItemTypes.Material => materialProduct,
                        WorkOrderLineItemTypes.Service => serviceProduct,
                        _ => null
                    };
                    var quantity = itemType switch
                    {
                        WorkOrderLineItemTypes.Labor => 2m + workOrderIndex,
                        _ => 1m + (caseIndex % 2)
                    };
                    var unitCost = itemType switch
                    {
                        WorkOrderLineItemTypes.Labor => 175000m,
                        WorkOrderLineItemTypes.Expense => 125000m,
                        _ => product!.UnitPrice
                    };
                    var description = itemType switch
                    {
                        WorkOrderLineItemTypes.Material =>
                            $"Material pengganti: {product!.Name}",
                        WorkOrderLineItemTypes.Labor =>
                            "Tenaga kerja diagnosis dan perbaikan",
                        WorkOrderLineItemTypes.Service =>
                            $"Layanan tambahan: {product!.Name}",
                        _ => "Biaya transportasi dan operasional"
                    };
                    var uom = itemType switch
                    {
                        WorkOrderLineItemTypes.Labor => "HOUR",
                        WorkOrderLineItemTypes.Expense => "JOB",
                        _ => product!.DefaultUom
                    };
                    db.WorkOrderLineItems.Add(new WorkOrderLineItem
                    {
                        WorkOrderId = workOrder.Id,
                        ProductId = product?.Id,
                        LineNumber = lineNumber,
                        ItemType = itemType,
                        Status = WorkOrderLineItemStatuses.Planned,
                        Description = description,
                        Uom = uom,
                        PlannedQuantity = quantity,
                        UnitCost = unitCost,
                        PlannedCost = decimal.Round(
                            quantity * unitCost,
                            2,
                            MidpointRounding.AwayFromZero),
                        CreatedAt = reportedAt,
                        CreatedBy = administrator.Id,
                        UpdatedAt = reportedAt,
                        UpdatedBy = administrator.Id
                    });
                }
                await db.SaveChangesAsync();
            }
        }

        if (!await db.AuditLogs.AnyAsync(x =>
                x.Action == "SERVICE_DEMO_SEED"))
        {
            var caseIds = await db.ServiceCases
                .Where(x => x.Number.StartsWith("DEMO-CASE-"))
                .Select(x => x.Id)
                .ToListAsync();
            var workOrderIds = await db.WorkOrders
                .Where(x => caseIds.Contains(x.ServiceCaseId))
                .Select(x => x.Id)
                .ToListAsync();
            var assignmentTotal = await db.ServiceAssignments.CountAsync(x =>
                workOrderIds.Contains(x.WorkOrderId));
            var lineItemTotal = await db.WorkOrderLineItems.CountAsync(x =>
                workOrderIds.Contains(x.WorkOrderId));
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = administrator.Id,
                ActorName = administrator.FullName,
                Action = "SERVICE_DEMO_SEED",
                Resource = PermissionResources.Case,
                Summary =
                    $"Dataset Service demo dibuat: {caseIds.Count} Case, {workOrderIds.Count} Work Order, {assignmentTotal} Assignment, dan {lineItemTotal} Line Item."
            });
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedProductRelationsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Product> products,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<UnitOfMeasure> units)
    {
        var byCode = units.ToDictionary(x => x.Code);
        for (var productIndex = 0; productIndex < products.Count; productIndex++)
        {
            var product = products[productIndex];
            var baseUnit = byCode.GetValueOrDefault(product.DefaultUom) ?? byCode["PCS"];
            var relationUnits = new[] { baseUnit, byCode["BOX"], byCode["PALLET"] }
                .DistinctBy(x => x.Id)
                .ToArray();
            var productUoms = new List<ProductUom>();
            for (var sequence = 0; sequence < relationUnits.Length; sequence++)
            {
                var unit = relationUnits[sequence];
                var productUom = await db.ProductUoms.SingleOrDefaultAsync(x =>
                    x.ProductId == product.Id &&
                    x.UnitOfMeasureId == unit.Id &&
                    x.VersionNo == 1);
                if (productUom is null)
                {
                    productUom = new ProductUom
                    {
                        ProductId = product.Id,
                        UnitOfMeasureId = unit.Id,
                        ConversionFactorToBase = sequence switch { 0 => 1m, 1 => 10m, _ => 100m },
                        IsBaseUom = sequence == 0,
                        IsSalesUom = true,
                        IsPurchaseUom = true,
                        IsInventoryUom = true
                    };
                    db.ProductUoms.Add(productUom);
                }
                productUoms.Add(productUom);
            }
            await db.SaveChangesAsync();

            for (var sequence = 1; sequence <= 3; sequence++)
            {
                var value = $"899{productIndex + 1:000}{sequence:000000}";
                if (!await db.ProductIdentifiers.AnyAsync(x => x.Value == value))
                {
                    db.ProductIdentifiers.Add(new ProductIdentifier
                    {
                        ProductId = product.Id,
                        ProductUomId = productUoms[(sequence - 1) % productUoms.Count].Id,
                        IdentifierType = sequence == 1 ? "Barcode" : "SupplierBarcode",
                        Value = value,
                        IsPrimary = sequence == 1
                    });
                }

                var supplier = partners[(productIndex + sequence + 4) % partners.Count];
                if (!await db.ProductSuppliers.AnyAsync(x =>
                        x.ProductId == product.Id &&
                        x.BusinessPartnerId == supplier.Id))
                {
                    db.ProductSuppliers.Add(new ProductSupplier
                    {
                        ProductId = product.Id,
                        BusinessPartnerId = supplier.Id,
                        ProductUomId = productUoms[(sequence - 1) % productUoms.Count].Id,
                        SupplierProductCode = $"SUP-{product.Code}-{sequence}",
                        LeadTimeDays = 2 + sequence,
                        MinimumOrderQuantity = sequence * 5,
                        Priority = sequence,
                        IsPreferred = sequence == 1
                    });
                }
            }
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedPriceListsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Currency> currencies,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<Product> products,
        ApplicationUser administrator)
    {
        var currency = currencies.Single(x => x.CurrencyCode == "IDR");
        var salesProductUoms = await (
            from productUom in db.ProductUoms
            join product in db.Products
                on productUom.ProductId equals product.Id
            where products.Select(x => x.Id).Contains(product.Id) &&
                product.IsActive &&
                product.IsSellable &&
                productUom.IsCurrent &&
                productUom.IsActive &&
                productUom.IsSalesUom
            orderby product.Code, productUom.IsBaseUom descending
            select new SalesProductUomSeed(product, productUom))
            .ToListAsync();
        var purchaseRelations = await (
            from relation in db.ProductSuppliers
            join product in db.Products
                on relation.ProductId equals product.Id
            join supplier in db.BusinessPartners
                on relation.BusinessPartnerId equals supplier.Id
            join productUom in db.ProductUoms
                on relation.ProductUomId equals productUom.Id
            where relation.IsActive &&
                product.IsActive &&
                product.IsPurchasable &&
                supplier.IsActive &&
                (supplier.PartnerType == "Supplier" ||
                 supplier.PartnerType == "Both") &&
                productUom.IsCurrent &&
                productUom.IsActive &&
                productUom.IsPurchaseUom
            orderby supplier.Code, product.Code
            select new PurchaseRelationSeed(relation, productUom))
            .ToListAsync();
        if (salesProductUoms.Count < 3 || purchaseRelations.Count < 3)
        {
            throw new InvalidOperationException(
                "Relasi Product UOM/Supplier demo tidak cukup untuk Price List.");
        }

        var now = DateTime.UtcNow;
        for (var index = 0; index < 10; index++)
        {
            var salesCode = $"SPL{index + 1:0000}";
            var sales = await db.SalesPriceLists.SingleOrDefaultAsync(
                x => x.Code == salesCode);
            if (sales is null)
            {
                sales = new SalesPriceList
                {
                    Code = salesCode,
                    ReferenceCode = $"LEGACY-SALES-{index + 1:000}",
                    Name = $"Sales Price List {index + 1:00}",
                    CurrencyId = currency.Id,
                    BranchId = index == 0
                        ? null
                        : branches[index % branches.Count].Id,
                    TaxInclusive = index % 2 == 1,
                    IsActive = true,
                    InternalNote = "Demo Sales Price List.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.SalesPriceLists.Add(sales);
                await db.SaveChangesAsync();
            }
            await SeedSalesPriceListVersionsAsync(
                db,
                sales,
                salesProductUoms,
                index,
                administrator);

            var purchaseCode = $"PPL{index + 1:0000}";
            var purchase = await db.PurchasePriceLists.SingleOrDefaultAsync(
                x => x.Code == purchaseCode);
            if (purchase is null)
            {
                purchase = new PurchasePriceList
                {
                    Code = purchaseCode,
                    ReferenceCode = $"LEGACY-PURCHASE-{index + 1:000}",
                    Name = $"Purchase Price List {index + 1:00}",
                    CurrencyId = currency.Id,
                    BranchId = index == 0
                        ? null
                        : branches[index % branches.Count].Id,
                    TaxInclusive = index % 3 == 0,
                    IsActive = true,
                    InternalNote = "Demo Purchase Price List.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.PurchasePriceLists.Add(purchase);
                await db.SaveChangesAsync();
            }
            await SeedPurchasePriceListVersionsAsync(
                db,
                purchase,
                purchaseRelations,
                index,
                administrator);
        }
    }

    private static async Task SeedBusinessPartnerGroupsAsync(
        ApplicationDbContext db,
        IReadOnlyList<BusinessPartner> partners,
        ApplicationUser administrator)
    {
        var salesPriceLists = await db.SalesPriceLists
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Take(10)
            .ToListAsync();
        var purchasePriceLists = await db.PurchasePriceLists
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Take(10)
            .ToListAsync();
        var salesTerms = await db.PaymentTerms
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                 x.AppliesTo == PaymentTermAppliesTo.Both))
            .OrderBy(x => x.Code)
            .ToListAsync();
        var purchaseTerms = await db.PaymentTerms
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                (x.AppliesTo == PaymentTermAppliesTo.Purchase ||
                 x.AppliesTo == PaymentTermAppliesTo.Both))
            .OrderBy(x => x.Code)
            .ToListAsync();
        if (salesPriceLists.Count < 5 ||
            purchasePriceLists.Count < 5 ||
            salesTerms.Count < 5 ||
            purchaseTerms.Count < 5)
        {
            throw new InvalidOperationException(
                "Price List atau Payment Term demo tidak cukup untuk Business Partner Group.");
        }

        var now = DateTime.UtcNow;
        var customerGroups = new List<BusinessPartnerGroup>();
        var supplierGroups = new List<BusinessPartnerGroup>();
        for (var index = 0; index < 5; index++)
        {
            var code = $"CG{index + 1:0000}";
            var group = await db.BusinessPartnerGroups.SingleOrDefaultAsync(
                x => x.Code == code);
            if (group is null)
            {
                group = new BusinessPartnerGroup
                {
                    Code = code,
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.BusinessPartnerGroups.Add(group);
            }
            ApplyDemoCustomerGroup(
                group,
                index,
                salesPriceLists[index % salesPriceLists.Count],
                salesTerms[index % salesTerms.Count],
                administrator.Id,
                now);
            customerGroups.Add(group);

            code = $"SG{index + 1:0000}";
            group = await db.BusinessPartnerGroups.SingleOrDefaultAsync(
                x => x.Code == code);
            if (group is null)
            {
                group = new BusinessPartnerGroup
                {
                    Code = code,
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.BusinessPartnerGroups.Add(group);
            }
            ApplyDemoSupplierGroup(
                group,
                index,
                purchasePriceLists[index % purchasePriceLists.Count],
                purchaseTerms[index % purchaseTerms.Count],
                administrator.Id,
                now);
            supplierGroups.Add(group);
        }
        await db.SaveChangesAsync();

        for (var index = 0; index < partners.Count; index++)
        {
            var partner = await db.BusinessPartners.SingleAsync(
                x => x.Id == partners[index].Id);
            var expectedCustomerGroupId =
                partner.PartnerType is "Customer" or "Both"
                    ? customerGroups[index % customerGroups.Count].Id
                    : (Guid?)null;
            var expectedSupplierGroupId =
                partner.PartnerType is "Supplier" or "Both"
                    ? supplierGroups[index % supplierGroups.Count].Id
                    : (Guid?)null;
            if (partner.CustomerGroupId == expectedCustomerGroupId &&
                partner.SupplierGroupId == expectedSupplierGroupId)
            {
                continue;
            }
            partner.CustomerGroupId = expectedCustomerGroupId;
            partner.SupplierGroupId = expectedSupplierGroupId;
            partner.UpdatedAt = now;
            partner.UpdatedBy = administrator.Id;
            partner.Version++;
        }
        await db.SaveChangesAsync();
    }

    private static void ApplyDemoCustomerGroup(
        BusinessPartnerGroup group,
        int index,
        SalesPriceList salesPriceList,
        PaymentTerm paymentTerm,
        Guid administratorId,
        DateTime now)
    {
        var changed =
            group.ReferenceCode != $"DEMO-CG-{index + 1:000}" ||
            group.Name != $"Customer Group {index + 1:00}" ||
            group.GroupKind != BusinessPartnerGroupKinds.Customer ||
            group.SalesPriceListId != salesPriceList.Id ||
            group.PurchasePriceListId is not null ||
            group.PaymentTermId != paymentTerm.Id ||
            !group.IsActive ||
            group.IsDeleted ||
            group.InternalNote != "Demo Customer Group untuk default transaksi sales.";
        group.ReferenceCode = $"DEMO-CG-{index + 1:000}";
        group.Name = $"Customer Group {index + 1:00}";
        group.GroupKind = BusinessPartnerGroupKinds.Customer;
        group.SalesPriceListId = salesPriceList.Id;
        group.PurchasePriceListId = null;
        group.PaymentTermId = paymentTerm.Id;
        group.IsActive = true;
        group.IsDeleted = false;
        group.InternalNote = "Demo Customer Group untuk default transaksi sales.";
        group.UpdatedAt = now;
        group.UpdatedBy = administratorId;
        if (changed && group.Version > 0)
        {
            group.Version++;
        }
    }

    private static void ApplyDemoSupplierGroup(
        BusinessPartnerGroup group,
        int index,
        PurchasePriceList purchasePriceList,
        PaymentTerm paymentTerm,
        Guid administratorId,
        DateTime now)
    {
        var changed =
            group.ReferenceCode != $"DEMO-SG-{index + 1:000}" ||
            group.Name != $"Supplier Group {index + 1:00}" ||
            group.GroupKind != BusinessPartnerGroupKinds.Supplier ||
            group.SalesPriceListId is not null ||
            group.PurchasePriceListId != purchasePriceList.Id ||
            group.PaymentTermId != paymentTerm.Id ||
            !group.IsActive ||
            group.IsDeleted ||
            group.InternalNote != "Demo Supplier Group untuk default transaksi purchase.";
        group.ReferenceCode = $"DEMO-SG-{index + 1:000}";
        group.Name = $"Supplier Group {index + 1:00}";
        group.GroupKind = BusinessPartnerGroupKinds.Supplier;
        group.SalesPriceListId = null;
        group.PurchasePriceListId = purchasePriceList.Id;
        group.PaymentTermId = paymentTerm.Id;
        group.IsActive = true;
        group.IsDeleted = false;
        group.InternalNote = "Demo Supplier Group untuk default transaksi purchase.";
        group.UpdatedAt = now;
        group.UpdatedBy = administratorId;
        if (changed && group.Version > 0)
        {
            group.Version++;
        }
    }

    private static async Task SeedPurchasingAsync(
        ApplicationDbContext db,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<Warehouse> warehouses,
        IReadOnlyList<Department> departments,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<Product> products,
        IReadOnlyList<Currency> currencies,
        ApplicationUser administrator)
    {
        var currency = currencies.FirstOrDefault(x =>
            x.CurrencyCode == "IDR" ||
            x.IsoCode == "IDR") ?? currencies.First();
        var suppliers = partners
            .Where(x =>
                x.IsActive &&
                (x.PartnerType == "Supplier" ||
                 x.PartnerType == "Both"))
            .OrderBy(x => x.Code)
            .Take(5)
            .ToList();
        var purchasableProducts = products
            .Where(x => x.IsActive && x.IsPurchasable)
            .OrderBy(x => x.Code)
            .Take(6)
            .ToList();
        var purchasingDepartment =
            departments.FirstOrDefault(x => x.Name == "Purchasing") ??
            departments.First();
        if (branches.Count < 5 ||
            warehouses.Count < 5 ||
            suppliers.Count < 5 ||
            purchasableProducts.Count < 3)
        {
            throw new InvalidOperationException(
                "Demo Purchasing membutuhkan minimal 5 branch, 5 warehouse, 5 supplier, dan 3 product purchase-enabled.");
        }

        var paymentTerm = await db.PaymentTerms
            .Where(x =>
                x.IsActive &&
                !x.IsDeleted &&
                (x.AppliesTo == PaymentTermAppliesTo.Purchase ||
                 x.AppliesTo == PaymentTermAppliesTo.Both))
            .OrderBy(x => x.Code)
            .FirstOrDefaultAsync();
        var now = DateTime.UtcNow;
        var baseDate = new DateOnly(2026, 7, 1);
        for (var headerIndex = 0; headerIndex < 5; headerIndex++)
        {
            var branch = branches[headerIndex % branches.Count];
            var warehouse = warehouses[headerIndex % warehouses.Count];
            var supplier = suppliers[headerIndex % suppliers.Count];
            var requestNo = $"PRQ{headerIndex + 1:00000}";
            var orderNo = $"PO{headerIndex + 1:00000}";
            var receiptNo = $"GR{headerIndex + 1:00000}";
            var invoiceNo = $"API{headerIndex + 1:00000}";
            var request = await db.PurchaseRequests
                .SingleOrDefaultAsync(x => x.Number == requestNo);
            if (request is null)
            {
                request = new PurchaseRequest
                {
                    Number = requestNo,
                    RequestDate = baseDate.AddDays(headerIndex),
                    RequiredDate = baseDate.AddDays(7 + headerIndex),
                    RequesterUserId = administrator.Id,
                    BranchId = branch.Id,
                    DepartmentId = purchasingDepartment.Id,
                    WarehouseId = warehouse.Id,
                    CurrencyId = currency.Id,
                    Status = PurchaseRequestStatuses.FullySourced,
                    SourceType = "Manual",
                    Note = "Purchase Request demo untuk procure-to-pay.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id,
                    SubmittedAt = now,
                    SubmittedBy = administrator.Id,
                    ApprovedAt = now,
                    ApprovedBy = administrator.Id
                };
                db.PurchaseRequests.Add(request);
            }

            var order = await db.PurchaseOrders
                .SingleOrDefaultAsync(x => x.Number == orderNo);
            if (order is null)
            {
                order = new PurchaseOrder
                {
                    Number = orderNo,
                    OrderDate = baseDate.AddDays(1 + headerIndex),
                    RequiredDate = baseDate.AddDays(10 + headerIndex),
                    SupplierId = supplier.Id,
                    BranchId = branch.Id,
                    DepartmentId = purchasingDepartment.Id,
                    WarehouseId = warehouse.Id,
                    CurrencyId = currency.Id,
                    PaymentTermId = paymentTerm?.Id,
                    ExchangeRateSnapshot = 1m,
                    Status = PurchaseOrderStatuses.Invoiced,
                    Note = "Purchase Order demo dari PR.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id,
                    ApprovedAt = now,
                    ApprovedBy = administrator.Id
                };
                db.PurchaseOrders.Add(order);
            }

            var receipt = await db.PurchaseReceipts
                .SingleOrDefaultAsync(x => x.Number == receiptNo);
            if (receipt is null)
            {
                receipt = new PurchaseReceipt
                {
                    Number = receiptNo,
                    ReceiptType = PurchaseReceiptTypes.Goods,
                    PurchaseOrderId = order.Id,
                    SupplierId = supplier.Id,
                    BranchId = branch.Id,
                    WarehouseId = warehouse.Id,
                    CurrencyId = currency.Id,
                    ReceiptDate = baseDate.AddDays(12 + headerIndex),
                    Status = PurchaseReceiptStatuses.Posted,
                    Note = "Goods Receipt demo untuk PO.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    PostedAt = now,
                    PostedBy = administrator.Id
                };
                db.PurchaseReceipts.Add(receipt);
            }

            var invoice = await db.SupplierInvoices
                .SingleOrDefaultAsync(x => x.Number == invoiceNo);
            if (invoice is null)
            {
                invoice = new SupplierInvoice
                {
                    Number = invoiceNo,
                    SupplierInvoiceNumber = $"SUPINV-DEMO-{headerIndex + 1:000}",
                    SupplierId = supplier.Id,
                    BranchId = branch.Id,
                    PurchaseOrderId = order.Id,
                    CurrencyId = currency.Id,
                    InvoiceDate = baseDate.AddDays(15 + headerIndex),
                    DueDate = baseDate.AddDays(45 + headerIndex),
                    Status = SupplierInvoiceStatuses.Approved,
                    Note = "Supplier Invoice demo hasil three-way match.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id,
                    ApprovedAt = now,
                    ApprovedBy = administrator.Id
                };
                db.SupplierInvoices.Add(invoice);
            }

            var openItem = await db.OpenItems.SingleOrDefaultAsync(x =>
                x.SourceType == "SupplierInvoice" &&
                x.SourceNumber == invoiceNo);
            if (openItem is null)
            {
                openItem = new OpenItem
                {
                    Number = $"OIAP{headerIndex + 1:00000}",
                    ItemType = OpenItemTypes.Payable,
                    BranchId = branch.Id,
                    BusinessPartnerId = supplier.Id,
                    CurrencyId = currency.Id,
                    SourceType = "SupplierInvoice",
                    SourceId = invoice.Id,
                    SourceNumber = invoiceNo,
                    DocumentDate = invoice.InvoiceDate,
                    DueDate = invoice.DueDate,
                    OriginalAmount = 1m,
                    Status = OpenItemStatuses.Open,
                    Note = "Open Item AP demo dari Supplier Invoice approved.",
                    CreatedAt = now,
                    CreatedBy = administrator.Id,
                    UpdatedAt = now,
                    UpdatedBy = administrator.Id
                };
                db.OpenItems.Add(openItem);
            }
            invoice.OpenItemId = openItem.Id;

            decimal headerSubtotal = 0m;
            decimal headerTax = 0m;
            decimal receiptAmount = 0m;
            for (var lineIndex = 0; lineIndex < 3; lineIndex++)
            {
                var product = purchasableProducts[
                    (headerIndex + lineIndex) % purchasableProducts.Count];
                var needType = product.IsInventoryItem
                    ? PurchaseNeedTypes.Stock
                    : product.ProductType == "Service"
                        ? PurchaseNeedTypes.Service
                        : PurchaseNeedTypes.NonStock;
                var quantity = 5m + headerIndex + lineIndex;
                var unitPrice = 100_000m +
                    headerIndex * 10_000m +
                    lineIndex * 5_000m;
                var tax = decimal.Round(quantity * unitPrice * 0.11m, 2);
                var lineTotal = quantity * unitPrice + tax;
                headerSubtotal += quantity * unitPrice;
                headerTax += tax;
                receiptAmount += quantity * unitPrice;

                var prLineNo = lineIndex + 1;
                var prLine = await db.PurchaseRequestLines
                    .SingleOrDefaultAsync(x =>
                        x.PurchaseRequestId == request.Id &&
                        x.LineNumber == prLineNo);
                if (prLine is null)
                {
                    prLine = new PurchaseRequestLine
                    {
                        PurchaseRequestId = request.Id,
                        LineNumber = prLineNo,
                        ProductId = product.Id,
                        NeedType = needType,
                        Uom = product.DefaultUom,
                        RequestedQuantity = quantity,
                        SourcedQuantity = quantity,
                        RequiredDate = request.RequiredDate,
                        SuggestedSupplierId = supplier.Id,
                        EstimatedUnitPrice = unitPrice,
                        Note = "Line PR demo.",
                        CreatedAt = now,
                        CreatedBy = administrator.Id
                    };
                    db.PurchaseRequestLines.Add(prLine);
                }

                var poLine = await db.PurchaseOrderLines
                    .SingleOrDefaultAsync(x =>
                        x.PurchaseOrderId == order.Id &&
                        x.LineNumber == prLineNo);
                if (poLine is null)
                {
                    poLine = new PurchaseOrderLine
                    {
                        PurchaseOrderId = order.Id,
                        LineNumber = prLineNo,
                        PurchaseRequestLineId = prLine.Id,
                        ProductId = product.Id,
                        NeedType = needType,
                        Uom = product.DefaultUom,
                        OrderedQuantity = quantity,
                        ReceivedQuantity = quantity,
                        InvoicedQuantity = quantity,
                        UnitPrice = unitPrice,
                        TaxAmount = tax,
                        LineTotal = lineTotal,
                        Note = "Line PO demo.",
                        CreatedAt = now,
                        CreatedBy = administrator.Id
                    };
                    db.PurchaseOrderLines.Add(poLine);
                }

                var receiptLine = await db.PurchaseReceiptLines
                    .SingleOrDefaultAsync(x =>
                        x.PurchaseReceiptId == receipt.Id &&
                        x.LineNumber == prLineNo);
                if (receiptLine is null)
                {
                    receiptLine = new PurchaseReceiptLine
                    {
                        PurchaseReceiptId = receipt.Id,
                        LineNumber = prLineNo,
                        PurchaseOrderLineId = poLine.Id,
                        ProductId = product.Id,
                        Uom = product.DefaultUom,
                        ReceivedQuantity = quantity,
                        AcceptedQuantity = quantity,
                        RejectedQuantity = 0m,
                        UnitCost = unitPrice,
                        LineAmount = quantity * unitPrice,
                        TrackingSnapshotJson = "{}",
                        Note = "Line receipt demo.",
                        CreatedAt = now,
                        CreatedBy = administrator.Id
                    };
                    db.PurchaseReceiptLines.Add(receiptLine);
                }

                var invoiceLine = await db.SupplierInvoiceLines
                    .SingleOrDefaultAsync(x =>
                        x.SupplierInvoiceId == invoice.Id &&
                        x.LineNumber == prLineNo);
                if (invoiceLine is null)
                {
                    invoiceLine = new SupplierInvoiceLine
                    {
                        SupplierInvoiceId = invoice.Id,
                        LineNumber = prLineNo,
                        PurchaseOrderLineId = poLine.Id,
                        PurchaseReceiptLineId = receiptLine.Id,
                        ProductId = product.Id,
                        Uom = product.DefaultUom,
                        Quantity = quantity,
                        UnitPrice = unitPrice,
                        TaxAmount = tax,
                        LineTotal = lineTotal,
                        Note = "Line invoice demo.",
                        CreatedAt = now,
                        CreatedBy = administrator.Id
                    };
                    db.SupplierInvoiceLines.Add(invoiceLine);
                }

                if (!await db.ThreeWayMatches.AnyAsync(x =>
                        x.SupplierInvoiceLineId == invoiceLine.Id))
                {
                    db.ThreeWayMatches.Add(new ThreeWayMatch
                    {
                        SupplierInvoiceId = invoice.Id,
                        SupplierInvoiceLineId = invoiceLine.Id,
                        PurchaseOrderId = order.Id,
                        PurchaseOrderLineId = poLine.Id,
                        PurchaseReceiptId = receipt.Id,
                        PurchaseReceiptLineId = receiptLine.Id,
                        OrderedQuantity = quantity,
                        ReceivedQuantity = quantity,
                        InvoicedQuantity = quantity,
                        QuantityVariance = 0m,
                        UnitPriceVariance = 0m,
                        AmountVariance = 0m,
                        Status = ThreeWayMatchStatuses.Matched,
                        Note = "Three-way match demo tanpa variance.",
                        CreatedAt = now,
                        CreatedBy = administrator.Id
                    });
                }
            }

            request.EstimatedTotal = headerSubtotal;
            order.SubtotalAmount = headerSubtotal;
            order.DiscountAmount = 0m;
            order.TaxAmount = headerTax;
            order.FreightAmount = 0m;
            order.TotalAmount = headerSubtotal + headerTax;
            order.ReceivedAmount = receiptAmount;
            order.InvoicedAmount = headerSubtotal + headerTax;
            receipt.AcceptedAmount = receiptAmount;
            invoice.SubtotalAmount = headerSubtotal;
            invoice.TaxAmount = headerTax;
            invoice.FreightAmount = 0m;
            invoice.TotalAmount = headerSubtotal + headerTax;
            openItem.OriginalAmount = invoice.TotalAmount;
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedGeneralJournalsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<Department> departments,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<Product> products,
        IReadOnlyList<Currency> currencies,
        ApplicationUser administrator)
    {
        if (await db.JournalEntries.CountAsync(x =>
                x.Number.StartsWith("GL-2026-")) >= 5)
        {
            return;
        }

        var idr = currencies.Single(x => x.CurrencyCode == "IDR");
        var accounts = await db.FinanceAccounts
            .Where(x =>
                !x.IsDeleted &&
                x.Status == FinanceAccountStatuses.Active &&
                x.IsPostable &&
                x.AllowManualJournal &&
                (x.AccountNumber == "1100" ||
                 x.AccountNumber == "4100" ||
                 x.AccountNumber == "5100"))
            .ToDictionaryAsync(x => x.AccountNumber);
        if (accounts.Count < 3)
        {
            throw new InvalidOperationException(
                "Demo General Journal membutuhkan Cash, Revenue, dan Expense account yang aktif dan postable.");
        }

        var fiscalPeriods = await db.FiscalPeriods
            .Where(x =>
                x.StartDate <= new DateOnly(2026, 7, 31) &&
                x.EndDate >= new DateOnly(2026, 7, 1))
            .OrderBy(x => x.StartDate)
            .ToListAsync();
        var fiscalPeriod = fiscalPeriods.FirstOrDefault(x =>
            x.Status == FiscalPeriodStatuses.Open &&
            db.FiscalPeriodModuleLocks.Any(lockRow =>
                lockRow.FiscalPeriodId == x.Id &&
                lockRow.Module == FiscalModules.Finance &&
                lockRow.Status == FiscalPeriodStatuses.Open));
        if (fiscalPeriod is null)
        {
            throw new InvalidOperationException(
                "Demo General Journal membutuhkan Fiscal Period Finance Open pada Juli 2026.");
        }

        var statuses = new[]
        {
            JournalEntryStatuses.Draft,
            JournalEntryStatuses.PendingApproval,
            JournalEntryStatuses.Approved,
            JournalEntryStatuses.Posted,
            JournalEntryStatuses.Posted
        };
        var now = DateTime.UtcNow;
        for (var index = 0; index < statuses.Length; index++)
        {
            var number = $"GL-2026-{index + 1:0000}";
            if (await db.JournalEntries.AnyAsync(x => x.Number == number))
            {
                continue;
            }

            var postingDate = new DateOnly(2026, 7, 10).AddDays(index);
            var actorId = administrator.Id;
            var amountBase = 1_000_000m + (index * 125_000m);
            var expense = 250_000m + (index * 25_000m);
            var revenue = amountBase + expense;
            var journal = new JournalEntry
            {
                Number = number,
                BranchId = branches[index % branches.Count].Id,
                FiscalPeriodId = fiscalPeriod.Id,
                CurrencyId = idr.Id,
                DocumentDate = postingDate,
                PostingDate = postingDate,
                SourceType = JournalEntrySources.Manual,
                ReferenceNumber = $"MNL-{index + 1:0000}",
                Description =
                    $"Demo manual journal balanced untuk testing lifecycle {statuses[index]}.",
                Status = statuses[index],
                TotalDebit = amountBase + expense,
                TotalCredit = revenue,
                CreatedAt = now.AddMinutes(index),
                CreatedBy = actorId,
                UpdatedAt = now.AddMinutes(index),
                UpdatedBy = actorId
            };
            if (journal.Status != JournalEntryStatuses.Draft)
            {
                journal.SubmittedAt = now.AddMinutes(index + 1);
                journal.SubmittedBy = actorId;
            }
            if (journal.Status is JournalEntryStatuses.Approved or
                JournalEntryStatuses.Posted)
            {
                journal.ApprovedAt = now.AddMinutes(index + 2);
                journal.ApprovedBy = actorId;
            }
            if (journal.Status == JournalEntryStatuses.Posted)
            {
                journal.PostedAt = now.AddMinutes(index + 3);
                journal.PostedBy = actorId;
            }
            db.JournalEntries.Add(journal);

            var department = departments[index % departments.Count];
            var partner = partners[index % partners.Count];
            var product = products[index % products.Count];
            var lineSeeds = new[]
            {
                new JournalLineSeed(
                    accounts["1100"].Id,
                    amountBase,
                    0m,
                    "Kas bertambah dari penyesuaian manual demo."),
                new JournalLineSeed(
                    accounts["5100"].Id,
                    expense,
                    0m,
                    "Beban demo untuk balancing."),
                new JournalLineSeed(
                    accounts["4100"].Id,
                    0m,
                    revenue,
                    "Pendapatan demo sebagai sisi credit.")
            };
            for (var lineIndex = 0; lineIndex < lineSeeds.Length; lineIndex++)
            {
                var seed = lineSeeds[lineIndex];
                db.JournalEntryLines.Add(new JournalEntryLine
                {
                    JournalEntryId = journal.Id,
                    LineNumber = lineIndex + 1,
                    FinanceAccountId = seed.AccountId,
                    DepartmentId = department.Id,
                    BusinessPartnerId = partner.Id,
                    ProductId = product.Id,
                    CurrencyId = idr.Id,
                    DebitAmount = seed.Debit,
                    CreditAmount = seed.Credit,
                    ExchangeRateSnapshot = 1m,
                    BaseDebitAmount = seed.Debit,
                    BaseCreditAmount = seed.Credit,
                    Description = seed.Description,
                    CreatedAt = now.AddMinutes(index),
                    CreatedBy = actorId
                });
            }
        }

        foreach (var account in accounts.Values.Where(x => !x.HasPostedActivity))
        {
            account.HasPostedActivity = true;
            account.FirstPostedAt = now;
            account.UpdatedAt = now;
            account.Version++;
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedPaymentManagementAsync(
        ApplicationDbContext db,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<Currency> currencies,
        ApplicationUser administrator)
    {
        var now = DateTime.UtcNow;
        var methodSeeds = new[]
        {
            new PaymentMethodSeed("Kas Tunai", PaymentMethodTypes.Cash, true, true, false, false, false, 0),
            new PaymentMethodSeed("Transfer Bank", PaymentMethodTypes.BankTransfer, true, true, true, false, false, 0),
            new PaymentMethodSeed("Kartu Debit/Kredit", PaymentMethodTypes.Card, true, false, true, false, false, 1),
            new PaymentMethodSeed("Virtual Account", PaymentMethodTypes.VirtualAccount, true, false, true, false, true, 0),
            new PaymentMethodSeed("Cek/Giro", PaymentMethodTypes.ChequeGiro, true, true, true, true, false, 3),
            new PaymentMethodSeed("Payment Gateway", PaymentMethodTypes.PaymentGateway, true, false, true, false, true, 1),
            new PaymentMethodSeed("Refund Manual", PaymentMethodTypes.Refund, true, true, true, false, false, 0),
            new PaymentMethodSeed("Write-off", PaymentMethodTypes.WriteOff, true, true, false, false, false, 0),
            new PaymentMethodSeed("Clearing Antar Akun", PaymentMethodTypes.Clearing, true, true, true, false, false, 0),
            new PaymentMethodSeed("Mobile Wallet", PaymentMethodTypes.Other, true, false, true, false, true, 1)
        };
        for (var index = 0; index < methodSeeds.Length; index++)
        {
            var code = $"PM{index + 1:0000}";
            var method = await db.PaymentMethods.SingleOrDefaultAsync(
                x => x.Code == code);
            if (method is null)
            {
                method = new PaymentMethod
                {
                    Code = code,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.PaymentMethods.Add(method);
            }
            var seed = methodSeeds[index];
            method.ReferenceCode = $"DEMO-PM-{index + 1:000}";
            method.Name = seed.Name;
            method.MethodType = seed.MethodType;
            method.SupportsInbound = seed.SupportsInbound;
            method.SupportsOutbound = seed.SupportsOutbound;
            method.RequiresBankAccount = seed.RequiresBankAccount;
            method.RequiresInstrument = seed.RequiresInstrument;
            method.SupportsGateway = seed.SupportsGateway;
            method.ClearingDays = seed.ClearingDays;
            method.IsActive = true;
            method.IsDeleted = false;
            method.InternalNote =
                "Payment Method demo untuk kas, bank, kartu, VA, giro, gateway, refund, write-off, clearing, dan wallet.";
            method.UpdatedAt = now;
            method.UpdatedBy = administrator.Id;
        }
        await db.SaveChangesAsync();

        var paymentMethods = await db.PaymentMethods
            .Where(x => x.Code.StartsWith("PM") &&
                !x.IsDeleted &&
                x.IsActive)
            .OrderBy(x => x.Code)
            .Take(10)
            .ToListAsync();
        var currency = currencies.FirstOrDefault(x => x.CurrencyCode == "IDR") ??
            currencies[0];
        var cashAccount = await db.FinanceAccounts
            .Where(x =>
                x.AccountNumber == "1100" &&
                x.Status == FinanceAccountStatuses.Active &&
                x.IsPostable &&
                !x.IsDeleted)
            .SingleAsync();
        var customers = partners
            .Where(x => x.PartnerType is "Customer" or "Both" && x.IsActive)
            .Take(5)
            .ToArray();
        var suppliers = partners
            .Where(x => x.PartnerType is "Supplier" or "Both" && x.IsActive)
            .Take(5)
            .ToArray();
        if (branches.Count < 5 ||
            customers.Length < 3 ||
            suppliers.Length < 2 ||
            paymentMethods.Count < 10)
        {
            throw new InvalidOperationException(
                "Demo Payment membutuhkan minimal 5 branch, 3 customer, 2 supplier, dan 10 method.");
        }

        var paymentPartners = new[]
        {
            customers[0],
            suppliers[0],
            customers[1],
            suppliers[1],
            customers[2]
        };
        var directions = new[]
        {
            PaymentDirections.Inbound,
            PaymentDirections.Outbound,
            PaymentDirections.Inbound,
            PaymentDirections.Outbound,
            PaymentDirections.Inbound
        };
        var desiredStatuses = new[]
        {
            PaymentStatuses.Draft,
            PaymentStatuses.PendingApproval,
            PaymentStatuses.Approved,
            PaymentStatuses.Draft,
            PaymentStatuses.Approved
        };
        var openItems = new List<OpenItem>();
        for (var paymentIndex = 0; paymentIndex < 5; paymentIndex++)
        {
            var partner = paymentPartners[paymentIndex];
            var direction = directions[paymentIndex];
            var itemType = direction == PaymentDirections.Outbound
                ? OpenItemTypes.Payable
                : OpenItemTypes.Receivable;
            for (var lineIndex = 0; lineIndex < 3; lineIndex++)
            {
                var ordinal = paymentIndex * 3 + lineIndex + 1;
                var number = $"OI{ordinal:00000}";
                var openItem = await db.OpenItems.SingleOrDefaultAsync(
                    x => x.Number == number);
                if (openItem is not null)
                {
                    openItems.Add(openItem);
                    continue;
                }
                if (openItem is null)
                {
                    openItem = new OpenItem
                    {
                        Number = number,
                        CreatedAt = now,
                        CreatedBy = administrator.Id
                    };
                    db.OpenItems.Add(openItem);
                }
                var amount = 750000m + ordinal * 125000m;
                openItem.ItemType = itemType;
                openItem.BranchId = branches[paymentIndex % branches.Count].Id;
                openItem.BusinessPartnerId = partner.Id;
                openItem.CurrencyId = currency.Id;
                openItem.SourceType = itemType == OpenItemTypes.Payable
                    ? "SupplierInvoice"
                    : "SalesInvoice";
                openItem.SourceNumber = itemType == OpenItemTypes.Payable
                    ? $"BILL-DEMO-{ordinal:0000}"
                    : $"INV-DEMO-{ordinal:0000}";
                openItem.DocumentDate = new DateOnly(2026, 7, 1)
                    .AddDays(ordinal);
                openItem.DueDate = openItem.DocumentDate.AddDays(14 + lineIndex);
                openItem.OriginalAmount = amount;
                openItem.SettledAmount = 0m;
                openItem.Status = OpenItemStatuses.Open;
                openItem.Note = "Open Item demo untuk allocation Payment.";
                openItem.UpdatedAt = now;
                openItem.UpdatedBy = administrator.Id;
                openItems.Add(openItem);
            }
        }
        await db.SaveChangesAsync();

        for (var paymentIndex = 0; paymentIndex < 5; paymentIndex++)
        {
            var number = $"PAY{paymentIndex + 1:00000}";
            var partner = paymentPartners[paymentIndex];
            var paymentOpenItems = openItems
                .Skip(paymentIndex * 3)
                .Take(3)
                .ToArray();
            var amount = paymentOpenItems.Sum(x => x.OriginalAmount);
            var payment = await db.Payments.SingleOrDefaultAsync(
                x => x.Number == number);
            if (payment is not null) continue;
            if (payment is null)
            {
                payment = new Payment
                {
                    Number = number,
                    Status = PaymentStatuses.Draft,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.Payments.Add(payment);
            }
            payment.Direction = directions[paymentIndex];
            payment.BranchId = branches[paymentIndex % branches.Count].Id;
            payment.BusinessPartnerId = partner.Id;
            payment.CurrencyId = currency.Id;
            payment.PaymentMethodId = paymentMethods[paymentIndex].Id;
            payment.CashBankAccountId = cashAccount.Id;
            payment.PartnerBankAccountId = await db.PartnerBankAccounts
                .Where(x =>
                    x.BusinessPartnerId == partner.Id &&
                    x.CurrencyId == currency.Id &&
                    x.IsActive &&
                    !x.IsDeleted)
                .OrderBy(x => x.Code)
                .Select(x => (Guid?)x.Id)
                .FirstOrDefaultAsync();
            payment.TransactionDate = new DateOnly(2026, 7, 20)
                .AddDays(paymentIndex);
            payment.ValueDate = payment.TransactionDate.AddDays(
                paymentMethods[paymentIndex].ClearingDays);
            payment.Amount = amount;
            payment.ExchangeRateSnapshot = 1m;
            payment.ReferenceNumber = $"REF-PAY-DEMO-{paymentIndex + 1:000}";
            payment.Note =
                "Payment demo dengan tiga allocation Open Item.";
            payment.IdempotencyKey = $"demo-payment-{paymentIndex + 1:000}";
            payment.UpdatedAt = now;
            payment.UpdatedBy = administrator.Id;
            if (payment.Status != PaymentStatuses.Draft &&
                !await db.PaymentAllocations.AnyAsync(
                    x => x.PaymentId == payment.Id))
            {
                throw new InvalidOperationException(
                    $"Payment {payment.Number} bukan Draft tetapi allocation belum lengkap.");
            }
            if (payment.Status == PaymentStatuses.Draft)
            {
                payment.AppliedAmount = await EnsurePaymentAllocationsAsync(
                    db,
                    payment,
                    paymentOpenItems,
                    administrator,
                    now);
                await db.SaveChangesAsync();
            }

            await EnsurePaymentInstrumentAsync(
                db,
                payment,
                paymentMethods[paymentIndex],
                amount,
                paymentIndex,
                administrator,
                now);

            await MovePaymentToStatusAsync(
                db,
                payment,
                desiredStatuses[paymentIndex],
                administrator,
                now);
        }
    }

    private static async Task<decimal> EnsurePaymentAllocationsAsync(
        ApplicationDbContext db,
        Payment payment,
        IReadOnlyList<OpenItem> openItems,
        ApplicationUser administrator,
        DateTime now)
    {
        decimal applied = 0m;
        for (var index = 0; index < openItems.Count; index++)
        {
            var openItem = openItems[index];
            var lineNo = index + 1;
            var allocation = await db.PaymentAllocations
                .SingleOrDefaultAsync(
                    x => x.PaymentId == payment.Id &&
                         x.OpenItemId == openItem.Id);
            if (allocation is null)
            {
                allocation = new PaymentAllocation
                {
                    PaymentId = payment.Id,
                    OpenItemId = openItem.Id,
                    CreatedAt = now,
                    CreatedBy = administrator.Id
                };
                db.PaymentAllocations.Add(allocation);
            }
            allocation.LineNumber = lineNo;
            allocation.Amount = openItem.OriginalAmount;
            allocation.DiscountAmount = 0m;
            allocation.WriteOffAmount = 0m;
            allocation.RealizedFxGainLoss = 0m;
            allocation.ExchangeRateSnapshot = 1m;
            allocation.Note =
                $"Allocation demo ke {openItem.SourceNumber}.";
            applied += allocation.Amount;
        }
        return applied;
    }

    private static async Task EnsurePaymentInstrumentAsync(
        ApplicationDbContext db,
        Payment payment,
        PaymentMethod method,
        decimal amount,
        int paymentIndex,
        ApplicationUser administrator,
        DateTime now)
    {
        var bankId = await db.Banks
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync();
        for (var lineIndex = 0; lineIndex < 3; lineIndex++)
        {
            var instrumentNumber =
                $"GIRO-DEMO-{paymentIndex + 1:000}-{lineIndex + 1}";
            if (await db.PaymentInstruments.AnyAsync(
                    x => x.PaymentId == payment.Id &&
                         x.InstrumentNumber == instrumentNumber))
            {
                continue;
            }
            db.PaymentInstruments.Add(new PaymentInstrument
            {
                PaymentId = payment.Id,
                InstrumentType = method.MethodType,
                InstrumentNumber = instrumentNumber,
                BankId = bankId,
                IssueDate = payment.TransactionDate,
                DueDate = payment.ValueDate.AddDays(lineIndex),
                Amount = decimal.Round(amount / 3m, 4),
                Status = PaymentInstrumentStatuses.Received,
                Note = "Instrument demo untuk histori metode pembayaran.",
                CreatedAt = now,
                CreatedBy = administrator.Id,
                UpdatedAt = now,
                UpdatedBy = administrator.Id
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task MovePaymentToStatusAsync(
        ApplicationDbContext db,
        Payment payment,
        string desiredStatus,
        ApplicationUser administrator,
        DateTime now)
    {
        if (payment.Status == desiredStatus)
        {
            return;
        }
        if (payment.Status == PaymentStatuses.Draft &&
            desiredStatus is PaymentStatuses.PendingApproval or
                PaymentStatuses.Approved)
        {
            payment.Status = PaymentStatuses.PendingApproval;
            payment.SubmittedAt ??= now;
            payment.SubmittedBy ??= administrator.Id;
            payment.UpdatedAt = now;
            payment.UpdatedBy = administrator.Id;
            payment.Version++;
            await db.SaveChangesAsync();
        }
        if (desiredStatus == PaymentStatuses.Approved &&
            payment.Status == PaymentStatuses.PendingApproval)
        {
            payment.Status = PaymentStatuses.Approved;
            payment.ApprovedAt ??= now;
            payment.ApprovedBy ??= administrator.Id;
            payment.UpdatedAt = now;
            payment.UpdatedBy = administrator.Id;
            payment.Version++;
            await db.SaveChangesAsync();
        }
    }

    private sealed record PaymentMethodSeed(
        string Name,
        string MethodType,
        bool SupportsInbound,
        bool SupportsOutbound,
        bool RequiresBankAccount,
        bool RequiresInstrument,
        bool SupportsGateway,
        int ClearingDays);

    private static async Task SeedSalesPriceListVersionsAsync(
        ApplicationDbContext db,
        SalesPriceList header,
        IReadOnlyList<SalesProductUomSeed> productUoms,
        int headerIndex,
        ApplicationUser administrator)
    {
        var versions = new List<SalesPriceListVersion>();
        for (var number = 1; number <= 3; number++)
        {
            var version = await db.SalesPriceListVersions.SingleOrDefaultAsync(
                x => x.SalesPriceListId == header.Id &&
                    x.VersionNo == number);
            if (version is null)
            {
                version = new SalesPriceListVersion
                {
                    SalesPriceListId = header.Id,
                    VersionNo = number,
                    ValidFrom = new DateOnly(2026, 1, 1),
                    ValidTo = DateOnly.MaxValue,
                    Status = PriceListVersionStatuses.Draft,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = administrator.Id
                };
                db.SalesPriceListVersions.Add(version);
            }
            versions.Add(version);
        }
        versions[1].SupersedesVersionId ??= versions[0].Id;
        versions[2].SupersedesVersionId ??= versions[1].Id;
        await db.SaveChangesAsync();

        for (var versionIndex = 0; versionIndex < versions.Count; versionIndex++)
        {
            var version = versions[versionIndex];
            if (version.Status != PriceListVersionStatuses.Draft)
            {
                continue;
            }
            for (var itemIndex = 0; itemIndex < 3; itemIndex++)
            {
                var relation = productUoms[
                    (headerIndex * 3 + itemIndex) % productUoms.Count];
                var productId = relation.Product.Id;
                var unitId = relation.ProductUom.UnitOfMeasureId;
                if (!await db.SalesPriceListItems.AnyAsync(x =>
                        x.SalesPriceListVersionId == version.Id &&
                        x.ProductId == productId &&
                        x.UnitOfMeasureId == unitId &&
                        x.MinimumQuantity == 0))
                {
                    var price = relation.Product.UnitPrice *
                        (1m + headerIndex * 0.01m +
                         versionIndex * 0.005m);
                    db.SalesPriceListItems.Add(new SalesPriceListItem
                    {
                        SalesPriceListVersionId = version.Id,
                        ProductId = productId,
                        UnitOfMeasureId = unitId,
                        MinimumQuantity = 0,
                        UnitPrice = decimal.Round(price, 6),
                        InternalNote = $"Demo V{version.VersionNo} item {itemIndex + 1}.",
                        CreatedBy = administrator.Id,
                        UpdatedBy = administrator.Id
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        if (versions[0].Status == PriceListVersionStatuses.Draft)
        {
            versions[0].Status = PriceListVersionStatuses.Published;
            versions[0].PublishedAt = new DateTime(
                2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            versions[0].PublishedBy = administrator.Id;
            versions[0].Version++;
            await db.SaveChangesAsync();
        }
        if (versions[1].Status == PriceListVersionStatuses.Draft &&
            versions[0].Status == PriceListVersionStatuses.Published)
        {
            versions[0].Status = PriceListVersionStatuses.Superseded;
            versions[0].Version++;
            versions[1].Status = PriceListVersionStatuses.Published;
            versions[1].PublishedAt = new DateTime(
                2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            versions[1].PublishedBy = administrator.Id;
            versions[1].Version++;
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedPurchasePriceListVersionsAsync(
        ApplicationDbContext db,
        PurchasePriceList header,
        IReadOnlyList<PurchaseRelationSeed> purchaseRelations,
        int headerIndex,
        ApplicationUser administrator)
    {
        var versions = new List<PurchasePriceListVersion>();
        for (var number = 1; number <= 3; number++)
        {
            var version = await db.PurchasePriceListVersions
                .SingleOrDefaultAsync(
                    x => x.PurchasePriceListId == header.Id &&
                        x.VersionNo == number);
            if (version is null)
            {
                version = new PurchasePriceListVersion
                {
                    PurchasePriceListId = header.Id,
                    VersionNo = number,
                    ValidFrom = new DateOnly(2026, 1, 1),
                    ValidTo = DateOnly.MaxValue,
                    Status = PriceListVersionStatuses.Draft,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = administrator.Id
                };
                db.PurchasePriceListVersions.Add(version);
            }
            versions.Add(version);
        }
        versions[1].SupersedesVersionId ??= versions[0].Id;
        versions[2].SupersedesVersionId ??= versions[1].Id;
        await db.SaveChangesAsync();

        for (var versionIndex = 0; versionIndex < versions.Count; versionIndex++)
        {
            var version = versions[versionIndex];
            if (version.Status != PriceListVersionStatuses.Draft)
            {
                continue;
            }
            for (var itemIndex = 0; itemIndex < 3; itemIndex++)
            {
                var relation = purchaseRelations[
                    (headerIndex * 3 + itemIndex) %
                    purchaseRelations.Count];
                var relationId = relation.Relation.Id;
                var unitId = relation.ProductUom.UnitOfMeasureId;
                if (!await db.PurchasePriceListItems.AnyAsync(x =>
                        x.PurchasePriceListVersionId == version.Id &&
                        x.ProductSupplierId == relationId &&
                        x.UnitOfMeasureId == unitId &&
                        x.MinimumQuantity == 0))
                {
                    var price = (250000m +
                        (headerIndex * 3 + itemIndex + 1) * 75000m) *
                        (1m + versionIndex * 0.005m);
                    db.PurchasePriceListItems.Add(
                        new PurchasePriceListItem
                        {
                            PurchasePriceListVersionId = version.Id,
                            ProductSupplierId = relationId,
                            UnitOfMeasureId = unitId,
                            MinimumQuantity = 0,
                            UnitPrice = decimal.Round(price, 6),
                            InternalNote =
                                $"Demo V{version.VersionNo} item {itemIndex + 1}.",
                            CreatedBy = administrator.Id,
                            UpdatedBy = administrator.Id
                        });
                }
            }
        }
        await db.SaveChangesAsync();

        if (versions[0].Status == PriceListVersionStatuses.Draft)
        {
            versions[0].Status = PriceListVersionStatuses.Published;
            versions[0].PublishedAt = new DateTime(
                2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            versions[0].PublishedBy = administrator.Id;
            versions[0].Version++;
            await db.SaveChangesAsync();
        }
        if (versions[1].Status == PriceListVersionStatuses.Draft &&
            versions[0].Status == PriceListVersionStatuses.Published)
        {
            versions[0].Status = PriceListVersionStatuses.Superseded;
            versions[0].Version++;
            versions[1].Status = PriceListVersionStatuses.Published;
            versions[1].PublishedAt = new DateTime(
                2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
            versions[1].PublishedBy = administrator.Id;
            versions[1].Version++;
            await db.SaveChangesAsync();
        }
    }

    private static async Task<IReadOnlyList<Opportunity>> SeedOpportunitiesAsync(
        ApplicationDbContext db,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<ApplicationUser> users,
        Currency currency,
        Guid branchId)
    {
        var stages = new[] { "Qualified", "Proposal", "Negotiation", "Qualified", "Won" };
        var opportunities = new List<Opportunity>();
        for (var index = 0; index < 5; index++)
        {
            var number = $"OPP-2026-{index + 1:0000}";
            var opportunity = await db.Opportunities.SingleOrDefaultAsync(x => x.Number == number);
            if (opportunity is null)
            {
                opportunity = new Opportunity
                {
                    BusinessPartnerId = partners[index].Id,
                    BranchId = branchId,
                    OwnerUserId = users[index % users.Count].Id,
                    CurrencyId = currency.Id,
                    Number = number,
                    Title = $"Pengadaan perangkat {partners[index].Name}",
                    Stage = stages[index],
                    Status = index == 4
                        ? OpportunityStatuses.Won
                        : OpportunityStatuses.Open,
                    Probability = index == 4
                        ? 100
                        : 40 + (index * 10),
                    EstimatedValue = 25000000m + (index * 7500000m),
                    Source = index switch
                    {
                        0 => "Campaign",
                        1 => "Referral",
                        2 => "Website",
                        3 => "Event",
                        _ => "Existing Customer"
                    },
                    LeadScore = 55 + (index * 8),
                    WonLostReason = index == 4
                        ? "Customer menyetujui proposal demo."
                        : null,
                    ExpectedCloseDate = DateTime.UtcNow.Date.AddDays(14 + (index * 7)),
                    ClosedAt = index == 4
                        ? DateTime.UtcNow.AddDays(-1)
                        : null,
                    ClosedBy = index == 4
                        ? users[index % users.Count].Id
                        : null,
                    CreatedAt = DateTime.UtcNow.AddDays(-(20 - index)),
                    CreatedBy = users[index % users.Count].Id,
                    UpdatedAt = DateTime.UtcNow,
                    UpdatedBy = users[index % users.Count].Id
                };
                db.Opportunities.Add(opportunity);
                await db.SaveChangesAsync();
            }

            for (var sequence = 1; sequence <= 3; sequence++)
            {
                if (!await db.OpportunityActivities.AnyAsync(x =>
                        x.OpportunityId == opportunity.Id &&
                        x.SequenceNumber == sequence))
                {
                    db.OpportunityActivities.Add(new OpportunityActivity
                    {
                        OpportunityId = opportunity.Id,
                        CreatedBy = users[index % users.Count].Id,
                        SequenceNumber = sequence,
                        ActivityType = sequence switch { 1 => "Call", 2 => "Meeting", _ => "FollowUp" },
                        Subject = $"Aktivitas {sequence} untuk {number}",
                        Status = sequence == 1 ? "Done" : "To Do",
                        DueAt = DateTime.UtcNow.Date.AddDays(sequence + index),
                        Note = $"Catatan activity demo {sequence} untuk {number}."
                    });
                }
            }

            opportunities.Add(opportunity);
        }

        await db.SaveChangesAsync();
        return opportunities;
    }

    private static async Task<IReadOnlyList<Quotation>> SeedQuotationsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Opportunity> opportunities,
        IReadOnlyList<BusinessPartner> partners,
        IReadOnlyList<Product> products,
        Currency currency,
        IReadOnlyList<ApplicationUser> users)
    {
        var quotations = new List<Quotation>();
        for (var index = 0; index < 5; index++)
        {
            var number = $"QT-2026-{index + 1:0000}";
            var quotation = await db.Quotations.SingleOrDefaultAsync(x => x.Number == number);
            var status = index switch
            {
                0 => QuotationStatuses.Draft,
                1 => QuotationStatuses.Submitted,
                2 => QuotationStatuses.Approved,
                3 => QuotationStatuses.Sent,
                _ => QuotationStatuses.Accepted
            };
            var quotationDate = DateTime.UtcNow.Date.AddDays(-(5 - index));
            if (quotation is null)
            {
                quotation = new Quotation
                {
                    CreatedBy = users[index % users.Count].Id,
                    Number = number,
                    CreatedAt = quotationDate,
                };
                db.Quotations.Add(quotation);
            }
            quotation.OpportunityId = opportunities[index].Id;
            quotation.CustomerId = partners[index].Id;
            quotation.CurrencyId = currency.Id;
            quotation.Status = status;
            quotation.QuotationDate = quotationDate;
            quotation.ValidUntil = DateTime.UtcNow.Date.AddDays(9 + index);
            quotation.RevisionNumber = quotation.RevisionNumber < 1
                ? 1
                : quotation.RevisionNumber;
            quotation.ExchangeRate = quotation.ExchangeRate <= 0
                ? 1m
                : quotation.ExchangeRate;
            quotation.UpdatedBy ??= quotation.CreatedBy;
            quotation.Notes ??= $"Demo quotation lifecycle {index + 1}";
            quotation.TermsAndConditions ??= "Harga berlaku sesuai masa berlaku quotation.";
            if (quotation.Status is QuotationStatuses.Submitted or
                QuotationStatuses.Approved or
                QuotationStatuses.Sent or
                QuotationStatuses.Accepted)
            {
                quotation.SubmittedAt ??= quotation.QuotationDate.AddHours(2);
                quotation.SubmittedBy ??= quotation.CreatedBy;
            }
            if (quotation.Status is QuotationStatuses.Approved or
                QuotationStatuses.Sent or
                QuotationStatuses.Accepted)
            {
                quotation.ApprovedAt ??= quotation.QuotationDate.AddHours(4);
                quotation.ApprovedBy ??= users[(index + 1) % users.Count].Id;
            }
            if (quotation.Status == QuotationStatuses.Accepted)
            {
                quotation.AcceptedAt ??= quotation.QuotationDate.AddDays(1);
                quotation.AcceptedBy ??= users[(index + 2) % users.Count].Id;
            }

            var totals = await EnsureQuotationLinesAsync(db, quotation, products, index);
            quotation.Subtotal = totals.Subtotal;
            quotation.HeaderDiscountAmount = 0m;
            quotation.TaxAmount = totals.Tax;
            quotation.GrandTotal = totals.Subtotal + totals.Tax;
            quotation.RequiresApproval = await db.QuotationLines.AnyAsync(x =>
                x.QuotationId == quotation.Id && x.DiscountRequiresApproval);
            quotation.ApprovalReason = quotation.RequiresApproval
                ? "Demo approval karena diskon line melebihi batas."
                : quotation.ApprovalReason;
            quotations.Add(quotation);
        }

        await db.SaveChangesAsync();
        return quotations;
    }

    private static async Task SeedSalesOrdersAsync(
        ApplicationDbContext db,
        IReadOnlyList<Quotation> quotations,
        IReadOnlyList<Warehouse> warehouses,
        IReadOnlyList<ApplicationUser> users)
    {
        var sourceQuotation = quotations.FirstOrDefault(
            x => x.Status == QuotationStatuses.Accepted) ?? quotations[^1];
        var sourceLines = await db.QuotationLines
            .Where(x => x.QuotationId == sourceQuotation.Id)
            .OrderBy(x => x.LineNumber)
            .Take(3)
            .ToListAsync();
        for (var index = 0; index < 5; index++)
        {
            var number = $"SO-2026-{index + 1:0000}";
            var order = await db.SalesOrders.SingleOrDefaultAsync(x => x.Number == number);
            if (order is null)
            {
                order = new SalesOrder
                {
                    CreatedBy = users[index % users.Count].Id,
                    Number = number,
                };
                db.SalesOrders.Add(order);
            }
            var orderDate = DateTime.UtcNow.Date.AddDays(-(4 - index));
            order.CompanyId = sourceQuotation.CompanyId;
            order.BranchId = sourceQuotation.BranchId;
            order.QuotationId = sourceQuotation.Id;
            order.CustomerId = sourceQuotation.CustomerId;
            order.CurrencyId = sourceQuotation.CurrencyId;
            order.SalesPriceListId = sourceQuotation.SalesPriceListId;
            order.PaymentTermId = sourceQuotation.PaymentTermId;
            order.Status = index switch
            {
                0 => SalesOrderStatuses.Draft,
                1 => SalesOrderStatuses.Confirmed,
                2 => SalesOrderStatuses.Processing,
                3 => SalesOrderStatuses.PartiallyFulfilled,
                _ => SalesOrderStatuses.Completed
            };
            order.OrderDate = orderDate;
            order.ExchangeRate = sourceQuotation.ExchangeRate <= 0 ? 1m : sourceQuotation.ExchangeRate;
            order.HeaderDiscountAmount = 0m;
            order.RequiresApproval = false;
            order.ApprovalReason = null;
            order.Notes ??= $"Demo sales order split {index + 1} dari {sourceQuotation.Number}";
            order.CreatedAt = order.CreatedAt == default ? orderDate : order.CreatedAt;
            order.UpdatedAt = orderDate.AddHours(2);
            order.UpdatedBy = users[index % users.Count].Id;
            order.Version = order.Version < 1 ? 1 : order.Version;
            if (order.Status != SalesOrderStatuses.Draft)
            {
                order.SubmittedAt ??= orderDate.AddHours(1);
                order.SubmittedBy ??= order.CreatedBy;
                order.ConfirmedAt ??= orderDate.AddHours(2);
                order.ConfirmedBy ??= users[(index + 1) % users.Count].Id;
            }

            var totals = await EnsureSalesOrderLinesAsync(
                db, order, sourceLines, warehouses, index);
            order.Subtotal = totals.Subtotal;
            order.TaxAmount = totals.Tax;
            order.GrandTotal = totals.Subtotal + totals.Tax;
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedSalesInvoicesAsync(
        ApplicationDbContext db,
        IReadOnlyList<Branch> branches,
        IReadOnlyList<ApplicationUser> users,
        ApplicationUser administrator)
    {
        if (await db.SalesInvoices.CountAsync(x =>
                x.Number.StartsWith("SI-2026-")) >= 5)
        {
            return;
        }

        var eligibleOrders = await db.SalesOrders
            .Where(x =>
                x.Number.StartsWith("SO-2026-") &&
                !x.IsDeleted &&
                (x.Status == SalesOrderStatuses.Confirmed ||
                 x.Status == SalesOrderStatuses.Processing ||
                 x.Status == SalesOrderStatuses.PartiallyFulfilled))
            .OrderBy(x => x.Number)
            .ToListAsync();
        if (eligibleOrders.Count < 3)
        {
            return;
        }

        var plans = new[]
        {
            (OrderIndex: 0, Share: 0.20m),
            (OrderIndex: 0, Share: 0.20m),
            (OrderIndex: 1, Share: 0.25m),
            (OrderIndex: 1, Share: 0.25m),
            (OrderIndex: 2, Share: 0.30m)
        };
        for (var invoiceIndex = 0; invoiceIndex < plans.Length; invoiceIndex++)
        {
            var number = $"SI-2026-{invoiceIndex + 1:0000}";
            if (await db.SalesInvoices.AnyAsync(x => x.Number == number))
            {
                continue;
            }

            var plan = plans[invoiceIndex];
            var order = eligibleOrders[plan.OrderIndex];
            var orderLines = await db.SalesOrderLines
                .Where(x => x.SalesOrderId == order.Id)
                .OrderBy(x => x.LineNumber)
                .Take(3)
                .ToListAsync();
            if (orderLines.Count < 3)
            {
                continue;
            }

            var actor = users[invoiceIndex % users.Count];
            var invoiceDate = new DateOnly(2026, 7, 15)
                .AddDays(invoiceIndex);
            var now = DateTime.UtcNow.AddMinutes(invoiceIndex);
            var invoice = new SalesInvoice
            {
                Number = number,
                BranchId = order.BranchId ?? branches[invoiceIndex % branches.Count].Id,
                CustomerId = order.CustomerId,
                CurrencyId = order.CurrencyId,
                PaymentTermId = order.PaymentTermId,
                InvoiceDate = invoiceDate,
                DueDate = invoiceDate.AddDays(30),
                ExchangeRateSnapshot = order.ExchangeRate <= 0m
                    ? 1m
                    : order.ExchangeRate,
                FreightAmount = 25000m * invoiceIndex,
                Status = SalesInvoiceStatuses.Draft,
                Note = $"Demo Sales Invoice dari {order.Number}.",
                CreatedAt = now,
                CreatedBy = actor.Id,
                UpdatedAt = now,
                UpdatedBy = actor.Id
            };
            db.SalesInvoices.Add(invoice);

            var lineNumber = 0;
            foreach (var orderLine in orderLines)
            {
                var remaining =
                    orderLine.Quantity -
                    orderLine.CancelledQuantity -
                    orderLine.InvoicedQuantity;
                var quantity = Math.Round(orderLine.Quantity * plan.Share, 4);
                if (quantity <= 0m || quantity > remaining)
                {
                    quantity = Math.Max(0m, remaining);
                }
                if (quantity <= 0m)
                {
                    continue;
                }

                var gross = quantity * orderLine.UnitPrice;
                var discount = Math.Round(
                    gross * orderLine.DiscountPercent / 100m,
                    2);
                var net = gross - discount;
                var tax = Math.Round(
                    net * orderLine.TaxPercent / 100m,
                    2);
                var lineTotal = net + tax;
                invoice.SubtotalAmount += gross;
                invoice.DiscountAmount += discount;
                invoice.TaxAmount += tax;
                orderLine.InvoicedQuantity += quantity;
                orderLine.FulfillmentStatus = "PartiallyInvoiced";
                orderLine.Version++;
                db.SalesInvoiceLines.Add(new SalesInvoiceLine
                {
                    SalesInvoiceId = invoice.Id,
                    LineNumber = ++lineNumber,
                    SalesOrderId = order.Id,
                    SalesOrderLineId = orderLine.Id,
                    ProductId = orderLine.ProductId,
                    UnitOfMeasureId = orderLine.UnitOfMeasureId,
                    WarehouseId = orderLine.WarehouseId,
                    Description = orderLine.Description,
                    Quantity = quantity,
                    UnitPrice = orderLine.UnitPrice,
                    DiscountPercent = orderLine.DiscountPercent,
                    DiscountAmount = discount,
                    TaxPercent = orderLine.TaxPercent,
                    TaxAmount = tax,
                    LineTotal = lineTotal,
                    Note = $"Demo line invoice {number}.",
                    CreatedAt = now,
                    CreatedBy = actor.Id
                });
            }

            if (lineNumber < 3)
            {
                continue;
            }

            invoice.TotalAmount =
                invoice.SubtotalAmount -
                invoice.DiscountAmount +
                invoice.TaxAmount +
                invoice.FreightAmount;
            order.Status = SalesOrderStatuses.PartiallyFulfilled;
            order.UpdatedAt = now;
            order.UpdatedBy = actor.Id;
            order.Version++;
            await db.SaveChangesAsync();

            var openItem = new OpenItem
            {
                Number = $"OIAR-2026-{invoiceIndex + 1:0000}",
                ItemType = OpenItemTypes.Receivable,
                BranchId = invoice.BranchId,
                BusinessPartnerId = invoice.CustomerId,
                CurrencyId = invoice.CurrencyId,
                SourceType = SalesInvoiceService.SalesInvoiceOpenItemSourceType,
                SourceId = invoice.Id,
                SourceNumber = invoice.Number,
                DocumentDate = invoice.InvoiceDate,
                DueDate = invoice.DueDate,
                OriginalAmount = invoice.TotalAmount,
                SettledAmount = 0m,
                Status = OpenItemStatuses.Open,
                Note = "Open Item AR demo otomatis dari Sales Invoice.",
                CreatedAt = now,
                CreatedBy = administrator.Id,
                UpdatedAt = now,
                UpdatedBy = administrator.Id
            };
            invoice.OpenItemId = openItem.Id;
            invoice.Status = SalesInvoiceStatuses.Approved;
            invoice.ApprovedAt = now.AddMinutes(5);
            invoice.ApprovedBy = administrator.Id;
            invoice.UpdatedAt = now.AddMinutes(5);
            invoice.UpdatedBy = administrator.Id;
            invoice.Version++;
            db.OpenItems.Add(openItem);
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedInventoryAsync(
        ApplicationDbContext db,
        IReadOnlyList<Product> products,
        IReadOnlyList<Warehouse> warehouses)
    {
        var inventoryProducts = products.Where(x => x.IsInventoryItem).ToArray();
        var trackedProducts = inventoryProducts
            .Where(x => x.TrackingType is "Lot" or "Serial")
            .ToArray();

        var reasonDefinitions = new[]
        {
            ("Initial Balance", "Increase"), ("Goods Found", "Increase"),
            ("Damage", "Decrease"), ("Expired", "Disposal"),
            ("Lost", "Decrease"), ("Quality Hold", "StatusChange"),
            ("Release Quarantine", "StatusChange"), ("Count Variance", "Increase"),
            ("Cost Correction", "Revaluation"), ("Other", "Increase")
        };
        for (var index = 0; index < reasonDefinitions.Length; index++)
        {
            var code = $"AR{index + 1:000}";
            if (!await db.InventoryAdjustmentReasons.AnyAsync(x => x.Code == code))
            {
                db.InventoryAdjustmentReasons.Add(new InventoryAdjustmentReason
                {
                    Code = code,
                    Name = reasonDefinitions[index].Item1,
                    AllowedType = reasonDefinitions[index].Item2,
                    RequiresAttachment = index is 2 or 3 or 4,
                    RequiresApproval = index != 0
                });
            }
        }
        await db.SaveChangesAsync();
        var reasons = await db.InventoryAdjustmentReasons
            .OrderBy(x => x.Code).Take(10).ToListAsync();

        for (var index = 0; index < 10; index++)
        {
            var product = inventoryProducts[index % inventoryProducts.Length];
            var warehouse = warehouses[index % warehouses.Count];
            var balance = await db.StockBalances.SingleOrDefaultAsync(x =>
                x.ProductId == product.Id && x.WarehouseId == warehouse.Id);
            if (balance is null)
            {
                balance = new StockBalance
                {
                    ProductId = product.Id,
                    WarehouseId = warehouse.Id,
                    OnHandQuantity = 50 + (index * 10),
                    ReservedQuantity = 0,
                    InTransitQuantity = index % 2 == 0 ? 5 : 0,
                    QuarantineQuantity = index == 6 ? 2 : 0
                };
                db.StockBalances.Add(balance);
            }

            var trackedProduct = trackedProducts[index % trackedProducts.Length];
            var lotNumber = trackedProduct.TrackingType == "Serial"
                ? $"SN-{trackedProduct.Code}-{index + 1:000}"
                : $"LOT-{trackedProduct.Code}-{index + 1:000}";
            var lot = await db.StockLotSerials.SingleOrDefaultAsync(x =>
                x.ProductId == trackedProduct.Id && x.Number == lotNumber);
            if (lot is null)
            {
                lot = new StockLotSerial
                {
                    ProductId = trackedProduct.Id,
                    WarehouseId = warehouse.Id,
                    TrackingType = trackedProduct.TrackingType,
                    Number = lotNumber,
                    ManufactureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-3)),
                    ExpiryDate = trackedProduct.TrackingType == "Lot"
                        ? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(18))
                        : null,
                    Quantity = trackedProduct.TrackingType == "Serial" ? 1 : 25 + index,
                    Status = index == 6 ? "Quarantine" : "Available"
                };
                db.StockLotSerials.Add(lot);
                await db.SaveChangesAsync();
            }
            if (lot.TrackingType == "Serial")
            {
                for (var sequence = 1; sequence <= 3; sequence++)
                {
                    var identifierValue = sequence == 1
                        ? lot.Number
                        : $"999{index + 1:D6}{sequence - 1:D1}00000";
                    if (!await db.StockSerialIdentifiers.AnyAsync(
                            x => x.Value == identifierValue))
                    {
                        db.StockSerialIdentifiers.Add(new StockSerialIdentifier
                        {
                            StockLotSerialId = lot.Id,
                            IdentifierType = sequence == 1 ? "Serial" : "IMEI",
                            SlotNo = sequence == 1 ? null : sequence - 1,
                            Value = identifierValue,
                            IsPrimary = sequence == 1
                        });
                    }
                }
            }

            for (var sequence = 1; sequence <= 3; sequence++)
            {
                var idempotencyKey = $"DEMO-LEDGER-{index + 1:00}-{sequence}";
                if (!await db.StockLedgerEntries.AnyAsync(
                        x => x.IdempotencyKey == idempotencyKey))
                {
                    db.StockLedgerEntries.Add(new StockLedgerEntry
                    {
                        ProductId = product.Id,
                        WarehouseId = warehouse.Id,
                        MovementType = sequence == 3 ? "Reservation" : "Receipt",
                        SourceType = "DemoSeed",
                        SourceNumber = $"SEED-{index + 1:000}",
                        Quantity = sequence == 3 ? -1 : 10 * sequence,
                        UnitCost = product.UnitPrice * 0.7m,
                        PostedAt = DateTime.UtcNow.AddDays(-(20 - index + sequence)),
                        IdempotencyKey = idempotencyKey
                    });
                }
            }

            if (!await db.ReorderPolicies.AnyAsync(x =>
                    x.ProductId == product.Id && x.WarehouseId == warehouse.Id))
            {
                db.ReorderPolicies.Add(new ReorderPolicy
                {
                    ProductId = product.Id,
                    WarehouseId = warehouse.Id,
                    Method = index % 2 == 0 ? "MinMax" : "ReorderPoint",
                    MinimumQuantity = 20,
                    MaximumQuantity = 100 + (index * 10),
                    ReorderPoint = 30 + index,
                    SafetyStock = 10,
                    OrderMultiple = 5,
                    LeadTimeDays = 3 + (index % 5),
                    SourceType = "Purchase"
                });
            }
        }
        await db.SaveChangesAsync();

        for (var index = 0; index < 5; index++)
        {
            var product = inventoryProducts[index % inventoryProducts.Length];
            var warehouse = warehouses[index % warehouses.Count];
            var reservationNumber = $"RSV{index + 1:00000}";
            if (!await db.InventoryReservations.AnyAsync(x =>
                    x.Number == reservationNumber))
            {
                // New fixtures use a real non-serial balance; existing reservations are never rewritten at startup.
                var reservationBalance = await db.StockBalances.Join(db.Products,
                        stock => stock.ProductId, item => item.Id, (stock, item) => new { Stock = stock, Product = item })
                    .Where(x => x.Product.TrackingType == "None" && x.Product.IsInventoryItem && x.Product.IsActive)
                    .OrderBy(x => x.Product.Code).Select(x => x.Stock).FirstAsync();
                db.InventoryReservations.Add(new InventoryReservation
                {
                    Number = reservationNumber,
                    ProductId = reservationBalance.ProductId,
                    WarehouseId = reservationBalance.WarehouseId,
                    SourceType = "Manual",
                    SourceNumber = $"DEMO-RSV-{index + 1:0000}",
                    RequestedQuantity = 5 + index,
                    ReservedQuantity = 4 + index,
                    ReleasedQuantity = index == 4 ? 1 : 0,
                    Status = index == 4 ? "PartiallyReleased" : "Active",
                    ExpiresAt = DateTime.UtcNow.AddDays(7 + index)
                });
                reservationBalance.ReservedQuantity += 4 + index - (index == 4 ? 1 : 0);
                reservationBalance.Version++;
            }

            var transferNumber = $"TR{index + 1:00000}";
            var transfer = await db.InventoryTransfers.SingleOrDefaultAsync(
                x => x.Number == transferNumber);
            if (transfer is null)
            {
                transfer = new InventoryTransfer
                {
                    Number = transferNumber,
                    SourceWarehouseId = warehouse.Id,
                    DestinationWarehouseId = warehouses[(index + 1) % warehouses.Count].Id,
                    TransferDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-index)),
                    Status = index switch
                    {
                        0 => "Draft", 1 => "Approved", 2 => "InTransit",
                        3 => "PartiallyReceived", _ => "Received"
                    },
                    Note = $"Demo transfer {index + 1}"
                };
                db.InventoryTransfers.Add(transfer);
                await db.SaveChangesAsync();
            }
            for (var lineNumber = 1; lineNumber <= 3; lineNumber++)
            {
                if (!await db.InventoryTransferLines.AnyAsync(x =>
                        x.InventoryTransferId == transfer.Id &&
                        x.LineNumber == lineNumber))
                {
                    db.InventoryTransferLines.Add(new InventoryTransferLine
                    {
                        InventoryTransferId = transfer.Id,
                        LineNumber = lineNumber,
                        ProductId = inventoryProducts[(index + lineNumber - 1) % inventoryProducts.Length].Id,
                        Uom = "PCS",
                        RequestedQuantity = 5 + lineNumber,
                        ShippedQuantity = index >= 2 ? 5 + lineNumber : 0,
                        ReceivedQuantity = index >= 4 ? 5 + lineNumber : 0
                    });
                }
            }

            var adjustmentNumber = $"ADJ{index + 1:00000}";
            var adjustment = await db.InventoryAdjustments.SingleOrDefaultAsync(
                x => x.Number == adjustmentNumber);
            if (adjustment is null)
            {
                adjustment = new InventoryAdjustment
                {
                    Number = adjustmentNumber,
                    WarehouseId = warehouse.Id,
                    ReasonId = reasons[index].Id,
                    AdjustmentDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-index)),
                    AdjustmentType = reasons[index].AllowedType,
                    Status = index switch
                    {
                        0 => "Draft", 1 => "Submitted", 2 => "Approved",
                        3 => "Posted", _ => "Posted"
                    },
                    Note = $"Demo adjustment {index + 1}"
                };
                db.InventoryAdjustments.Add(adjustment);
                await db.SaveChangesAsync();
            }
            for (var lineNumber = 1; lineNumber <= 3; lineNumber++)
            {
                if (!await db.InventoryAdjustmentLines.AnyAsync(x =>
                        x.InventoryAdjustmentId == adjustment.Id &&
                        x.LineNumber == lineNumber))
                {
                    var lineProduct = inventoryProducts[
                        (index + lineNumber - 1) % inventoryProducts.Length];
                    db.InventoryAdjustmentLines.Add(new InventoryAdjustmentLine
                    {
                        InventoryAdjustmentId = adjustment.Id,
                        LineNumber = lineNumber,
                        ProductId = lineProduct.Id,
                        SystemQuantity = 20 + lineNumber,
                        AdjustedQuantity = 20 + lineNumber + (index % 2 == 0 ? 1 : -1),
                        UnitCost = lineProduct.UnitPrice * 0.7m
                    });
                }
            }

            var countNumber = $"SC{index + 1:00000}";
            var stockCount = await db.InventoryStockCounts.SingleOrDefaultAsync(
                x => x.Number == countNumber);
            if (stockCount is null)
            {
                stockCount = new InventoryStockCount
                {
                    Number = countNumber,
                    WarehouseId = warehouse.Id,
                    CountDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-index)),
                    CountType = index == 0 ? "Full" : "Cycle",
                    FreezePolicy = index % 2 == 0 ? "Snapshot" : "HardFreeze",
                    IsBlindCount = true,
                    Status = index switch
                    {
                        0 => "Draft", 1 => "Prepared", 2 => "Counting",
                        3 => "PendingApproval", _ => "Posted"
                    }
                };
                db.InventoryStockCounts.Add(stockCount);
                await db.SaveChangesAsync();
            }
            for (var lineNumber = 1; lineNumber <= 3; lineNumber++)
            {
                if (!await db.InventoryStockCountLines.AnyAsync(x =>
                        x.InventoryStockCountId == stockCount.Id &&
                        x.LineNumber == lineNumber))
                {
                    db.InventoryStockCountLines.Add(new InventoryStockCountLine
                    {
                        InventoryStockCountId = stockCount.Id,
                        LineNumber = lineNumber,
                        ProductId = inventoryProducts[
                            (index + lineNumber - 1) % inventoryProducts.Length].Id,
                        SystemQuantity = 30 + lineNumber,
                        CountedQuantity = 30 + lineNumber + (lineNumber == 3 ? -1 : 0),
                        RecountNo = lineNumber == 3 ? 1 : 0
                    });
                }
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedTasksAsync(
        ApplicationDbContext db,
        IReadOnlyList<ApplicationUser> users,
        ApplicationUser administrator)
    {
        var groups = new List<AssignmentGroup>();
        for (var index = 0; index < 10; index++)
        {
            var code = $"AG{index + 1:000}";
            var group = await db.AssignmentGroups.SingleOrDefaultAsync(
                x => x.Code == code);
            if (group is null)
            {
                group = new AssignmentGroup
                {
                    Code = code,
                    Name = $"Demo Assignment Group {index + 1}",
                    CreatedBy = administrator.Id
                };
                db.AssignmentGroups.Add(group);
                await db.SaveChangesAsync();
            }
            groups.Add(group);

            for (var memberIndex = 0; memberIndex < 3; memberIndex++)
            {
                var user = users[(index + memberIndex) % users.Count];
                if (!await db.AssignmentGroupMembers.AnyAsync(x =>
                        x.AssignmentGroupId == group.Id &&
                        x.UserId == user.Id &&
                        x.RemovedAt == null))
                {
                    db.AssignmentGroupMembers.Add(new AssignmentGroupMember
                    {
                        AssignmentGroupId = group.Id,
                        UserId = user.Id,
                        AddedBy = administrator.Id
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        for (var index = 0; index < 5; index++)
        {
            var number = $"TSK{index + 1:000000}";
            var task = await db.WorkTasks.SingleOrDefaultAsync(
                x => x.Number == number);
            if (task is null)
            {
                task = new WorkTask
                {
                    Number = number,
                    Title = $"Demo task {index + 1}: review proses ERP",
                    Description =
                        "Task demo otomatis untuk memvalidasi assignment, checklist, komentar, dan notifikasi.",
                    SourceType = index == 0
                        ? TaskSourceTypes.Manual
                        : TaskSourceTypes.System,
                    Resource = index == 0 ? null : PermissionResources.Inventory,
                    EntityId = index == 0 ? null : Guid.NewGuid(),
                    Priority = TaskPriorities.All[index % TaskPriorities.All.Length],
                    Status = index switch
                    {
                        0 => TaskStatuses.ToDo,
                        1 => TaskStatuses.InProgress,
                        2 => TaskStatuses.Overdue,
                        3 => TaskStatuses.Done,
                        _ => TaskStatuses.ToDo
                    },
                    StartAt = DateTime.UtcNow.AddDays(-index),
                    DueAt = index == 2
                        ? DateTime.UtcNow.AddDays(-1)
                        : DateTime.UtcNow.AddDays(index + 1),
                    CompletedAt = index == 3
                        ? DateTime.UtcNow.AddHours(-4)
                        : null,
                    CompletedBy = index == 3
                        ? users[index % users.Count].Id
                        : null,
                    CreatedBy = administrator.Id
                };
                db.WorkTasks.Add(task);
                await db.SaveChangesAsync();
            }

            var group = groups[index];
            for (var detailIndex = 0; detailIndex < 3; detailIndex++)
            {
                var user = users[(index + detailIndex) % users.Count];
                if (!await db.TaskAssignees.AnyAsync(x =>
                        x.TaskId == task.Id &&
                        x.UserId == user.Id &&
                        x.DeactivatedAt == null))
                {
                    db.TaskAssignees.Add(new TaskAssignee
                    {
                        TaskId = task.Id,
                        UserId = user.Id,
                        AssignmentGroupId = group.Id,
                        AssignedBy = administrator.Id,
                        ReadAt = detailIndex == 0
                            ? DateTime.UtcNow.AddHours(-2)
                            : null,
                        StartedAt = index is 1 or 3 && detailIndex == 0
                            ? DateTime.UtcNow.AddHours(-1)
                            : null
                    });
                }

                var sortOrder = detailIndex + 1;
                if (!await db.TaskChecklists.AnyAsync(x =>
                        x.TaskId == task.Id && x.SortOrder == sortOrder))
                {
                    db.TaskChecklists.Add(new TaskChecklist
                    {
                        TaskId = task.Id,
                        SortOrder = sortOrder,
                        Title = $"Checklist demo {sortOrder}",
                        IsRequired = sortOrder <= 2,
                        AssignedUserId = user.Id,
                        DueAt = task.DueAt,
                        CompletedAt = index == 3
                            ? task.CompletedAt
                            : null,
                        CompletedBy = index == 3
                            ? task.CompletedBy
                            : null
                    });
                }

                if (!await db.TaskComments.AnyAsync(x =>
                        x.TaskId == task.Id &&
                        x.Body == $"Komentar demo {sortOrder}"))
                {
                    db.TaskComments.Add(new TaskComment
                    {
                        TaskId = task.Id,
                        CreatedBy = user.Id,
                        Body = $"Komentar demo {sortOrder}",
                        CreatedAt = DateTime.UtcNow.AddMinutes(
                            -(index * 10 + detailIndex))
                    });
                }

                var notificationKey =
                    $"demo-task-assigned:{task.Id}:{user.Id}";
                if (!await db.Notifications.AnyAsync(x =>
                        x.RecipientUserId == user.Id &&
                        x.DeduplicationKey == notificationKey))
                {
                    db.Notifications.Add(new Notification
                    {
                        RecipientUserId = user.Id,
                        EventCode = "TASK_ASSIGNED",
                        Title = "Task demo baru",
                        Message = $"{task.Number} · {task.Title}",
                        Severity = NotificationSeverities.Info,
                        TaskId = task.Id,
                        DeepLink = $"/Tasks/Overview?id={task.Id}",
                        DeduplicationKey = notificationKey
                    });
                }
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedWorkflowApprovalsAsync(
        ApplicationDbContext db,
        IReadOnlyList<Position> positions,
        IReadOnlyList<ApplicationUser> users,
        IReadOnlyList<Quotation> quotations,
        ApplicationUser administrator)
    {
        var definitions = new List<WorkflowDefinition>();
        var versions = new List<WorkflowVersion>();
        for (var index = 0; index < 10; index++)
        {
            var code = $"WF{index + 1:0000}";
            var definition = await db.WorkflowDefinitions.SingleOrDefaultAsync(
                x => x.Code == code);
            if (definition is null)
            {
                definition = new WorkflowDefinition
                {
                    Code = code,
                    Name = $"Demo Quotation Approval {index + 1}",
                    Resource = PermissionResources.Quotation,
                    EventCode = $"DEMO_SUBMIT_{index + 1:00}",
                    Description =
                        "Workflow demo Published dengan safe condition, dynamic approver, dan tiga step.",
                    CreatedBy = administrator.Id,
                    UpdatedBy = administrator.Id
                };
                db.WorkflowDefinitions.Add(definition);
                await db.SaveChangesAsync();
            }
            definitions.Add(definition);

            var version = await db.WorkflowVersions.SingleOrDefaultAsync(x =>
                x.WorkflowDefinitionId == definition.Id &&
                x.VersionNumber == 1);
            if (version is null)
            {
                version = new WorkflowVersion
                {
                    WorkflowDefinitionId = definition.Id,
                    VersionNumber = 1,
                    Status = WorkflowVersionStatuses.Published,
                    MatchConditionJson = "{}",
                    MaterialFieldsJson =
                        "[\"businessPartnerId\",\"currencyId\",\"amount\",\"lines\"]",
                    EffectiveFrom = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    AllowDelegation = true,
                    CreatedBy = administrator.Id,
                    TestedAt = DateTime.UtcNow.AddMinutes(-2),
                    TestedBy = administrator.Id,
                    PublishedAt = DateTime.UtcNow.AddMinutes(-1),
                    PublishedBy = administrator.Id
                };
                db.WorkflowVersions.Add(version);
                await db.SaveChangesAsync();
            }
            versions.Add(version);

            var conditions = new[]
            {
                "{\"field\":\"amount\",\"operator\":\"GreaterThan\",\"value\":50000000}",
                "{\"field\":\"amount\",\"operator\":\"GreaterThan\",\"value\":10000000}",
                "{}"
            };
            for (var stepIndex = 0; stepIndex < 3; stepIndex++)
            {
                var sequence = stepIndex + 1;
                if (!await db.WorkflowSteps.AnyAsync(x =>
                        x.WorkflowVersionId == version.Id &&
                        x.Sequence == sequence))
                {
                    var approver = users[
                        (index % 2 + stepIndex) % users.Count];
                    db.WorkflowSteps.Add(new WorkflowStep
                    {
                        WorkflowVersionId = version.Id,
                        Sequence = sequence,
                        Code = $"STEP{sequence:000}",
                        Name = sequence switch
                        {
                            1 => "High Value Approval",
                            2 => "Manager Approval",
                            _ => "Standard Approval"
                        },
                        ConditionJson = conditions[stepIndex],
                        ApproverType = WorkflowApproverTypes.User,
                        ApproverReference = approver.Id.ToString(),
                        DecisionMethod = WorkflowDecisionMethods.AnyOne,
                        DueMinutes = 1440,
                        ReminderOffsetMinutes = 0,
                        ReminderRepeatMinutes = 1440,
                        EscalationMinutes = 2880,
                        AllowDelegation = true
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        for (var index = 0; index < 5; index++)
        {
            var quotation = quotations[index % quotations.Count];
            var version = versions[index];
            var definition = definitions[index];
            var step = await db.WorkflowSteps
                .Where(x =>
                    x.WorkflowVersionId == version.Id &&
                    x.Sequence == 1)
                .SingleAsync();
            var startKey = $"demo-workflow-start:{index + 1:00}";
            var instance = await db.WorkflowInstances.SingleOrDefaultAsync(x =>
                x.Resource == PermissionResources.Quotation &&
                x.StartIdempotencyKey == startKey);
            if (instance is null)
            {
                var status = index switch
                {
                    3 => WorkflowInstanceStatuses.Approved,
                    4 => WorkflowInstanceStatuses.Rejected,
                    _ => WorkflowInstanceStatuses.Running
                };
                instance = new WorkflowInstance
                {
                    WorkflowVersionId = version.Id,
                    Resource = PermissionResources.Quotation,
                    EntityId = quotation.Id,
                    EventCode = definition.EventCode,
                    DocumentRevisionNo = 1,
                    CycleNumber = 1,
                    Status = status,
                    CurrentStepId = status == WorkflowInstanceStatuses.Running
                        ? step.Id
                        : null,
                    ContextSnapshotJson =
                        $"{{\"documentNumber\":\"{quotation.Number}\",\"requesterName\":\"{administrator.FullName}\",\"summary\":\"Demo approval quotation\",\"amount\":{quotation.GrandTotal},\"dueDate\":\"{DateTime.UtcNow.AddDays(1):O}\"}}",
                    StartIdempotencyKey = startKey,
                    StartedAt = DateTime.UtcNow.AddHours(-(index + 1)),
                    StartedBy = administrator.Id,
                    CompletedAt = status == WorkflowInstanceStatuses.Running
                        ? null
                        : DateTime.UtcNow.AddMinutes(-(index + 1) * 10)
                };
                db.WorkflowInstances.Add(instance);
                await db.SaveChangesAsync();
            }

            var approverIndex = index % 2;
            var approver = users[approverIndex];
            var actingPosition = positions[approverIndex];
            var actions = index switch
            {
                3 => new[]
                {
                    WorkflowActions.Assigned,
                    WorkflowActions.Viewed,
                    WorkflowActions.Approved
                },
                4 => new[]
                {
                    WorkflowActions.Assigned,
                    WorkflowActions.Viewed,
                    WorkflowActions.Rejected
                },
                _ => new[]
                {
                    WorkflowActions.Assigned,
                    WorkflowActions.Viewed,
                    WorkflowActions.Escalated
                }
            };
            for (var actionIndex = 0; actionIndex < actions.Length; actionIndex++)
            {
                var action = actions[actionIndex];
                var key = $"demo:{instance.Id:N}:{actionIndex + 1}";
                if (!await db.ApprovalActions.AnyAsync(x =>
                        x.WorkflowInstanceId == instance.Id &&
                        x.IdempotencyKey == key))
                {
                    db.ApprovalActions.Add(new ApprovalAction
                    {
                        WorkflowInstanceId = instance.Id,
                        WorkflowStepId = step.Id,
                        CycleNumber = 1,
                        AssignedUserId = approver.Id,
                        AssignedPositionId = actingPosition.Id,
                        AssignmentSource =
                            $"Position:{actingPosition.Id}",
                        Action = action,
                        Comment = action is WorkflowActions.Rejected
                            ? "Ditolak sebagai contoh histori demo."
                            : null,
                        ActedBy = action is WorkflowActions.Viewed or
                            WorkflowActions.Approved or
                            WorkflowActions.Rejected
                                ? approver.Id
                                : null,
                        ActingPositionId = action is WorkflowActions.Approved or
                            WorkflowActions.Rejected
                                ? actingPosition.Id
                                : null,
                        IdempotencyKey = key,
                        ActedAt = instance.StartedAt.AddMinutes(actionIndex * 5)
                    });
                }
            }
            if (instance.Status == WorkflowInstanceStatuses.Running)
            {
                var notificationKey =
                    $"demo-approval:{instance.Id}:{approver.Id}";
                if (!await db.Notifications.AnyAsync(x =>
                        x.RecipientUserId == approver.Id &&
                        x.DeduplicationKey == notificationKey))
                {
                    db.Notifications.Add(new Notification
                    {
                        RecipientUserId = approver.Id,
                        EventCode = "APPROVAL_REQUESTED",
                        Title = $"Approval {quotation.Number}",
                        Message =
                            $"{PermissionResources.Quotation} - {quotation.Number} - requester {administrator.FullName} - nilai {quotation.GrandTotal:N2}",
                        Severity = NotificationSeverities.Urgent,
                        Resource = PermissionResources.Quotation,
                        EntityId = quotation.Id,
                        DeepLink = $"/Workflow/Inbox?instanceId={instance.Id}",
                        DeduplicationKey = notificationKey
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        var workflowSequence = await db.CodeSequences.SingleOrDefaultAsync(
            x => x.EntityType == "WORKFLOW");
        if (workflowSequence is not null && workflowSequence.NextNumber < 11)
        {
            workflowSequence.NextNumber = 11;
            workflowSequence.UpdatedAt = DateTime.UtcNow;
            workflowSequence.Version++;
            await db.SaveChangesAsync();
        }
    }

    private static async Task<(decimal Subtotal, decimal Tax)> EnsureQuotationLinesAsync(
        ApplicationDbContext db,
        Quotation quotation,
        IReadOnlyList<Product> products,
        int transactionIndex)
    {
        decimal subtotal = 0;
        decimal taxTotal = 0;
        for (var sequence = 1; sequence <= 3; sequence++)
        {
            var product = products[(transactionIndex + sequence - 1) % products.Count];
            var quantity = sequence + transactionIndex;
            var gross = quantity * product.UnitPrice;
            var discountPercent = sequence == 3
                ? transactionIndex % 2 == 0 ? 12m : 5m
                : 0m;
            var discount = Math.Round(gross * discountPercent / 100m, 2);
            var net = gross - discount;
            var tax = Math.Round(net * 0.11m, 2);
            var uomId = await db.ProductUoms.AsNoTracking()
                .Where(x =>
                    x.ProductId == product.Id &&
                    x.IsActive &&
                    x.IsCurrent &&
                    x.IsSalesUom)
                .OrderByDescending(x => x.IsBaseUom)
                .Select(x => (Guid?)x.UnitOfMeasureId)
                .FirstOrDefaultAsync();
            var line = await db.QuotationLines.SingleOrDefaultAsync(x =>
                x.QuotationId == quotation.Id && x.LineNumber == sequence);
            if (line is null)
            {
                line = new QuotationLine
                {
                    QuotationId = quotation.Id,
                    ProductId = product.Id,
                    UnitOfMeasureId = uomId,
                    LineNumber = sequence,
                    Description = product.Name,
                    Quantity = quantity,
                    BaseUnitPrice = product.UnitPrice,
                    UnitPrice = product.UnitPrice,
                    DiscountPercent = discountPercent,
                    DiscountAmount = discount,
                    DiscountRequiresApproval = discountPercent > 10m,
                    TaxPercent = 11m,
                    TaxAmount = tax,
                    LineTotal = net + tax,
                    IsAlternative = sequence == 3 && transactionIndex % 2 == 0,
                    AlternativeGroupKey = sequence == 3 && transactionIndex % 2 == 0
                        ? $"ALT-{quotation.Number}"
                        : null,
                    AcceptedQuantity = quotation.Status == QuotationStatuses.Accepted
                        ? quantity
                        : 0m
                };
                db.QuotationLines.Add(line);
            }
            else
            {
                line.ProductId = product.Id;
                line.UnitOfMeasureId = uomId;
                line.Description = product.Name;
                line.Quantity = quantity;
                line.BaseUnitPrice = product.UnitPrice;
                line.UnitPrice = product.UnitPrice;
                line.DiscountPercent = discountPercent;
                line.DiscountAmount = discount;
                line.DiscountRequiresApproval = discountPercent > 10m;
                line.TaxPercent = 11m;
                line.TaxAmount = tax;
                line.LineTotal = net + tax;
                line.IsAlternative = sequence == 3 && transactionIndex % 2 == 0;
                line.AlternativeGroupKey = line.IsAlternative
                    ? $"ALT-{quotation.Number}"
                    : null;
                line.AcceptedQuantity = quotation.Status == QuotationStatuses.Accepted
                    ? quantity
                    : 0m;
            }

            subtotal += net;
            taxTotal += tax;
        }

        await db.SaveChangesAsync();
        return (subtotal, taxTotal);
    }

    private static async Task<(decimal Subtotal, decimal Tax)> EnsureSalesOrderLinesAsync(
        ApplicationDbContext db,
        SalesOrder order,
        IReadOnlyList<QuotationLine> sourceLines,
        IReadOnlyList<Warehouse> warehouses,
        int transactionIndex)
    {
        decimal subtotal = 0;
        decimal taxTotal = 0;
        for (var sequence = 1; sequence <= 3; sequence++)
        {
            var sourceLine = sourceLines[(sequence - 1) % sourceLines.Count];
            var acceptedQuantity = sourceLine.AcceptedQuantity > 0
                ? sourceLine.AcceptedQuantity
                : sourceLine.Quantity;
            var baseQuantity = Math.Floor(acceptedQuantity / 5m);
            var remainder = (int)(acceptedQuantity - (baseQuantity * 5m));
            var quantity = baseQuantity + (transactionIndex < remainder ? 1m : 0m);
            if (quantity <= 0)
            {
                quantity = 1m;
            }
            var gross = quantity * sourceLine.BaseUnitPrice;
            var discount = Math.Round(gross * sourceLine.DiscountPercent / 100m, 2);
            var net = gross - discount;
            var tax = Math.Round(net * sourceLine.TaxPercent / 100m, 2);
            var line = await db.SalesOrderLines.SingleOrDefaultAsync(x =>
                x.SalesOrderId == order.Id && x.LineNumber == sequence);
            if (line is null)
            {
                line = new SalesOrderLine
                {
                    SalesOrderId = order.Id,
                    LineNumber = sequence,
                };
                db.SalesOrderLines.Add(line);
            }
            line.QuotationLineId = sourceLine.Id;
            line.ProductId = sourceLine.ProductId;
            line.UnitOfMeasureId = sourceLine.UnitOfMeasureId;
            line.WarehouseId ??= warehouses.First(x => x.BranchId == order.BranchId).Id;
            line.Description = sourceLine.Description;
            line.FulfillmentStatus = transactionIndex switch
            {
                2 => "Reserved",
                3 => "PartiallyFulfilled",
                4 => "Fulfilled",
                _ => "Open"
            };
            line.Quantity = quantity;
            line.BaseUnitPrice = sourceLine.BaseUnitPrice;
            line.UnitPrice = sourceLine.UnitPrice;
            line.DiscountPercent = sourceLine.DiscountPercent;
            line.DiscountAmount = discount;
            line.TaxPercent = sourceLine.TaxPercent;
            line.TaxAmount = tax;
            line.LineTotal = net + tax;
            line.ReservedQuantity = transactionIndex == 2 ? quantity : 0m;
            line.DeliveredQuantity = transactionIndex switch
            {
                3 => Math.Min(quantity, Math.Max(0m, quantity - 0.5m)),
                4 => quantity,
                _ => 0m
            };
            line.InvoicedQuantity = transactionIndex == 4 ? quantity : 0m;
            line.CancelledQuantity = 0m;
            line.Version = line.Version < 1 ? 1 : line.Version;

            subtotal += net;
            taxTotal += tax;
        }

        await db.SaveChangesAsync();
        return (subtotal, taxTotal);
    }

    private static async Task EnsurePermissionsAsync(
        ApplicationDbContext db,
        Guid roleId,
        IReadOnlyCollection<string> resources,
        bool allowWrite)
    {
        var targetResources = resources
            .Append(PermissionResources.Dashboard)
            .Append(PermissionResources.Company)
            .Distinct()
            .ToArray();

        foreach (var resource in targetResources)
        {
            foreach (var action in PermissionActions.All)
            {
                var permission = await db.RolePermissions.SingleOrDefaultAsync(x =>
                    x.RoleId == roleId && x.Resource == resource && x.Action == action);
                var allowed = action == PermissionActions.View ||
                    (allowWrite && action is
                        PermissionActions.Create or
                        PermissionActions.Edit or
                        PermissionActions.Submit or
                        PermissionActions.Approve or
                        PermissionActions.Reject or
                        PermissionActions.RequestRevision or
                        PermissionActions.Return or
                        PermissionActions.Cancel);
                if (permission is null)
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        RoleId = roleId,
                        Resource = resource,
                        Action = action,
                        IsAllowed = allowed
                    });
                }
                else
                {
                    permission.IsAllowed = allowed;
                }
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task ValidateAsync(ApplicationDbContext db)
    {
        var opportunityIds = await db.Opportunities
            .Where(x => x.Number.StartsWith("OPP-2026-"))
            .Select(x => x.Id)
            .ToListAsync();
        var quotationIds = await db.Quotations
            .Where(x => x.Number.StartsWith("QT-2026-"))
            .Select(x => x.Id)
            .ToListAsync();
        var salesOrderIds = await db.SalesOrders
            .Where(x => x.Number.StartsWith("SO-2026-"))
            .Select(x => x.Id)
            .ToListAsync();
        var salesInvoiceIds = await db.SalesInvoices
            .Where(x => x.Number.StartsWith("SI-2026-"))
            .Select(x => x.Id)
            .ToListAsync();
        var journalEntryIds = await db.JournalEntries
            .Where(x => x.Number.StartsWith("GL-2026-"))
            .Select(x => x.Id)
            .ToListAsync();
        var transferIds = await db.InventoryTransfers
            .Where(x => x.Number.StartsWith("TR"))
            .Select(x => x.Id).ToListAsync();
        var adjustmentIds = await db.InventoryAdjustments
            .Where(x => x.Number.StartsWith("ADJ"))
            .Select(x => x.Id).ToListAsync();
        var stockCountIds = await db.InventoryStockCounts
            .Where(x => x.Number.StartsWith("SC"))
            .Select(x => x.Id).ToListAsync();
        var taskIds = await db.WorkTasks
            .Where(x => x.Number.StartsWith("TSK"))
            .Select(x => x.Id).ToListAsync();
        var demoPositionCodes = Enumerable.Range(1, 10)
            .Select(x => $"POS{x:0000}")
            .ToArray();
        var positionIds = await db.Positions
            .Where(x => demoPositionCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoWorkflowCodes = Enumerable.Range(1, 10)
            .Select(x => $"WF{x:0000}")
            .ToArray();
        var workflowDefinitionIds = await db.WorkflowDefinitions
            .Where(x => demoWorkflowCodes.Contains(x.Code))
            .Select(x => x.Id).ToListAsync();
        var workflowVersionIds = await db.WorkflowVersions
            .Where(x => workflowDefinitionIds.Contains(x.WorkflowDefinitionId))
            .Select(x => x.Id).ToListAsync();
        var workflowInstanceIds = await db.WorkflowInstances
            .Where(x => workflowVersionIds.Contains(x.WorkflowVersionId))
            .Select(x => x.Id).ToListAsync();
        var demoSalesPriceListCodes = Enumerable.Range(1, 10)
            .Select(x => $"SPL{x:0000}")
            .ToArray();
        var salesPriceListIds = await db.SalesPriceLists
            .Where(x =>
                demoSalesPriceListCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoPurchasePriceListCodes = Enumerable.Range(1, 10)
            .Select(x => $"PPL{x:0000}")
            .ToArray();
        var purchasePriceListIds = await db.PurchasePriceLists
            .Where(x =>
                demoPurchasePriceListCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var salesPriceListVersionIds = await db.SalesPriceListVersions
            .Where(x => salesPriceListIds.Contains(x.SalesPriceListId))
            .Select(x => x.Id).ToListAsync();
        var purchasePriceListVersionIds = await db.PurchasePriceListVersions
            .Where(x => purchasePriceListIds.Contains(
                x.PurchasePriceListId))
            .Select(x => x.Id).ToListAsync();
        var demoPaymentTermCodes = Enumerable.Range(1, 10)
            .Select(x => $"PTM{x:0000}")
            .ToArray();
        var paymentTermIds = await db.PaymentTerms
            .Where(x => demoPaymentTermCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoBusinessPartnerGroupCodes = Enumerable.Range(1, 5)
            .SelectMany(x => new[] { $"CG{x:0000}", $"SG{x:0000}" })
            .ToArray();
        var businessPartnerGroupIds = await db.BusinessPartnerGroups
            .Where(x =>
                !x.IsDeleted &&
                demoBusinessPartnerGroupCodes.Contains(x.Code))
            .Select(x => x.Id)
            .ToListAsync();
        var demoBusinessPartnerCodes = Enumerable.Range(1, 10)
            .Select(x => $"BP{x:0000}")
            .ToArray();
        var demoBusinessPartnerIds = await db.BusinessPartners
            .Where(x => demoBusinessPartnerCodes.Contains(x.Code))
            .Select(x => x.Id)
            .ToListAsync();
        var demoCustomFieldKeys = new[]
        {
            "marketSegment",
            "commercialPolicy",
            "qualityScore",
            "operatingRegion",
            "temperatureControlled",
            "reviewDate",
            "certifiedAt",
            "regulatorCompany",
            "supportingDocument",
            "externalContract"
        };
        var demoCustomFieldIds = await db.CustomFieldDefinitions
            .Where(x => demoCustomFieldKeys.Contains(x.FieldKey))
            .Select(x => x.Id)
            .ToListAsync();
        var demoHolidayCalendarCodes = Enumerable.Range(1, 10)
            .Select(x => $"HLD{x:0000}")
            .ToArray();
        var holidayCalendarIds = await db.HolidayCalendarEvents
            .Where(x =>
                !x.IsDeleted &&
                demoHolidayCalendarCodes.Contains(x.Code))
            .Select(x => x.Id)
            .ToListAsync();
        var demoPaymentMethodCodes = Enumerable.Range(1, 10)
            .Select(x => $"PM{x:0000}")
            .ToArray();
        var paymentMethodIds = await db.PaymentMethods
            .Where(x =>
                !x.IsDeleted && demoPaymentMethodCodes.Contains(x.Code))
            .Select(x => x.Id)
            .ToListAsync();
        var openItemIds = await db.OpenItems
            .Where(x => x.Number.StartsWith("OI"))
            .Select(x => x.Id)
            .ToListAsync();
        var paymentIds = await db.Payments
            .Where(x => x.Number.StartsWith("PAY"))
            .Select(x => x.Id)
            .ToListAsync();
        var purchaseRequestIds = await db.PurchaseRequests
            .Where(x => x.Number.StartsWith("PRQ"))
            .Select(x => x.Id)
            .ToListAsync();
        var purchaseOrderIds = await db.PurchaseOrders
            .Where(x => x.Number.StartsWith("PO"))
            .Select(x => x.Id)
            .ToListAsync();
        var purchaseReceiptIds = await db.PurchaseReceipts
            .Where(x => x.Number.StartsWith("GR"))
            .Select(x => x.Id)
            .ToListAsync();
        var supplierInvoiceIds = await db.SupplierInvoices
            .Where(x => x.Number.StartsWith("API"))
            .Select(x => x.Id)
            .ToListAsync();
        var demoFinanceAccountCodes = Enumerable.Range(1, 10)
            .Select(x => $"ACC{x:00000}")
            .ToArray();
        var financeAccountIds = await db.FinanceAccounts
            .Where(x => demoFinanceAccountCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoTaxCodes = Enumerable.Range(1, 10)
            .Select(x => $"TAX{x:0000}")
            .ToArray();
        var taxCodeIds = await db.TaxCodes
            .Where(x => demoTaxCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoFiscalYearCodes = Enumerable.Range(1, 10)
            .Select(x => $"FY{x:0000}")
            .ToArray();
        var fiscalYearIds = await db.FiscalYears
            .Where(x => demoFiscalYearCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var fiscalPeriodIds = await db.FiscalPeriods
            .Where(x => fiscalYearIds.Contains(x.FiscalYearId))
            .Select(x => x.Id).ToListAsync();
        var fiscalLockIds = await db.FiscalPeriodModuleLocks
            .Where(x => fiscalPeriodIds.Contains(x.FiscalPeriodId))
            .Select(x => x.Id).ToListAsync();
        var demoReportDefinitionCodes = Enumerable.Range(1, 10)
            .Select(x => $"RPT{x:0000}")
            .ToArray();
        var reportDefinitionIds = await db.ReportDefinitions
            .Where(x =>
                demoReportDefinitionCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoReportSavedViewCodes = Enumerable.Range(1, 10)
            .Select(x => $"RV{x:00000}")
            .ToArray();
        var reportSavedViewIds = await db.ReportSavedViews
            .Where(x =>
                demoReportSavedViewCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoDashboardCodes = Enumerable.Range(1, 10)
            .Select(x => $"DB{x:0000}")
            .ToArray();
        var dashboardIds = await db.Dashboards
            .Where(x => demoDashboardCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var demoReportScheduleCodes = Enumerable.Range(1, 10)
            .Select(x => $"RSC{x:00000}")
            .ToArray();
        var reportScheduleIds = await db.ReportSchedules
            .Where(x =>
                demoReportScheduleCodes.Contains(x.Code) && !x.IsDeleted)
            .Select(x => x.Id).ToListAsync();
        var reportExecutionIds = await db.ReportExecutions
            .Where(x => x.Number.StartsWith("REX"))
            .Select(x => x.Id).ToListAsync();
        var apiClientIds = await db.ApiClients
            .Where(x => x.ClientId.StartsWith("demo-client-"))
            .Select(x => x.Id)
            .ToListAsync();
        var webhookSubscriptionIds = await db.WebhookSubscriptions
            .Where(x => x.Code.StartsWith("WHDEMO"))
            .Select(x => x.Id)
            .ToListAsync();
        var outboxMessageIds = await db.OutboxMessages
            .Where(x => x.EventId.StartsWith("demo-event-"))
            .Select(x => x.Id)
            .ToListAsync();
        var demoServiceCases = await db.ServiceCases.AsNoTracking()
            .Where(x =>
                x.Number.StartsWith("DEMO-CASE-") &&
                !x.IsDeleted)
            .Select(x => new { x.Id, x.Number })
            .ToListAsync();
        var demoServiceCaseIds = demoServiceCases
            .Select(x => x.Id)
            .ToArray();
        var demoWorkOrders = await db.WorkOrders.AsNoTracking()
            .Where(x =>
                demoServiceCaseIds.Contains(x.ServiceCaseId) &&
                x.Number.StartsWith("DEMO-WO-") &&
                !x.IsDeleted)
            .Select(x => new { x.Id, x.ServiceCaseId, x.Number })
            .ToListAsync();
        var demoWorkOrderIds = demoWorkOrders
            .Select(x => x.Id)
            .ToArray();
        var demoServiceAssignments = await db.ServiceAssignments.AsNoTracking()
            .Where(x =>
                demoWorkOrderIds.Contains(x.WorkOrderId) &&
                !x.IsDeleted)
            .Select(x => new { x.Id, x.WorkOrderId })
            .ToListAsync();
        var demoWorkOrderLineItems = await db.WorkOrderLineItems.AsNoTracking()
            .Where(x =>
                demoWorkOrderIds.Contains(x.WorkOrderId) &&
                !x.IsDeleted)
            .Select(x => new { x.Id, x.WorkOrderId })
            .ToListAsync();

        var counts = new Dictionary<string, int>
        {
            ["company"] = await db.Companies.CountAsync(x => !x.IsDeleted),
            ["role"] = await db.Roles.CountAsync(x => !x.IsDeleted),
            ["user"] = await db.Users.CountAsync(x => !x.IsDeleted),
            ["setting"] = await db.SystemSettings.CountAsync(),
            ["branch"] = await db.Branches.CountAsync(),
            ["warehouse"] = await db.Warehouses.CountAsync(),
            ["department"] = await db.Departments.CountAsync(),
            ["currency"] = await db.Currencies.CountAsync(x => !x.IsDeleted),
            ["exchange rate"] = await db.ExchangeRates.CountAsync(),
            ["sales price list"] = salesPriceListIds.Count,
            ["purchase price list"] = purchasePriceListIds.Count,
            ["bank"] = await db.Banks.CountAsync(x => !x.IsDeleted),
            ["payment term"] = paymentTermIds.Count,
            ["finance account"] = financeAccountIds.Count,
            ["finance account subtype"] =
                await db.FinanceAccountSubtypes.CountAsync(),
            ["tax code"] = taxCodeIds.Count,
            ["fiscal year"] = fiscalYearIds.Count,
            ["business partner"] = await db.BusinessPartners.CountAsync(),
            ["business partner group"] = businessPartnerGroupIds.Count,
            ["holiday calendar"] = holidayCalendarIds.Count,
            ["payment method"] = paymentMethodIds.Count,
            ["open item"] = openItemIds.Count,
            ["product"] = await db.Products.CountAsync(),
            ["product category"] = await db.ProductCategories.CountAsync(),
            ["product brand"] = await db.ProductBrands.CountAsync(),
            ["product type"] = await db.ProductTypes.CountAsync(),
            ["uom category"] = await db.UomCategories.CountAsync(),
            ["unit of measure"] = await db.UnitsOfMeasure.CountAsync(),
            ["stock balance"] = await db.StockBalances.CountAsync(),
            ["lot serial"] = await db.StockLotSerials.CountAsync(),
            ["adjustment reason"] = await db.InventoryAdjustmentReasons.CountAsync(),
            ["reorder policy"] = await db.ReorderPolicies.CountAsync(),
            ["opportunity"] = opportunityIds.Count,
            ["quotation"] = quotationIds.Count,
            ["sales order"] = salesOrderIds.Count,
            ["sales invoice"] = salesInvoiceIds.Count,
            ["general journal"] = journalEntryIds.Count,
            ["reservation"] = await db.InventoryReservations.CountAsync(),
            ["inventory transfer"] = transferIds.Count,
            ["inventory adjustment"] = adjustmentIds.Count,
            ["stock count"] = stockCountIds.Count,
            ["payment"] = paymentIds.Count,
            ["purchase request"] = purchaseRequestIds.Count,
            ["purchase order"] = purchaseOrderIds.Count,
            ["purchase receipt"] = purchaseReceiptIds.Count,
            ["supplier invoice"] = supplierInvoiceIds.Count,
            ["task"] = taskIds.Count,
            ["position"] = positionIds.Count,
            ["workflow definition"] = workflowDefinitionIds.Count,
            ["workflow instance"] = workflowInstanceIds.Count,
            ["custom field"] = await db.CustomFieldDefinitions.CountAsync(),
            ["report definition"] = reportDefinitionIds.Count,
            ["report saved view"] = reportSavedViewIds.Count,
            ["dashboard"] = dashboardIds.Count,
            ["report schedule"] = reportScheduleIds.Count,
            ["report execution"] = reportExecutionIds.Count,
            ["api client"] = apiClientIds.Count,
            ["webhook subscription"] = webhookSubscriptionIds.Count,
            ["idempotency key"] = await db.IdempotencyKeys.CountAsync(x =>
                x.Key.StartsWith("demo-idempotency-")),
            ["outbox message"] = outboxMessageIds.Count,
            ["integration log"] = await db.IntegrationLogs.CountAsync(x =>
                x.CorrelationId.StartsWith("demo-integration-log-")),
            ["assignment group"] = await db.AssignmentGroups.CountAsync(
                x => !x.IsDeleted),
            ["opportunity activity"] = await db.OpportunityActivities
                .CountAsync(x => opportunityIds.Contains(x.OpportunityId)),
            ["quotation line"] = await db.QuotationLines
                .CountAsync(x => quotationIds.Contains(x.QuotationId)),
            ["sales order line"] = await db.SalesOrderLines
                .CountAsync(x => salesOrderIds.Contains(x.SalesOrderId)),
            ["sales invoice line"] = await db.SalesInvoiceLines
                .CountAsync(x => salesInvoiceIds.Contains(x.SalesInvoiceId)),
            ["journal entry line"] = await db.JournalEntryLines
                .CountAsync(x => journalEntryIds.Contains(x.JournalEntryId)),
            ["product uom detail"] = await db.ProductUoms.CountAsync(),
            ["product identifier detail"] = await db.ProductIdentifiers.CountAsync(),
            ["product supplier detail"] = await db.ProductSuppliers.CountAsync(),
            ["sales price list version detail"] =
                salesPriceListVersionIds.Count,
            ["purchase price list version detail"] =
                purchasePriceListVersionIds.Count,
            ["sales price list item detail"] =
                await db.SalesPriceListItems.CountAsync(x =>
                    salesPriceListVersionIds.Contains(
                        x.SalesPriceListVersionId)),
            ["purchase price list item detail"] =
                await db.PurchasePriceListItems.CountAsync(x =>
                    purchasePriceListVersionIds.Contains(
                        x.PurchasePriceListVersionId)),
            ["partner bank account detail"] =
                await db.PartnerBankAccounts.CountAsync(x =>
                    !x.IsDeleted),
            ["partner bank primary detail"] =
                await db.PartnerBankAccountPrimaries.CountAsync(),
            ["payment term line detail"] =
                await db.PaymentTermLines.CountAsync(x =>
                    paymentTermIds.Contains(x.PaymentTermId)),
            ["payment allocation detail"] =
                await db.PaymentAllocations.CountAsync(x =>
                    paymentIds.Contains(x.PaymentId)),
            ["payment instrument detail"] =
                await db.PaymentInstruments.CountAsync(x =>
                    paymentIds.Contains(x.PaymentId)),
            ["purchase request line"] =
                await db.PurchaseRequestLines.CountAsync(x =>
                    purchaseRequestIds.Contains(x.PurchaseRequestId)),
            ["purchase order line"] =
                await db.PurchaseOrderLines.CountAsync(x =>
                    purchaseOrderIds.Contains(x.PurchaseOrderId)),
            ["purchase receipt line"] =
                await db.PurchaseReceiptLines.CountAsync(x =>
                    purchaseReceiptIds.Contains(x.PurchaseReceiptId)),
            ["supplier invoice line"] =
                await db.SupplierInvoiceLines.CountAsync(x =>
                    supplierInvoiceIds.Contains(x.SupplierInvoiceId)),
            ["three way match detail"] =
                await db.ThreeWayMatches.CountAsync(x =>
                    supplierInvoiceIds.Contains(x.SupplierInvoiceId)),
            ["finance account approval detail"] =
                await db.FinanceAccountChangeRequests.CountAsync(x =>
                    financeAccountIds.Contains(x.FinanceAccountId)),
            ["tax rate version detail"] =
                await db.TaxRateVersions.CountAsync(x =>
                    taxCodeIds.Contains(x.TaxCodeId)),
            ["fiscal period detail"] = fiscalPeriodIds.Count,
            ["fiscal module lock detail"] = fiscalLockIds.Count,
            ["fiscal reopen detail"] =
                await db.FiscalPeriodReopenRequests.CountAsync(x =>
                    fiscalLockIds.Contains(x.FiscalPeriodModuleLockId)),
            ["fiscal closing checklist detail"] =
                await db.FiscalClosingChecklistItems.CountAsync(x =>
                    fiscalPeriodIds.Contains(x.FiscalPeriodId)),
            ["fiscal posting exception detail"] =
                await db.FiscalPostingExceptions.CountAsync(x =>
                    fiscalPeriodIds.Contains(x.FiscalPeriodId)),
            ["stock ledger detail"] = await db.StockLedgerEntries.CountAsync(),
            ["transfer line"] = await db.InventoryTransferLines
                .CountAsync(x => transferIds.Contains(x.InventoryTransferId)),
            ["adjustment line"] = await db.InventoryAdjustmentLines
                .CountAsync(x => adjustmentIds.Contains(x.InventoryAdjustmentId)),
            ["stock count line"] = await db.InventoryStockCountLines
                .CountAsync(x => stockCountIds.Contains(x.InventoryStockCountId)),
            ["task assignee"] = await db.TaskAssignees
                .CountAsync(x => taskIds.Contains(x.TaskId)),
            ["task checklist"] = await db.TaskChecklists
                .CountAsync(x => taskIds.Contains(x.TaskId)),
            ["task comment"] = await db.TaskComments
                .CountAsync(x => taskIds.Contains(x.TaskId)),
            ["position user detail"] = await db.UserPositions
                .CountAsync(x => positionIds.Contains(x.PositionId)),
            ["workflow step detail"] = await db.WorkflowSteps
                .CountAsync(x => workflowVersionIds.Contains(x.WorkflowVersionId)),
            ["approval action detail"] = await db.ApprovalActions
                .CountAsync(x => workflowInstanceIds.Contains(x.WorkflowInstanceId)),
            ["custom field index detail"] =
                await db.CustomFieldIndexes.CountAsync(),
            ["dashboard widget detail"] =
                await db.DashboardWidgets.CountAsync(x =>
                    dashboardIds.Contains(x.DashboardId)),
            ["report export detail"] =
                await db.ReportExports.CountAsync(x =>
                    reportExecutionIds.Contains(x.ReportExecutionId)),
            ["webhook delivery detail"] =
                await db.WebhookDeliveries.CountAsync(x =>
                    webhookSubscriptionIds.Contains(x.WebhookSubscriptionId) &&
                    outboxMessageIds.Contains(x.OutboxMessageId))
        };

        // Runtime receipts, transport logs and idempotency keys are evidence of
        // actual actions. Configuration seeding must not fabricate them to meet
        // a row-count threshold. Canonical events that exist must prove sources.
        var runtimeEvidenceKeys = new HashSet<string> { "idempotency key", "outbox message", "integration log", "webhook delivery detail" };
        var canonicalEvents = await db.OutboxMessages.AsNoTracking().Where(x => x.EventId.StartsWith("domain-")).ToListAsync();
        foreach (var message in canonicalEvents)
            if (!await DomainIntegrationEventFacts.IsVerifiedAsync(db, message))
                throw new InvalidOperationException("Demo integration event does not match its committed source audit: " + message.EventId);
        var invalid = counts.Where(x => !runtimeEvidenceKeys.Contains(x.Key)).Where(x => x.Key == "company"
                ? x.Value != 1
                : x.Key is "opportunity" or "quotation" or "sales order" or
                    "sales invoice" or
                    "general journal" or
                    "reservation" or "inventory transfer" or
                    "inventory adjustment" or "stock count" or "payment" or
                    "purchase request" or "purchase order" or
                    "purchase receipt" or "supplier invoice" or
                    "report execution" or "idempotency key" or
                    "outbox message" or "integration log" or
                    "task" or
                    "workflow instance"
                    ? x.Value < 5
                    : x.Key.Contains("activity") || x.Key.Contains("line") ||
                      x.Key.Contains("detail")
                        ? x.Value < 15
                        : x.Value < 10)
            .Select(x => $"{x.Key}={x.Value}")
            .ToArray();

        if (invalid.Length > 0)
        {
            throw new InvalidOperationException(
                $"Dataset demo tidak lengkap: {string.Join(", ", invalid)}.");
        }

        var invalidServiceHierarchy = new List<string>();
        if (demoServiceCases.Count != 10)
        {
            invalidServiceHierarchy.Add(
                $"Case={demoServiceCases.Count}, expected=10");
        }
        foreach (var serviceCase in demoServiceCases)
        {
            var count = demoWorkOrders.Count(x =>
                x.ServiceCaseId == serviceCase.Id);
            if (count is < 1 or > 3)
            {
                invalidServiceHierarchy.Add(
                    $"{serviceCase.Number} WorkOrder={count}, expected=1..3");
            }
        }
        foreach (var workOrder in demoWorkOrders)
        {
            var assignmentCount = demoServiceAssignments.Count(x =>
                x.WorkOrderId == workOrder.Id);
            var lineItemCount = demoWorkOrderLineItems.Count(x =>
                x.WorkOrderId == workOrder.Id);
            if (assignmentCount < 1)
            {
                invalidServiceHierarchy.Add(
                    $"{workOrder.Number} Assignment={assignmentCount}, expected>=1");
            }
            if (lineItemCount < 1)
            {
                invalidServiceHierarchy.Add(
                    $"{workOrder.Number} LineItem={lineItemCount}, expected>=1");
            }
        }
        if (invalidServiceHierarchy.Count > 0)
        {
            throw new InvalidOperationException(
                "Dataset demo Service tidak lengkap: " +
                string.Join(", ", invalidServiceHierarchy) + ".");
        }

        var invalidBusinessPartnerGroups =
            await db.BusinessPartnerGroups.AsNoTracking()
                .Where(x =>
                    businessPartnerGroupIds.Contains(x.Id) &&
                    (!x.IsActive ||
                     x.GroupKind == BusinessPartnerGroupKinds.Customer &&
                     (!x.SalesPriceListId.HasValue ||
                      x.PurchasePriceListId.HasValue) ||
                     x.GroupKind == BusinessPartnerGroupKinds.Supplier &&
                     (!x.PurchasePriceListId.HasValue ||
                      x.SalesPriceListId.HasValue) ||
                     x.PaymentTermId == null))
                .Select(x => x.Code)
                .ToListAsync();
        if (invalidBusinessPartnerGroups.Count > 0)
        {
            throw new InvalidOperationException(
                "Business Partner Group demo wajib aktif dan memiliki default komersial valid: " +
                string.Join(", ", invalidBusinessPartnerGroups));
        }

        var invalidBusinessPartnerGroupAssignments =
            await db.BusinessPartners.AsNoTracking()
                .Where(x =>
                    demoBusinessPartnerIds.Contains(x.Id) &&
                    x.IsActive &&
                    (((x.PartnerType == "Customer" ||
                       x.PartnerType == "Both") &&
                      x.CustomerGroupId == null) ||
                     ((x.PartnerType == "Supplier" ||
                       x.PartnerType == "Both") &&
                      x.SupplierGroupId == null)))
                .Select(x => x.Code)
                .ToListAsync();
        if (invalidBusinessPartnerGroupAssignments.Count > 0)
        {
            throw new InvalidOperationException(
                "Business Partner demo wajib memiliki group sesuai tipe: " +
                string.Join(", ", invalidBusinessPartnerGroupAssignments));
        }

        var demoHolidays = await db.HolidayCalendarEvents.AsNoTracking()
            .Where(x => holidayCalendarIds.Contains(x.Id))
            .ToListAsync();
        var branchMap = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .ToDictionaryAsync(x => x.Id);
        var invalidHolidayCalendars = demoHolidays
            .Where(x =>
                !x.IsActive ||
                !HolidayCalendarEventTypes.All.Contains(x.HolidayType) ||
                x.BranchId.HasValue &&
                (!branchMap.TryGetValue(x.BranchId.Value, out var branch) ||
                 branch.CompanyId != x.CompanyId))
            .Select(x => x.Code)
            .ToList();
        var companyHolidayCount = demoHolidays.Count(x => x.BranchId == null);
        var branchHolidayCount = demoHolidays.Count(x => x.BranchId != null);
        if (invalidHolidayCalendars.Count > 0 ||
            companyHolidayCount < 5 ||
            branchHolidayCount < 5)
        {
            throw new InvalidOperationException(
                "Holiday Calendar demo wajib aktif, valid, dan mencakup Company/Branch.");
        }

        var invalidPartnerBankCounts =
            await db.BusinessPartners.AsNoTracking()
                .Where(partner =>
                    demoBusinessPartnerIds.Contains(partner.Id))
                .GroupJoin(
                    db.PartnerBankAccounts.AsNoTracking()
                        .Where(x => !x.IsDeleted),
                    partner => partner.Id,
                    account => account.BusinessPartnerId,
                    (partner, accounts) => new
                    {
                        partner.Code,
                        Count = accounts.Count()
                    })
                .Where(x => x.Count != 3)
                .Select(x => x.Code + "=" + x.Count)
                .ToListAsync();
        if (invalidPartnerBankCounts.Count > 0)
        {
            throw new InvalidOperationException(
                "Setiap Business Partner demo wajib memiliki tepat tiga rekening: " +
                string.Join(", ", invalidPartnerBankCounts));
        }

        var invalidPaymentTerms = await db.PaymentTerms.AsNoTracking()
            .Where(x => paymentTermIds.Contains(x.Id))
            .Select(x => new
            {
                x.Code,
                Count = db.PaymentTermLines.Count(line =>
                    line.PaymentTermId == x.Id),
                Percentage = db.PaymentTermLines
                    .Where(line => line.PaymentTermId == x.Id)
                    .Sum(line => line.Percentage)
            })
            .Where(x =>
                x.Count != 3 ||
                x.Percentage != 100m)
            .Select(x =>
                x.Code + "=" + x.Count + "/" +
                x.Percentage)
            .ToListAsync();
        if (invalidPaymentTerms.Count > 0)
        {
            throw new InvalidOperationException(
                "Setiap Payment Term demo wajib memiliki tepat tiga installment dengan total 100%: " +
                string.Join(", ", invalidPaymentTerms));
        }

        if (await db.FinanceAccountTypes.CountAsync() != 5)
        {
            throw new InvalidOperationException(
                "Dataset demo wajib memiliki tepat lima system Account Type.");
        }
        var invalidFinanceAccounts = await db.FinanceAccounts.AsNoTracking()
            .Where(x => financeAccountIds.Contains(x.Id))
            .Select(x => new
            {
                x.Code,
                ApprovalCount =
                    db.FinanceAccountChangeRequests.Count(request =>
                        request.FinanceAccountId == x.Id &&
                        request.Status ==
                            FinanceAccountApprovalStatuses.Approved)
            })
            .Where(x => x.ApprovalCount != 3)
            .Select(x => x.Code + "=" + x.ApprovalCount)
            .ToListAsync();
        if (invalidFinanceAccounts.Count > 0)
        {
            throw new InvalidOperationException(
                "Setiap Finance Account demo wajib memiliki tepat tiga approval history: " +
                string.Join(", ", invalidFinanceAccounts));
        }

        var invalidTaxCodes = await db.TaxCodes.AsNoTracking()
            .Where(x => taxCodeIds.Contains(x.Id))
            .Select(x => new
            {
                x.Code,
                Count = db.TaxRateVersions.Count(rate =>
                    rate.TaxCodeId == x.Id),
                Published = db.TaxRateVersions.Count(rate =>
                    rate.TaxCodeId == x.Id &&
                    rate.Status == TaxRateStatuses.Published)
            })
            .Where(x => x.Count != 3 || x.Published != 1)
            .Select(x => x.Code + "=" + x.Count + "/" + x.Published)
            .ToListAsync();
        if (invalidTaxCodes.Count > 0)
        {
            throw new InvalidOperationException(
                "Setiap Tax Code demo wajib memiliki tiga rate version dan tepat satu Published: " +
                string.Join(", ", invalidTaxCodes));
        }

        var invalidFiscalYears = await db.FiscalYears.AsNoTracking()
            .Where(x => fiscalYearIds.Contains(x.Id))
            .Select(x => new
            {
                x.Code,
                PeriodCount = db.FiscalPeriods.Count(period =>
                    period.FiscalYearId == x.Id),
                LockCount = db.FiscalPeriodModuleLocks.Count(item =>
                    db.FiscalPeriods.Any(period =>
                        period.FiscalYearId == x.Id &&
                        period.Id == item.FiscalPeriodId))
            })
            .Where(x => x.PeriodCount != 12 || x.LockCount != 48)
            .Select(x => x.Code + "=" + x.PeriodCount + "/" + x.LockCount)
            .ToListAsync();
        if (invalidFiscalYears.Count > 0)
        {
            throw new InvalidOperationException(
                "Setiap Fiscal Year demo wajib memiliki 12 period dan 48 module lock: " +
                string.Join(", ", invalidFiscalYears));
        }

        if (await db.CustomFieldVersions.CountAsync(
                x => demoCustomFieldIds.Contains(x.CustomFieldDefinitionId) &&
                     x.Status == CustomFieldVersionStatuses.Published) != 10 ||
            await db.FieldDefinitions.CountAsync(
                x => !x.IsSystem &&
                     x.CustomFieldDefinitionId != null &&
                     demoCustomFieldIds.Contains(
                         x.CustomFieldDefinitionId.Value)) != 10)
        {
            throw new InvalidOperationException(
                "Dataset demo Custom Field tidak memiliki tepat 10 Published definition/registry.");
        }

        var opportunityActivityParentIds = await db.OpportunityActivities
            .Where(x => opportunityIds.Contains(x.OpportunityId))
            .Select(x => x.OpportunityId)
            .ToListAsync();
        var quotationLineParentIds = await db.QuotationLines
            .Where(x => quotationIds.Contains(x.QuotationId))
            .Select(x => x.QuotationId)
            .ToListAsync();
        var salesOrderLineParentIds = await db.SalesOrderLines
            .Where(x => salesOrderIds.Contains(x.SalesOrderId))
            .Select(x => x.SalesOrderId)
            .ToListAsync();
        var salesInvoiceLineParentIds = await db.SalesInvoiceLines
            .Where(x => salesInvoiceIds.Contains(x.SalesInvoiceId))
            .Select(x => x.SalesInvoiceId)
            .ToListAsync();
        var journalLineParentIds = await db.JournalEntryLines
            .Where(x => journalEntryIds.Contains(x.JournalEntryId))
            .Select(x => x.JournalEntryId)
            .ToListAsync();
        var transferLineParentIds = await db.InventoryTransferLines
            .Where(x => transferIds.Contains(x.InventoryTransferId))
            .Select(x => x.InventoryTransferId).ToListAsync();
        var adjustmentLineParentIds = await db.InventoryAdjustmentLines
            .Where(x => adjustmentIds.Contains(x.InventoryAdjustmentId))
            .Select(x => x.InventoryAdjustmentId).ToListAsync();
        var stockCountLineParentIds = await db.InventoryStockCountLines
            .Where(x => stockCountIds.Contains(x.InventoryStockCountId))
            .Select(x => x.InventoryStockCountId).ToListAsync();
        var taskAssigneeParentIds = await db.TaskAssignees
            .Where(x => taskIds.Contains(x.TaskId))
            .Select(x => x.TaskId).ToListAsync();
        var taskChecklistParentIds = await db.TaskChecklists
            .Where(x => taskIds.Contains(x.TaskId))
            .Select(x => x.TaskId).ToListAsync();
        var taskCommentParentIds = await db.TaskComments
            .Where(x => taskIds.Contains(x.TaskId))
            .Select(x => x.TaskId).ToListAsync();
        var positionUserParentIds = await db.UserPositions
            .Where(x => positionIds.Contains(x.PositionId))
            .Select(x => x.PositionId).ToListAsync();
        var workflowStepParentIds = await db.WorkflowSteps
            .Where(x => workflowVersionIds.Contains(x.WorkflowVersionId))
            .Select(x => x.WorkflowVersionId).ToListAsync();
        var approvalActionParentIds = await db.ApprovalActions
            .Where(x => workflowInstanceIds.Contains(x.WorkflowInstanceId))
            .Select(x => x.WorkflowInstanceId).ToListAsync();
        var salesVersionParentIds = await db.SalesPriceListVersions
            .Where(x => salesPriceListIds.Contains(x.SalesPriceListId))
            .Select(x => x.SalesPriceListId)
            .ToListAsync();
        var purchaseVersionParentIds = await db.PurchasePriceListVersions
            .Where(x => purchasePriceListIds.Contains(
                x.PurchasePriceListId))
            .Select(x => x.PurchasePriceListId)
            .ToListAsync();
        var salesItemParentIds = await db.SalesPriceListItems
            .Where(x => salesPriceListVersionIds.Contains(
                x.SalesPriceListVersionId))
            .Select(x => x.SalesPriceListVersionId)
            .ToListAsync();
        var purchaseItemParentIds = await db.PurchasePriceListItems
            .Where(x => purchasePriceListVersionIds.Contains(
                x.PurchasePriceListVersionId))
            .Select(x => x.PurchasePriceListVersionId)
            .ToListAsync();
        var dashboardWidgetParentIds = await db.DashboardWidgets
            .Where(x => dashboardIds.Contains(x.DashboardId))
            .Select(x => x.DashboardId).ToListAsync();
        var reportExportParentIds = await db.ReportExports
            .Where(x => reportExecutionIds.Contains(x.ReportExecutionId))
            .Select(x => x.ReportExecutionId).ToListAsync();

        var hasIncompleteDetails =
            opportunityIds.Any(id => opportunityActivityParentIds.Count(x => x == id) < 3) ||
            quotationIds.Any(id => quotationLineParentIds.Count(x => x == id) < 3) ||
            salesOrderIds.Any(id => salesOrderLineParentIds.Count(x => x == id) < 3) ||
            salesInvoiceIds.Any(id => salesInvoiceLineParentIds.Count(x => x == id) < 3) ||
            journalEntryIds.Any(id => journalLineParentIds.Count(x => x == id) < 3) ||
            transferIds.Any(id => transferLineParentIds.Count(x => x == id) < 3) ||
            adjustmentIds.Any(id => adjustmentLineParentIds.Count(x => x == id) < 3) ||
            stockCountIds.Any(id => stockCountLineParentIds.Count(x => x == id) < 3) ||
            taskIds.Any(id => taskAssigneeParentIds.Count(x => x == id) < 3) ||
            taskIds.Any(id => taskChecklistParentIds.Count(x => x == id) < 3) ||
            taskIds.Any(id => taskCommentParentIds.Count(x => x == id) < 3) ||
            positionIds.Any(id => positionUserParentIds.Count(x => x == id) < 3) ||
            workflowVersionIds.Any(id =>
                workflowStepParentIds.Count(x => x == id) < 3) ||
            workflowInstanceIds.Any(id =>
                approvalActionParentIds.Count(x => x == id) < 3) ||
            salesPriceListIds.Any(id =>
                salesVersionParentIds.Count(x => x == id) < 3) ||
            purchasePriceListIds.Any(id =>
                purchaseVersionParentIds.Count(x => x == id) < 3) ||
            salesPriceListVersionIds.Any(id =>
                salesItemParentIds.Count(x => x == id) < 3) ||
            purchasePriceListVersionIds.Any(id =>
                purchaseItemParentIds.Count(x => x == id) < 3) ||
            dashboardIds.Any(id =>
                dashboardWidgetParentIds.Count(x => x == id) < 3) ||
            reportExecutionIds.Any(id =>
                reportExportParentIds.Count(x => x == id) < 3);

        if (hasIncompleteDetails)
        {
            throw new InvalidOperationException(
                "Dataset demo tidak lengkap: setiap transaksi wajib memiliki minimal 3 detail.");
        }
    }

    private static void EnsureSuccess(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Gagal {operation}: {string.Join(", ", result.Errors.Select(x => x.Description))}");
        }
    }

    private sealed record DemoRole(
        string Code,
        string Name,
        int Priority,
        IReadOnlyCollection<string> Resources,
        bool AllowWrite);

    private sealed record ProductCatalogSeed(
        IReadOnlyList<ProductCategory> Categories,
        IReadOnlyList<ProductBrand> Brands,
        IReadOnlyList<ProductTypeMaster> Types,
        IReadOnlyList<UnitOfMeasure> Units);

    private sealed record SalesProductUomSeed(
        Product Product,
        ProductUom ProductUom);

    private sealed record FinanceAccountSeed(
        string AccountNumber,
        string Name,
        string BehaviorKey,
        string? ParentAccountNumber,
        bool IsPostable,
        bool IsControlAccount,
        string? SystemAccountKey);

    private sealed record JournalLineSeed(
        Guid AccountId,
        decimal Debit,
        decimal Credit,
        string Description);

    private sealed record PaymentTermLineSeed(
        int SequenceNo,
        decimal Percentage,
        string DueBasis,
        int DueDays,
        int? DayOfMonth,
        string Description);

    private sealed record PurchaseRelationSeed(
        ProductSupplier Relation,
        ProductUom ProductUom);
}
