using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed partial class CustomFieldConfigurationService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker) : ICustomFieldConfigurationService
{
    public async Task<CustomFieldCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateCustomFieldCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Create))
        {
            return Fail("Permission Create Custom Field diperlukan.");
        }
        var validation = ValidateDefinition(command);
        if (validation is not null)
        {
            return Fail(validation);
        }

        var resource = NormalizeResource(command.Resource);
        var key = command.FieldKey.Trim();
        var normalizedKey = key.ToUpperInvariant();
        if (await db.CustomFieldDefinitions.AnyAsync(
                x => x.Resource == resource &&
                     x.NormalizedFieldKey == normalizedKey,
                cancellationToken))
        {
            return Fail(
                $"Field key '{key}' sudah pernah dipakai pada resource {resource}.");
        }

        var now = DateTime.UtcNow;
        var definition = new CustomFieldDefinition
        {
            Resource = resource,
            FieldKey = key,
            NormalizedFieldKey = normalizedKey,
            DataType = NormalizeDataType(command.DataType),
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        var version = CreateVersion(
            definition.Id,
            1,
            actorId.Value,
            command.Version);
        db.CustomFieldDefinitions.Add(definition);
        db.CustomFieldVersions.Add(version);
        db.AuditLogs.Add(Audit(
            principal,
            "CUSTOM_FIELD_CREATE",
            definition.Id,
            $"Custom Field {resource}.{key} version 1 dibuat sebagai Draft."));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Success(definition, version);
        }
        catch (DbUpdateException)
        {
            return Fail("Field key sudah digunakan atau konfigurasi berubah bersamaan.");
        }
    }

    public async Task<CustomFieldCommandResult> UpdateDraftAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CustomFieldVersionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Fail("Permission Edit Custom Field diperlukan.");
        }
        var loaded = await LoadAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Fail(loaded.Error);
        }
        var (definition, version) = loaded.Value;
        if (version.Status != CustomFieldVersionStatuses.Draft)
        {
            return Fail(
                "Metadata Published/Inactive immutable. Clone menjadi Draft untuk mengubahnya.");
        }
        var validation = ValidateVersion(definition.DataType, command);
        if (validation is not null)
        {
            return Fail(validation);
        }

        Apply(version, command);
        version.TestedAt = null;
        version.TestedBy = null;
        version.TestResultJson = null;
        version.Version++;
        definition.UpdatedAt = DateTime.UtcNow;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "CUSTOM_FIELD_DRAFT_UPDATE",
            definition.Id,
            $"Draft {definition.Resource}.{definition.FieldKey} v{version.VersionNumber} diperbarui."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<CustomFieldCommandResult> TestAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Test))
        {
            return Fail("Permission Test Custom Field diperlukan.");
        }
        var loaded = await LoadAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Fail(loaded.Error);
        }
        var (definition, version) = loaded.Value;
        if (version.Status != CustomFieldVersionStatuses.Draft)
        {
            return Fail("Hanya Draft yang dapat diuji.");
        }
        var validation = ValidateVersion(
            definition.DataType,
            ToCommand(version));
        if (validation is not null)
        {
            return Fail(validation);
        }

        version.TestedAt = DateTime.UtcNow;
        version.TestedBy = actorId.Value;
        version.TestResultJson =
            """{"succeeded":true,"errors":[],"warnings":[]}""";
        version.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "CUSTOM_FIELD_TEST",
            definition.Id,
            $"Custom Field {definition.Resource}.{definition.FieldKey} v{version.VersionNumber} lolos Test."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<CustomFieldCommandResult> PublishAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Publish))
        {
            return Fail("Permission Publish Custom Field diperlukan.");
        }
        var loaded = await LoadAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null)
        {
            return Fail(loaded.Error);
        }
        var (definition, version) = loaded.Value;
        if (version.Status != CustomFieldVersionStatuses.Draft)
        {
            return Fail("Hanya Draft yang dapat dipublish.");
        }
        var validation = ValidateVersion(
            definition.DataType,
            ToCommand(version));
        if (validation is not null)
        {
            return Fail(validation);
        }

        var now = DateTime.UtcNow;
        var published = await db.CustomFieldVersions
            .Where(x =>
                x.CustomFieldDefinitionId == definition.Id &&
                x.Status == CustomFieldVersionStatuses.Published)
            .ToListAsync(cancellationToken);
        foreach (var previous in published)
        {
            previous.Status = CustomFieldVersionStatuses.Inactive;
            previous.InactivatedAt = now;
            previous.InactivatedBy = actorId.Value;
            previous.Version++;
        }

        version.Status = CustomFieldVersionStatuses.Published;
        version.PublishedAt = now;
        version.PublishedBy = actorId.Value;
        version.IndexState = NeedsTypedIndex(version)
            ? CustomFieldIndexStates.Pending
            : CustomFieldIndexStates.NotRequired;
        version.IndexRequestedAt = NeedsTypedIndex(version) ? now : null;
        version.IndexCompletedAt = NeedsTypedIndex(version) ? null : now;
        version.IndexError = null;
        version.Version++;

        definition.HasEverBeenPublished = true;
        definition.IsActive = true;
        definition.UpdatedAt = now;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        await UpsertFieldRegistryAsync(
            definition, version, actorId.Value, cancellationToken);
        db.AuditLogs.Add(Audit(
            principal,
            "CUSTOM_FIELD_PUBLISH",
            definition.Id,
            $"Custom Field {definition.Resource}.{definition.FieldKey} v{version.VersionNumber} dipublish; metadata menjadi immutable."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<CustomFieldCommandResult> CloneDraftAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Fail("Permission Edit Custom Field diperlukan.");
        }
        var source = await db.CustomFieldVersions
            .SingleOrDefaultAsync(
                x => x.Id == sourceVersionId,
                cancellationToken);
        if (source is null)
        {
            return Fail("Version Custom Field tidak ditemukan.");
        }
        var definition = await db.CustomFieldDefinitions
            .SingleAsync(
                x => x.Id == source.CustomFieldDefinitionId,
                cancellationToken);
        if (await db.CustomFieldVersions.AnyAsync(
                x => x.CustomFieldDefinitionId == definition.Id &&
                     x.Status == CustomFieldVersionStatuses.Draft,
                cancellationToken))
        {
            return Fail(
                "Masih ada Draft aktif. Edit Draft tersebut sebelum membuat version baru.");
        }

        var next = await db.CustomFieldVersions
            .Where(x => x.CustomFieldDefinitionId == definition.Id)
            .MaxAsync(x => x.VersionNumber, cancellationToken) + 1;
        var clone = CreateVersion(
            definition.Id,
            next,
            actorId.Value,
            ToCommand(source));
        db.CustomFieldVersions.Add(clone);
        definition.UpdatedAt = DateTime.UtcNow;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "CUSTOM_FIELD_CLONE",
            definition.Id,
            $"Custom Field v{source.VersionNumber} di-clone menjadi Draft v{next}."));
        return await SaveAsync(definition, clone, cancellationToken);
    }

    public async Task<CustomFieldCommandResult> InactivateAsync(
        ClaimsPrincipal principal,
        Guid definitionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit) &&
            !await HasAsync(principal, PermissionActions.Delete))
        {
            return Fail("Permission Edit atau Delete Custom Field diperlukan.");
        }
        var definition = await db.CustomFieldDefinitions
            .SingleOrDefaultAsync(
                x => x.Id == definitionId,
                cancellationToken);
        if (definition is null)
        {
            return Fail("Custom Field tidak ditemukan.");
        }
        if (definition.Version != expectedVersion)
        {
            return Fail(
                "Custom Field telah berubah. Muat ulang sebelum menonaktifkan.");
        }
        if (!definition.IsActive)
        {
            return Fail("Custom Field sudah inactive.");
        }

        var now = DateTime.UtcNow;
        var published = await db.CustomFieldVersions
            .Where(x =>
                x.CustomFieldDefinitionId == definition.Id &&
                x.Status == CustomFieldVersionStatuses.Published)
            .ToListAsync(cancellationToken);
        foreach (var version in published)
        {
            version.Status = CustomFieldVersionStatuses.Inactive;
            version.InactivatedAt = now;
            version.InactivatedBy = actorId.Value;
            version.Version++;
        }
        definition.IsActive = false;
        definition.UpdatedAt = now;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        var registry = await db.FieldDefinitions.SingleOrDefaultAsync(
            x => x.CustomFieldDefinitionId == definition.Id,
            cancellationToken);
        if (registry is not null)
        {
            registry.IsActive = false;
            registry.UpdatedAt = now;
            registry.UpdatedBy = actorId.Value;
            registry.Version++;
        }
        db.AuditLogs.Add(Audit(
            principal,
            "CUSTOM_FIELD_INACTIVATE",
            definition.Id,
            $"Custom Field {definition.Resource}.{definition.FieldKey} dinonaktifkan; histori dan key dipertahankan."));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new(true, definition.Id, published.SingleOrDefault()?.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail("Custom Field berubah bersamaan. Muat ulang.");
        }
    }

    private async Task UpsertFieldRegistryAsync(
        CustomFieldDefinition definition,
        CustomFieldVersion version,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var registry = await db.FieldDefinitions.SingleOrDefaultAsync(
            x => x.CustomFieldDefinitionId == definition.Id,
            cancellationToken);
        if (registry is null)
        {
            var lastOrder = await db.FieldDefinitions
                .Where(x => x.Resource == definition.Resource)
                .Select(x => (int?)x.DefaultFormOrder)
                .MaxAsync(cancellationToken) ?? 0;
            registry = new FieldDefinition
            {
                Resource = definition.Resource,
                FieldKey = $"custom.{definition.FieldKey}",
                CustomFieldDefinitionId = definition.Id,
                IsSystem = false,
                CreatedBy = actorId,
                DefaultTableOrder = lastOrder + 1,
                DefaultFormOrder = lastOrder + 1
            };
            db.FieldDefinitions.Add(registry);
        }
        registry.Name = version.Label;
        registry.DataType = definition.DataType;
        registry.NumberPrecision = version.NumberPrecision;
        registry.NumberScale = version.NumberScale;
        registry.DefaultValue = version.DefaultValueJson;
        registry.DefaultExpression =
            version.DefaultKind == CustomFieldDefaultKinds.Literal
                ? null
                : version.DefaultKind;
        registry.SupportsTable =
            definition.DataType != CustomFieldDataTypes.Attachment;
        registry.SupportsForm = true;
        registry.IsRequiredSystem = version.IsRequired;
        registry.IsSortable = version.IsSortable;
        registry.IsFilterable = version.IsFilterable;
        registry.IsSearchable = version.IsSearchable;
        registry.IsExportable = version.IsExportable;
        registry.IsSensitive = version.IsSensitive;
        registry.IsActive = true;
        registry.DefaultTableVisible = true;
        registry.DefaultFormVisible = true;
        registry.UpdatedAt = DateTime.UtcNow;
        registry.UpdatedBy = actorId;
        registry.Version++;

        var administratorRoleIds = await db.Roles
            .Where(x => !x.IsDeleted && x.Name == "Administrator")
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        foreach (var roleId in administratorRoleIds)
        {
            var access = await db.RoleFieldAccesses.SingleOrDefaultAsync(
                x => x.RoleId == roleId &&
                     x.FieldDefinitionId == registry.Id,
                cancellationToken);
            if (access is null)
            {
                db.RoleFieldAccesses.Add(new RoleFieldAccess
                {
                    RoleId = roleId,
                    FieldDefinitionId = registry.Id,
                    TableVisible = registry.SupportsTable,
                    TableOrder = registry.SupportsTable
                        ? registry.DefaultTableOrder
                        : 0,
                    FormVisible = true,
                    FormOrder = registry.DefaultFormOrder,
                    IsReadOnly = false,
                    CanViewUnmasked = true
                });
            }
        }
    }

    private async Task<(
        (CustomFieldDefinition Definition, CustomFieldVersion Version) Value,
        string? Error)> LoadAsync(
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var version = await db.CustomFieldVersions.SingleOrDefaultAsync(
            x => x.Id == versionId,
            cancellationToken);
        if (version is null)
        {
            return (default, "Version Custom Field tidak ditemukan.");
        }
        if (version.Version != expectedVersion)
        {
            return (default,
                "Version Custom Field telah berubah. Muat ulang sebelum menyimpan.");
        }
        var definition = await db.CustomFieldDefinitions.SingleAsync(
            x => x.Id == version.CustomFieldDefinitionId,
            cancellationToken);
        return ((definition, version), null);
    }

    private async Task<CustomFieldCommandResult> SaveAsync(
        CustomFieldDefinition definition,
        CustomFieldVersion version,
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return Success(definition, version);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail("Konfigurasi berubah bersamaan. Muat ulang.");
        }
        catch (DbUpdateException)
        {
            return Fail(
                "Konfigurasi tidak dapat disimpan karena constraint data.");
        }
    }

    private static CustomFieldVersion CreateVersion(
        Guid definitionId,
        int versionNumber,
        Guid actorId,
        CustomFieldVersionCommand command)
    {
        var result = new CustomFieldVersion
        {
            CustomFieldDefinitionId = definitionId,
            VersionNumber = versionNumber,
            CreatedBy = actorId
        };
        Apply(result, command);
        return result;
    }

    private static void Apply(
        CustomFieldVersion target,
        CustomFieldVersionCommand command)
    {
        target.Label = command.Label.Trim();
        target.Description = Limit(command.Description, 1000);
        target.NumberPrecision = command.NumberPrecision;
        target.NumberScale = command.NumberScale;
        target.DefaultKind = NormalizeDefaultKind(command.DefaultKind);
        target.DefaultValueJson = NormalizeOptionalJson(
            command.DefaultValueJson);
        target.OptionsJson = NormalizeJson(command.OptionsJson, "[]");
        target.ReferenceResource = string.IsNullOrWhiteSpace(
            command.ReferenceResource)
            ? null
            : NormalizeResource(command.ReferenceResource);
        target.AllowMultiple = command.AllowMultiple;
        target.IsRequired = command.IsRequired;
        target.IsSortable = command.IsSortable;
        target.IsFilterable = command.IsFilterable;
        target.IsSearchable = command.IsSearchable;
        target.IsExportable = command.IsExportable;
        target.IsSensitive = command.IsSensitive;
        target.IsUnique = command.IsUnique;
    }

    private static string? ValidateDefinition(
        CreateCustomFieldCommand command)
    {
        var resource = NormalizeResource(command.Resource);
        if (!PermissionResources.All.Contains(resource))
        {
            return "Resource Custom Field tidak terdaftar.";
        }
        var key = command.FieldKey?.Trim() ?? string.Empty;
        if (!FieldKeyPattern().IsMatch(key))
        {
            return
                "Field key harus diawali huruf kecil dan hanya berisi huruf, angka, atau underscore (maksimum 150 karakter).";
        }
        var dataType = NormalizeDataType(command.DataType);
        if (!CustomFieldDataTypes.All.Contains(dataType))
        {
            return "Data type Custom Field tidak didukung.";
        }
        return ValidateVersion(dataType, command.Version);
    }

    private static string? ValidateVersion(
        string dataType,
        CustomFieldVersionCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Label) ||
            command.Label.Trim().Length > 150)
        {
            return "Label wajib diisi dan maksimum 150 karakter.";
        }
        var defaultKind = NormalizeDefaultKind(command.DefaultKind);
        if (!CustomFieldDefaultKinds.All.Contains(defaultKind))
        {
            return "Default kind tidak didukung.";
        }
        if (dataType == CustomFieldDataTypes.Number)
        {
            if (command.NumberPrecision is < 1 or > 38 ||
                command.NumberScale is < 0 ||
                command.NumberScale > command.NumberPrecision)
            {
                return
                    "Number memerlukan precision 1-38 dan scale 0 sampai precision.";
            }
        }
        else if (command.NumberPrecision.HasValue ||
                 command.NumberScale.HasValue)
        {
            return "Precision/scale hanya berlaku untuk Number.";
        }

        if (dataType == CustomFieldDataTypes.Select)
        {
            var optionsError = ValidateOptions(command.OptionsJson);
            if (optionsError is not null)
            {
                return optionsError;
            }
        }
        else if (!TryNormalizeJson(
                     command.OptionsJson,
                     "[]",
                     out var normalizedOptions) ||
                 normalizedOptions != "[]")
        {
            return
                "Options harus berupa JSON array kosong kecuali untuk Select.";
        }

        if (dataType == CustomFieldDataTypes.Reference)
        {
            var reference = NormalizeResource(
                command.ReferenceResource ?? string.Empty);
            if (!PermissionResources.All.Contains(reference))
            {
                return "Reference Resource wajib menunjuk resource terdaftar.";
            }
        }
        else if (!string.IsNullOrWhiteSpace(command.ReferenceResource))
        {
            return "Reference Resource hanya berlaku untuk tipe Reference.";
        }

        if (command.AllowMultiple &&
            dataType != CustomFieldDataTypes.Attachment)
        {
            return "Allow Multiple hanya berlaku untuk Attachment.";
        }
        if (dataType == CustomFieldDataTypes.Attachment &&
            (command.IsSortable ||
             command.IsFilterable ||
             command.IsSearchable ||
             command.IsUnique))
        {
            return
                "Attachment tidak mendukung typed index, sorting, filter, search, atau unique.";
        }
        if (command.IsRequired &&
            defaultKind == CustomFieldDefaultKinds.None)
        {
            return
                "Custom Field required wajib memiliki default karena Role non-Administrator mulai dalam keadaan hidden.";
        }
        var defaultError = ValidateDefault(
            dataType,
            defaultKind,
            command.DefaultValueJson,
            command.ReferenceResource,
            command.OptionsJson);
        return defaultError;
    }

    private static string? ValidateDefault(
        string dataType,
        string defaultKind,
        string? defaultJson,
        string? referenceResource,
        string optionsJson)
    {
        if (defaultKind == CustomFieldDefaultKinds.None)
        {
            return string.IsNullOrWhiteSpace(defaultJson)
                ? null
                : "Default value harus kosong jika Default Kind None.";
        }
        if (defaultKind == CustomFieldDefaultKinds.Literal)
        {
            if (string.IsNullOrWhiteSpace(defaultJson))
            {
                return "Default literal wajib berisi JSON value.";
            }
            try
            {
                using var value = JsonDocument.Parse(defaultJson);
                return ValidateJsonValue(
                    dataType,
                    value.RootElement,
                    optionsJson);
            }
            catch (JsonException)
            {
                return "Default literal bukan JSON yang valid.";
            }
        }
        if (!string.IsNullOrWhiteSpace(defaultJson))
        {
            return "Default value literal harus kosong untuk default dinamis.";
        }
        return defaultKind switch
        {
            CustomFieldDefaultKinds.CurrentDate
                when dataType != CustomFieldDataTypes.Date =>
                "CurrentDate hanya berlaku untuk Date.",
            CustomFieldDefaultKinds.CurrentDateTime
                when dataType != CustomFieldDataTypes.DateTime =>
                "CurrentDateTime hanya berlaku untuk DateTime.",
            CustomFieldDefaultKinds.CurrentUser
                when dataType != CustomFieldDataTypes.Reference ||
                     !NormalizeResource(referenceResource ?? string.Empty)
                         .Equals(PermissionResources.User,
                             StringComparison.Ordinal) =>
                "CurrentUser memerlukan Reference ke USER.",
            CustomFieldDefaultKinds.Branch
                when dataType != CustomFieldDataTypes.Reference ||
                     !NormalizeResource(referenceResource ?? string.Empty)
                         .Equals(PermissionResources.Branch,
                             StringComparison.Ordinal) =>
                "Branch default memerlukan Reference ke BRANCH.",
            CustomFieldDefaultKinds.Warehouse
                when dataType != CustomFieldDataTypes.Reference ||
                     !NormalizeResource(referenceResource ?? string.Empty)
                         .Equals(PermissionResources.Warehouse,
                             StringComparison.Ordinal) =>
                "Warehouse default memerlukan Reference ke WAREHOUSE.",
            _ => null
        };
    }

    private static string? ValidateJsonValue(
        string dataType,
        JsonElement value,
        string optionsJson)
    {
        switch (dataType)
        {
            case CustomFieldDataTypes.Text:
                return value.ValueKind == JsonValueKind.String
                    ? null
                    : "Nilai Text harus berupa JSON string.";
            case CustomFieldDataTypes.Number:
                return value.ValueKind == JsonValueKind.Number &&
                       value.TryGetDecimal(out _)
                    ? null
                    : "Nilai Number harus berupa JSON number decimal.";
            case CustomFieldDataTypes.Date:
                return value.ValueKind == JsonValueKind.String &&
                       DateOnly.TryParseExact(value.GetString(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                           System.Globalization.DateTimeStyles.None, out _)
                    ? null
                    : "Nilai Date harus berupa tanggal ISO.";
            case CustomFieldDataTypes.DateTime:
                return value.ValueKind == JsonValueKind.String &&
                       CustomFieldRuntimeService.IsIsoTimestamp(value.GetString())
                    ? null
                    : "Nilai DateTime harus berupa ISO-8601 dengan offset.";
            case CustomFieldDataTypes.Boolean:
                return value.ValueKind is JsonValueKind.True or
                    JsonValueKind.False
                    ? null
                    : "Nilai Boolean harus true/false.";
            case CustomFieldDataTypes.Select:
            {
                if (value.ValueKind != JsonValueKind.String)
                {
                    return "Nilai Select harus berupa JSON string.";
                }
                using var options = JsonDocument.Parse(
                    NormalizeJson(optionsJson, "[]"));
                return options.RootElement.EnumerateArray().Any(
                    x => x.GetString()?.Equals(
                        value.GetString(),
                        StringComparison.OrdinalIgnoreCase) == true)
                    ? null
                    : "Nilai Select tidak terdapat dalam options.";
            }
            case CustomFieldDataTypes.Reference:
                return value.ValueKind == JsonValueKind.String &&
                       Guid.TryParse(value.GetString(), out _)
                    ? null
                    : "Nilai Reference harus berupa UUID string.";
            case CustomFieldDataTypes.Attachment:
                return ValidateAttachmentValue(value);
            default:
                return "Data type tidak didukung.";
        }
    }

    private static string? ValidateAttachmentValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            return Guid.TryParse(value.GetString(), out _)
                ? null
                : "Attachment harus berupa UUID.";
        }
        if (value.ValueKind != JsonValueKind.Array)
        {
            return "Attachment multiple harus berupa array UUID.";
        }
        return value.EnumerateArray().All(
            x => x.ValueKind == JsonValueKind.String &&
                 Guid.TryParse(x.GetString(), out _))
            ? null
            : "Attachment multiple berisi UUID tidak valid.";
    }

    private static string? ValidateOptions(string? json)
    {
        try
        {
            using var options = JsonDocument.Parse(NormalizeJson(json, "[]"));
            if (options.RootElement.ValueKind != JsonValueKind.Array ||
                options.RootElement.GetArrayLength() == 0 ||
                options.RootElement.GetArrayLength() > 200)
            {
                return "Select memerlukan 1-200 options.";
            }
            var values = options.RootElement.EnumerateArray()
                .Select(x => x.ValueKind == JsonValueKind.String
                    ? x.GetString()?.Trim()
                    : null)
                .ToList();
            if (values.Any(string.IsNullOrWhiteSpace) ||
                values.Any(x => x!.Length > 200) ||
                values.Distinct(StringComparer.OrdinalIgnoreCase).Count() !=
                values.Count)
            {
                return
                    "Options Select harus string unik, tidak kosong, maksimum 200 karakter.";
            }
            return null;
        }
        catch (JsonException)
        {
            return "Options Select bukan JSON array yang valid.";
        }
    }

    private Task<bool> HasAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.CustomField,
            action);

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        Guid definitionId,
        string summary) =>
        new()
        {
            ActorUserId = UserId(principal),
            ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
            Action = action,
            Resource = PermissionResources.CustomField,
            EntityId = definitionId.ToString(),
            Summary = summary
        };

    private static CustomFieldVersionCommand ToCommand(
        CustomFieldVersion version) =>
        new(
            version.Label,
            version.Description,
            version.NumberPrecision,
            version.NumberScale,
            version.DefaultKind,
            version.DefaultValueJson,
            version.OptionsJson,
            version.ReferenceResource,
            version.AllowMultiple,
            version.IsRequired,
            version.IsSortable,
            version.IsFilterable,
            version.IsSearchable,
            version.IsExportable,
            version.IsSensitive,
            version.IsUnique);

    private static bool NeedsTypedIndex(CustomFieldVersion version) =>
        version.IsSortable ||
        version.IsFilterable ||
        version.IsSearchable ||
        version.IsUnique;

    private static string NormalizeResource(string value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant();

    private static string NormalizeDataType(string value) =>
        CustomFieldDataTypes.All.FirstOrDefault(
            x => x.Equals(value?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? (value ?? string.Empty).Trim();

    private static string NormalizeDefaultKind(string value) =>
        CustomFieldDefaultKinds.All.FirstOrDefault(
            x => x.Equals(value?.Trim(), StringComparison.OrdinalIgnoreCase))
        ?? (value ?? string.Empty).Trim();

    private static string NormalizeJson(string? json, string fallback)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return fallback;
        }
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetRawText();
    }

    private static bool TryNormalizeJson(
        string? json,
        string fallback,
        out string normalized)
    {
        try
        {
            normalized = NormalizeJson(json, fallback);
            return true;
        }
        catch (JsonException)
        {
            normalized = fallback;
            return false;
        }
    }

    private static string? NormalizeOptionalJson(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? null
            : NormalizeJson(json, "null");

    private static string? Limit(string? value, int maximum)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }
        return trimmed.Length <= maximum
            ? trimmed
            : trimmed[..maximum];
    }

    private static CustomFieldCommandResult Success(
        CustomFieldDefinition definition,
        CustomFieldVersion version) =>
        new(true, definition.Id, version.Id);

    private static CustomFieldCommandResult Fail(string error) =>
        CustomFieldCommandResult.Fail(error);

    [GeneratedRegex("^[a-z][A-Za-z0-9_]{0,149}$")]
    private static partial Regex FieldKeyPattern();
}
