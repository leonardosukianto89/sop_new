using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Attachments;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed class CustomFieldRuntimeService(
    ApplicationDbContext db,
    IFieldAccessService fieldAccessService,
    IPermissionChecker permissionChecker) : ICustomFieldRuntimeService
{
    public async Task<CustomFieldValidationResult> ValidateAndIndexAsync(
        ClaimsPrincipal principal,
        string resource,
        Guid entityId,
        string? customDataJson,
        string? existingCustomDataJson,
        bool isRecordActive,
        CancellationToken cancellationToken = default)
    {
        var result = await PrepareMutationAsync(principal, resource, entityId, customDataJson,
            existingCustomDataJson, isRecordActive, PermissionActions.Edit, cancellationToken);
        if (!result.Succeeded) return result;
        try { await db.SaveChangesAsync(cancellationToken); return result; }
        catch (DbUpdateException) { return result with { Succeeded = false, Errors = ["Nilai unique custom field sudah dipakai record aktif lain."] }; }
    }

    public async Task<CustomFieldValidationResult> PrepareMutationAsync(
        ClaimsPrincipal principal, string resource, Guid entityId,
        string? customDataJson, string? existingCustomDataJson, bool isRecordActive,
        string action, CancellationToken cancellationToken = default)
    {
        resource = NormalizeResource(resource);
        if (action is not PermissionActions.Create and not PermissionActions.Edit || !await permissionChecker.HasPermissionAsync(
                principal,
                resource,
                action))
        {
            return Failure("Perubahan custom field tidak diizinkan.");
        }
        if (!TryParseObject(customDataJson, out var input, out var parseError))
        {
            return Failure(parseError!);
        }
        if (!TryParseObject(
                existingCustomDataJson,
                out var existing,
                out _))
        {
            return Failure("Custom data tersimpan tidak valid. Minta administrator melakukan rekonsiliasi.");
        }

        var metadata = await LoadMetadataAsync(
            resource, includeInactive: true, cancellationToken);
        var byKey = metadata.ToDictionary(
            x => x.FieldKey,
            StringComparer.OrdinalIgnoreCase);
        var policy = await fieldAccessService.GetPolicyAsync(
            principal,
            resource,
            cancellationToken: cancellationToken);
        var errors = new List<string>();
        var warnings = new List<string>();
        var submittedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var merged = (JsonObject)existing.DeepClone();

        foreach (var property in input.ToList())
        {
            if (!submittedKeys.Add(property.Key))
            {
                errors.Add("Custom field tidak boleh dikirim dengan key duplikat.");
                continue;
            }
            if (!byKey.TryGetValue(property.Key, out var field))
            {
                errors.Add(
                    "Satu atau lebih custom field tidak terdaftar.");
                continue;
            }
            if (!field.IsActive ||
                field.Status != CustomFieldVersionStatuses.Published)
            {
                var existingValue = FindProperty(existing, field.FieldKey);
                if (!JsonNode.DeepEquals(existingValue, property.Value))
                {
                    errors.Add(
                        "Custom field inactive tidak dapat menerima nilai baru.");
                }
                else
                {
                    warnings.Add(
                        $"{field.Label}: field inactive; nilai lama dipertahankan.");
                }
                continue;
            }
            if (!policy.CanEdit($"custom.{field.FieldKey}"))
            {
                errors.Add(
                    "Satu atau lebih custom field tidak dapat diedit.");
                continue;
            }
            foreach (var oldKey in merged.Select(x => x.Key).Where(x =>
                         x.Equals(field.FieldKey, StringComparison.OrdinalIgnoreCase)).ToList())
                merged.Remove(oldKey);
            merged[field.FieldKey] = field.AllowMultiple && property.Value is JsonArray { Count: 0 }
                ? null : property.Value?.DeepClone();
        }

        // A form or autosave sends only fields available to its actor. Preserve
        // omitted values (including inactive, hidden and legacy fields); an
        // explicit JSON null clears an editable optional field. Defaults apply
        // only when a field has never had a supplied/stored value.
        input = merged;

        foreach (var field in metadata.Where(
                     x => x.IsActive &&
                          x.Status == CustomFieldVersionStatuses.Published))
        {
            var node = FindProperty(input, field.FieldKey);
            if (!input.Any(x => x.Key.Equals(field.FieldKey, StringComparison.OrdinalIgnoreCase)))
            {
                node = await ResolveDefaultAsync(
                    principal, field, cancellationToken);
                if (node is not null)
                {
                    input[field.FieldKey] = node;
                }
            }
            if (node is null || field.IsRequired && (node is JsonValue stringValue && stringValue.TryGetValue<string>(out var text) && string.IsNullOrWhiteSpace(text) ||
                                                    node is JsonArray arrayValue && arrayValue.Count == 0))
            {
                if (field.IsRequired)
                {
                    AddVisibleError(
                        policy,
                        field,
                        errors,
                        "wajib diisi.");
                }
                continue;
            }

            var valueError = ValidateValue(field, node);
            if (valueError is not null)
            {
                AddVisibleError(policy, field, errors, valueError);
                continue;
            }
            if (field.NeedsIndex)
            {
                var indexed = BuildIndex(field, node, isRecordActive);
                if (indexed.Text?.Length > 500 || indexed.Search?.Length > 2000)
                {
                    AddVisibleError(policy, field, errors, "melebihi panjang nilai pencarian yang didukung.");
                    continue;
                }
            }
            if (field.DataType == CustomFieldDataTypes.Reference)
            {
                if (!await ValidateReferenceAsync(
                        principal,
                        field.ReferenceResource!,
                        Guid.Parse(node!.GetValue<string>()),
                        cancellationToken))
                {
                    AddVisibleError(
                        policy,
                        field,
                        errors,
                        "reference tidak tersedia atau tidak diizinkan.");
                }
            }
            else if (field.DataType == CustomFieldDataTypes.Attachment)
            {
                var attachmentIds = AttachmentIds(node);
                if (!await ValidateAttachmentsAsync(
                        field,
                        resource,
                        entityId,
                        attachmentIds,
                        cancellationToken))
                {
                    AddVisibleError(
                        policy,
                        field,
                        errors,
                        "attachment belum clean, terhapus, atau tidak terhubung ke record ini.");
                }
            }
        }

        if (input.ToJsonString().Length > 256 * 1024)
            errors.Add("Custom data maksimum 256 KB.");
        if (errors.Count > 0)
        {
            return new(false, input.ToJsonString(), errors, warnings);
        }

        try
        {
            await SynchronizeIndexesAsync(
                metadata,
                resource,
                entityId,
                input,
                isRecordActive,
                cancellationToken);
        }
        catch (Exception exception)
            when (exception is DbUpdateException or
                CustomFieldUniqueValueException)
        {
            errors.Add(
                "Nilai unique custom field sudah dipakai record aktif lain.");
            return new(false, input.ToJsonString(), errors, warnings);
        }

        return new(
            true,
            input.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = false
            }),
            errors,
            warnings);
    }

    public async Task<string> ProjectReadableAsync(
        ClaimsPrincipal principal,
        string resource,
        string? customDataJson,
        bool tableMode = false,
        CancellationToken cancellationToken = default)
    {
        resource = NormalizeResource(resource);
        if (!TryParseObject(customDataJson, out var input, out _))
        {
            return "{}";
        }
        var metadata = await LoadMetadataAsync(
            resource, includeInactive: true, cancellationToken);
        var policy = await fieldAccessService.GetPolicyAsync(
            principal,
            resource,
            auditUnmasked: true,
            cancellationToken: cancellationToken);
        var output = new JsonObject();
        foreach (var field in metadata)
        {
            var node = FindProperty(input, field.FieldKey);
            if (node is null)
            {
                continue;
            }
            var accessKey = $"custom.{field.FieldKey}";
            if (!policy.Rules.TryGetValue(accessKey, out var access) ||
                tableMode && !access.TableVisible ||
                !tableMode && !access.FormVisible)
            {
                continue;
            }
            if (field.IsSensitive && !access.CanViewUnmasked)
            {
                var raw = node is JsonValue value &&
                          value.TryGetValue<string>(out var text)
                    ? text
                    : node.ToJsonString();
                output[field.FieldKey] =
                    FieldMasker.Mask(accessKey, raw);
            }
            else
            {
                output[field.FieldKey] = node.DeepClone();
            }
        }
        return output.ToJsonString();
    }

    internal async Task SynchronizeIndexesAsync(
        IReadOnlyList<CustomFieldMetadata> metadata,
        string resource,
        Guid entityId,
        JsonObject data,
        bool isRecordActive,
        CancellationToken cancellationToken)
    {
        foreach (var field in metadata.Where(
                     x => x.Status == CustomFieldVersionStatuses.Published &&
                          x.NeedsIndex))
        {
            var existing = await db.CustomFieldIndexes.SingleOrDefaultAsync(
                x => x.CustomFieldDefinitionId == field.DefinitionId &&
                     x.EntityId == entityId,
                cancellationToken);
            var node = FindProperty(data, field.FieldKey);
            if (node is null)
            {
                if (existing is not null)
                {
                    db.CustomFieldIndexes.Remove(existing);
                }
                continue;
            }
            var values = BuildIndex(field, node, isRecordActive);
            var uniqueHash =
                field.IsUnique && isRecordActive
                    ? Hash(values.Canonical)
                    : null;
            if (uniqueHash is not null &&
                await db.CustomFieldIndexes.AsNoTracking().AnyAsync(
                    x => x.CustomFieldDefinitionId ==
                         field.DefinitionId &&
                         x.EntityId != entityId &&
                         x.UniqueValueHash == uniqueHash &&
                         x.IsRecordActive,
                    cancellationToken))
            {
                throw new CustomFieldUniqueValueException();
            }
            if (existing is null)
            {
                existing = new CustomFieldIndex
                {
                    CustomFieldDefinitionId = field.DefinitionId,
                    EntityId = entityId
                };
                db.CustomFieldIndexes.Add(existing);
            }
            existing.CustomFieldVersionId = field.VersionId;
            existing.Resource = resource;
            existing.TextValueNormalized = values.Text;
            existing.NumberValue = values.Number;
            existing.DateValue = values.Date;
            existing.DateTimeValue = values.DateTime;
            existing.BooleanValue = values.Boolean;
            existing.ReferenceValueId = values.Reference;
            existing.SearchValue = values.Search;
            existing.UniqueValueHash = uniqueHash;
            existing.IsRecordActive = isRecordActive;
            existing.UpdatedAt = System.DateTime.UtcNow;
        }
    }

    internal static IndexValues BuildIndex(
        CustomFieldMetadata field,
        JsonNode node,
        bool isRecordActive)
    {
        var values = new IndexValues();
        switch (field.DataType)
        {
            case CustomFieldDataTypes.Text:
            case CustomFieldDataTypes.Select:
            {
                var text = node.GetValue<string>().Trim();
                values.Text = NormalizeText(text);
                values.Search = text;
                values.Canonical = values.Text;
                break;
            }
            case CustomFieldDataTypes.Number:
            {
                var number = node.GetValue<decimal>();
                values.Number = number;
                values.Search = number.ToString(
                    CultureInfo.InvariantCulture);
                values.Canonical = number.ToString(
                    "G29", CultureInfo.InvariantCulture);
                break;
            }
            case CustomFieldDataTypes.Date:
            {
                var date = DateOnly.Parse(
                    node.GetValue<string>(),
                    CultureInfo.InvariantCulture);
                values.Date = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
                values.Search = date.ToString("yyyy-MM-dd");
                values.Canonical = values.Search;
                break;
            }
            case CustomFieldDataTypes.DateTime:
            {
                var dateTime = DateTimeOffset.Parse(
                        node.GetValue<string>(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind)
                    .UtcDateTime;
                values.DateTime = dateTime;
                values.Search = dateTime.ToString("O");
                values.Canonical = values.Search;
                break;
            }
            case CustomFieldDataTypes.Boolean:
            {
                var boolean = node.GetValue<bool>();
                values.Boolean = boolean;
                values.Search = boolean ? "true" : "false";
                values.Canonical = values.Search;
                break;
            }
            case CustomFieldDataTypes.Reference:
            {
                var reference = Guid.Parse(node.GetValue<string>());
                values.Reference = reference;
                values.Search = reference.ToString();
                values.Canonical = values.Search;
                break;
            }
        }
        return values;
    }

    internal async Task<IReadOnlyList<CustomFieldMetadata>> LoadMetadataAsync(
        string resource,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query =
            from definition in db.CustomFieldDefinitions.AsNoTracking()
            join version in db.CustomFieldVersions.AsNoTracking()
                on definition.Id equals version.CustomFieldDefinitionId
            join registry in db.FieldDefinitions.AsNoTracking()
                on definition.Id equals registry.CustomFieldDefinitionId
            where definition.Resource == resource &&
                  (version.Status == CustomFieldVersionStatuses.Published ||
                   includeInactive &&
                   version.Status == CustomFieldVersionStatuses.Inactive)
            select new CustomFieldMetadata(
                definition.Id,
                version.Id,
                version.VersionNumber,
                registry.Id,
                definition.FieldKey,
                definition.DataType,
                definition.IsActive,
                version.Status,
                version.Label,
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
                version.IsSensitive,
                version.IsUnique);
        var versions = await query.ToListAsync(cancellationToken);
        return versions
            .GroupBy(x => x.DefinitionId)
            .Select(x => x
                .OrderByDescending(y =>
                    y.Status == CustomFieldVersionStatuses.Published)
                .ThenByDescending(y => y.VersionNumber)
                .First())
            .ToList();
    }

    internal async Task<JsonNode?> ResolveDefaultAsync(
        ClaimsPrincipal principal,
        CustomFieldMetadata field,
        CancellationToken cancellationToken)
    {
        if (field.DefaultKind == CustomFieldDefaultKinds.None)
        {
            return null;
        }
        if (field.DefaultKind == CustomFieldDefaultKinds.Literal)
        {
            return JsonNode.Parse(field.DefaultValueJson!);
        }
        if (!Guid.TryParse(
                principal.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            return null;
        }
        return field.DefaultKind switch
        {
            CustomFieldDefaultKinds.CurrentDate =>
                JsonValue.Create(DateOnly.FromDateTime(
                    System.DateTime.UtcNow).ToString("yyyy-MM-dd")),
            CustomFieldDefaultKinds.CurrentDateTime =>
                JsonValue.Create(
                    DateTimeOffset.UtcNow.ToString("O")),
            CustomFieldDefaultKinds.CurrentUser =>
                JsonValue.Create(userId.ToString()),
            CustomFieldDefaultKinds.Branch =>
                await db.Users.AsNoTracking()
                    .Where(x => x.Id == userId)
                    .Select(x => x.DefaultBranchId)
                    .SingleAsync(cancellationToken) is { } branchId
                    ? JsonValue.Create(branchId.ToString())
                    : null,
            CustomFieldDefaultKinds.Warehouse =>
                await db.Users.AsNoTracking()
                    .Where(x => x.Id == userId)
                    .Select(x => x.DefaultWarehouseId)
                    .SingleAsync(cancellationToken) is { } warehouseId
                    ? JsonValue.Create(warehouseId.ToString())
                    : null,
            _ => null
        };
    }

    private async Task<bool> ValidateReferenceAsync(
        ClaimsPrincipal principal,
        string resource,
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await permissionChecker.HasPermissionAsync(
                principal,
                resource,
                PermissionActions.View))
        {
            return false;
        }
        return resource switch
        {
            PermissionResources.Company =>
                await db.Companies.AnyAsync(
                    x => x.Id == id && !x.IsDeleted, cancellationToken),
            PermissionResources.Role =>
                await db.Roles.AnyAsync(
                    x => x.Id == id && !x.IsDeleted, cancellationToken),
            PermissionResources.User =>
                await db.Users.AnyAsync(
                    x => x.Id == id && !x.IsDeleted, cancellationToken),
            PermissionResources.Setting =>
                await db.SystemSettings.AnyAsync(
                    x => x.Id == id, cancellationToken),
            PermissionResources.BusinessPartner =>
                await db.BusinessPartners.AnyAsync(
                    x => x.Id == id && x.IsActive, cancellationToken),
            PermissionResources.Product =>
                await db.Products.AnyAsync(
                    x => x.Id == id && x.IsActive, cancellationToken),
            PermissionResources.Branch =>
                await db.Branches.AnyAsync(
                    x => x.Id == id && x.IsActive, cancellationToken),
            PermissionResources.Warehouse =>
                await db.Warehouses.AnyAsync(
                    x => x.Id == id && x.IsActive, cancellationToken),
            PermissionResources.Department =>
                await db.Departments.AnyAsync(
                    x => x.Id == id && x.IsActive, cancellationToken),
            PermissionResources.Currency =>
                await db.Currencies.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.SalesPriceList =>
                await db.SalesPriceLists.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.PurchasePriceList =>
                await db.PurchasePriceLists.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.Bank =>
                await db.Banks.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.PartnerBankAccount =>
                await db.PartnerBankAccounts.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.PaymentTerm =>
                await db.PaymentTerms.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.FinanceAccount =>
                await db.FinanceAccounts.AnyAsync(
                    x => x.Id == id &&
                         x.Status ==
                            SOPMODEL.Entities.MasterData.FinanceAccountStatuses.Active &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.TaxCode =>
                await db.TaxCodes.AnyAsync(
                    x => x.Id == id &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken),
            PermissionResources.Position =>
                await db.Positions.AnyAsync(
                    x => x.Id == id && !x.IsDeleted, cancellationToken),
            PermissionResources.Workflow =>
                await db.WorkflowDefinitions.AnyAsync(
                    x => x.Id == id && x.IsActive, cancellationToken),
            PermissionResources.Opportunity =>
                await db.Opportunities.AnyAsync(
                    x => x.Id == id, cancellationToken),
            PermissionResources.Quotation =>
                await db.Quotations.AnyAsync(
                    x => x.Id == id, cancellationToken),
            PermissionResources.SalesOrder =>
                await db.SalesOrders.AnyAsync(
                    x => x.Id == id, cancellationToken),
            PermissionResources.Task =>
                await db.WorkTasks.AnyAsync(
                    x => x.Id == id, cancellationToken),
            PermissionResources.Inventory =>
                await db.StockBalances.AnyAsync(
                    x => x.Id == id, cancellationToken),
            _ => false
        };
    }

    private async Task<bool> ValidateAttachmentsAsync(
        CustomFieldMetadata field,
        string resource,
        Guid entityId,
        IReadOnlyList<Guid> attachmentIds,
        CancellationToken cancellationToken)
    {
        if (!field.AllowMultiple && attachmentIds.Count > 1)
        {
            return false;
        }
        if (attachmentIds.Count == 0)
        {
            return !field.IsRequired;
        }
        var validCount = await (
            from attachment in db.Attachments.AsNoTracking()
            join attachmentObject in db.AttachmentObjects.AsNoTracking()
                on attachment.AttachmentObjectId equals attachmentObject.Id
            join link in db.AttachmentLinks.AsNoTracking()
                on attachment.Id equals link.AttachmentId
            where attachmentIds.Contains(attachment.Id) &&
                  !attachment.IsDeleted &&
                  attachmentObject.MalwareScanStatus ==
                  MalwareScanStatuses.Clean &&
                  attachmentObject.PurgedAt == null &&
                  link.Resource == resource &&
                  link.EntityId == entityId &&
                  link.FieldDefinitionId == field.RegistryFieldId
            select attachment.Id)
            .Distinct()
            .CountAsync(cancellationToken);
        return validCount == attachmentIds.Distinct().Count();
    }

    private static string? ValidateValue(
        CustomFieldMetadata field,
        JsonNode node)
    {
        try
        {
            switch (field.DataType)
            {
                case CustomFieldDataTypes.Text:
                    if (!node.AsValue().TryGetValue<string>(out _))
                        return "harus berupa teks.";
                    break;
                case CustomFieldDataTypes.Number:
                {
                    if (!node.AsValue().TryGetValue<decimal>(out var number))
                        return "harus berupa decimal.";
                    var parts = decimal.Abs(number)
                        .ToString(CultureInfo.InvariantCulture)
                        .Split('.');
                    var precision = parts.Sum(x => x.Length);
                    var scale = parts.Length == 2 ? parts[1].Length : 0;
                    if (precision > field.NumberPrecision ||
                        scale > field.NumberScale)
                    {
                        return
                            $"melebihi precision {field.NumberPrecision}/scale {field.NumberScale}.";
                    }
                    break;
                }
                case CustomFieldDataTypes.Date:
                    if (!node.AsValue().TryGetValue<string>(out var date) ||
                        !DateOnly.TryParseExact(
                            date,
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out _))
                        return "harus berupa tanggal ISO yyyy-MM-dd.";
                    break;
                case CustomFieldDataTypes.DateTime:
                    if (!node.AsValue().TryGetValue<string>(
                            out var dateTime) ||
                        !IsIsoTimestamp(dateTime))
                        return "harus berupa ISO-8601 dengan offset.";
                    break;
                case CustomFieldDataTypes.Boolean:
                    if (!node.AsValue().TryGetValue<bool>(out _))
                        return "harus berupa boolean.";
                    break;
                case CustomFieldDataTypes.Select:
                {
                    if (!node.AsValue().TryGetValue<string>(
                            out var selected))
                        return "harus berupa option string.";
                    using var options = JsonDocument.Parse(
                        field.OptionsJson);
                    if (!options.RootElement.EnumerateArray().Any(
                            x => x.GetString()?.Equals(
                                selected,
                                StringComparison.OrdinalIgnoreCase) == true))
                        return "bukan option yang tersedia.";
                    break;
                }
                case CustomFieldDataTypes.Reference:
                    if (!node.AsValue().TryGetValue<string>(
                            out var reference) ||
                        !Guid.TryParse(reference, out _))
                        return "harus berupa UUID reference.";
                    break;
                case CustomFieldDataTypes.Attachment:
                {
                    var ids = AttachmentIds(node);
                    if (ids.Count == 0 && field.IsRequired)
                        return "wajib memiliki attachment.";
                    if (ids.Count > 1 && !field.AllowMultiple)
                        return "hanya menerima satu attachment.";
                    break;
                }
                default:
                    return "memiliki data type yang tidak didukung.";
            }
            return null;
        }
        catch (Exception exception)
            when (exception is InvalidOperationException or
                FormatException or JsonException)
        {
            return "memiliki format nilai yang tidak valid.";
        }
    }

    internal static bool IsIsoTimestamp(string? value) => value is { Length: >= 20 and <= 33 } &&
        System.Text.RegularExpressions.Regex.IsMatch(value,
            @"^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]{1,7})?(Z|[+-][0-9]{2}:[0-9]{2})$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant) &&
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static IReadOnlyList<Guid> AttachmentIds(JsonNode node)
    {
        if (node is JsonValue value &&
            value.TryGetValue<string>(out var single) &&
            Guid.TryParse(single, out var id))
        {
            return [id];
        }
        if (node is not JsonArray array)
        {
            return [];
        }
        var values = new List<Guid>();
        foreach (var item in array)
        {
            if (item is JsonValue itemValue &&
                itemValue.TryGetValue<string>(out var text) &&
                Guid.TryParse(text, out id))
            {
                values.Add(id);
            }
            else
            {
                return [];
            }
        }
        return values;
    }

    private static void AddVisibleError(
        FieldAccessPolicy policy,
        CustomFieldMetadata field,
        ICollection<string> errors,
        string detail)
    {
        errors.Add(policy.IsFormVisible($"custom.{field.FieldKey}")
            ? $"{field.Label} {detail}"
            : "Satu atau lebih custom field tidak valid.");
    }

    private static JsonNode? FindProperty(
        JsonObject value,
        string key)
    {
        var pair = value.FirstOrDefault(
            x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        return pair.Key is null ? null : pair.Value;
    }

    private static bool TryParseObject(
        string? json,
        out JsonObject value,
        out string? error)
    {
        value = new JsonObject();
        error = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }
        if (json.Length > 256 * 1024)
        {
            error = "Custom data maksimum 256 KB.";
            return false;
        }
        try
        {
            value = JsonNode.Parse(
                json,
                documentOptions: new JsonDocumentOptions
                {
                    MaxDepth = 16
                }) as JsonObject ?? throw new JsonException();
            _ = value.Count; // Materialize lazy properties, rejecting duplicate JSON keys.
            return true;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            error = "Custom data harus berupa JSON object yang valid.";
            return false;
        }
    }

    private static string Hash(string canonical) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));

    private static string NormalizeText(string value) =>
        value.Trim().ToUpperInvariant();

    private static string NormalizeResource(string resource) =>
        (resource ?? string.Empty).Trim().ToUpperInvariant();

    private static CustomFieldValidationResult Failure(string error) =>
        new(false, "{}", [error], []);

    internal sealed record CustomFieldMetadata(
        Guid DefinitionId,
        Guid VersionId,
        int VersionNumber,
        Guid RegistryFieldId,
        string FieldKey,
        string DataType,
        bool IsActive,
        string Status,
        string Label,
        int? NumberPrecision,
        int? NumberScale,
        string DefaultKind,
        string? DefaultValueJson,
        string OptionsJson,
        string? ReferenceResource,
        bool AllowMultiple,
        bool IsRequired,
        bool IsSortable,
        bool IsFilterable,
        bool IsSearchable,
        bool IsSensitive,
        bool IsUnique)
    {
        public bool NeedsIndex =>
            IsSortable || IsFilterable || IsSearchable || IsUnique;
    }

    internal sealed class IndexValues
    {
        public string? Text { get; set; }
        public decimal? Number { get; set; }
        public System.DateTime? Date { get; set; }
        public System.DateTime? DateTime { get; set; }
        public bool? Boolean { get; set; }
        public Guid? Reference { get; set; }
        public string? Search { get; set; }
        public string Canonical { get; set; } = string.Empty;
    }

    private sealed class CustomFieldUniqueValueException : Exception
    {
    }
}
