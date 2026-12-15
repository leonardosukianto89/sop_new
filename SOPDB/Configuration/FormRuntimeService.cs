using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Workflow;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed class FormRuntimeService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IFieldAccessService fieldAccessService,
    FormLayoutValidator validator) : IFormRuntimeService
{
    public async Task<FormPreviewResult> ResolveAsync(
        ClaimsPrincipal principal,
        string resource,
        string context,
        string recordJson,
        CancellationToken cancellationToken = default)
    {
        resource = NormalizeResource(resource);
        context = NormalizeContext(context);
        if (!await permissionChecker.HasPermissionAsync(
                principal, resource, context == FormContexts.Create ? PermissionActions.Create : context == FormContexts.Edit ? PermissionActions.Edit : PermissionActions.View))
        {
            return Failure("View resource tidak diizinkan.");
        }
        var version = await (
            from definition in db.FormDefinitions.AsNoTracking()
            join formVersion in db.FormVersions.AsNoTracking()
                on definition.Id equals formVersion.FormDefinitionId
            where definition.Resource == resource &&
                  definition.IsActive &&
                  (definition.Context == context ||
                   definition.Context == FormContexts.All) &&
                  formVersion.Status == FormVersionStatuses.Published
            orderby definition.Context == context descending,
                formVersion.VersionNumber descending
            select new { definition, formVersion })
            .FirstOrDefaultAsync(cancellationToken);
        if (version is null)
        {
            return Failure(
                $"Form Published {resource}/{context} tidak ditemukan.");
        }
        return await BuildPreviewAsync(
            principal,
            version.definition.Resource,
            context,
            version.formVersion,
            null,
            "Desktop",
            "id-ID",
            recordJson,
            cancellationToken);
    }

    internal async Task<FormPreviewResult> PreviewAsync(
        ClaimsPrincipal principal,
        FormPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var resource = NormalizeResource(request.Resource);
        var context = NormalizeContext(request.Context);
        FormVersion? version;
        if (request.VersionId.HasValue)
        {
            version = await (
                from candidate in db.FormVersions.AsNoTracking()
                join definition in db.FormDefinitions.AsNoTracking()
                    on candidate.FormDefinitionId equals definition.Id
                where candidate.Id == request.VersionId &&
                      definition.Resource == resource
                select candidate)
                .SingleOrDefaultAsync(cancellationToken);
        }
        else
        {
            version = await (
                from definition in db.FormDefinitions.AsNoTracking()
                join candidate in db.FormVersions.AsNoTracking()
                    on definition.Id equals candidate.FormDefinitionId
                where definition.Resource == resource &&
                      (definition.Context == context ||
                       definition.Context == FormContexts.All) &&
                      candidate.Status == FormVersionStatuses.Published
                orderby definition.Context == context descending,
                    candidate.VersionNumber descending
                select candidate)
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (version is null)
        {
            return Failure("Form version untuk preview tidak ditemukan.");
        }
        return await BuildPreviewAsync(
            principal,
            resource,
            context,
            version,
            request.RoleId,
            request.Viewport,
            request.Language,
            request.SampleRecordJson,
            cancellationToken);
    }

    private async Task<FormPreviewResult> BuildPreviewAsync(
        ClaimsPrincipal principal,
        string resource,
        string context,
        FormVersion version,
        Guid? roleId,
        string viewport,
        string language,
        string sampleRecordJson,
        CancellationToken cancellationToken)
    {
        viewport = NormalizeViewport(viewport);
        if (viewport.Length == 0)
        {
            return Failure(
                "Viewport harus Desktop, Tablet, atau Mobile.");
        }
        if (!TryObject(sampleRecordJson, out var sample))
        {
            return Failure("Sample record harus JSON object.");
        }
        var validation = await validator.ValidateAsync(
            resource,
            context,
            version.LayoutJson,
            cancellationToken);
        if (!validation.Succeeded)
        {
            return Failure(string.Join(" ", validation.Errors));
        }
        var access = await LoadAccessAsync(
            principal, resource, roleId, cancellationToken);
        var removed = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);
        var output = new JsonArray();
        var placed = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);
        var componentsById = validation.Components.ToDictionary(
            x => x.Id,
            StringComparer.OrdinalIgnoreCase);
        foreach (var component in validation.Components
                     .OrderBy(x => ComponentDepth(x, componentsById))
                     .ThenBy(x => x.ParentId)
                     .ThenBy(x => x.Order))
        {
            if (component.ParentId is not null &&
                removed.Contains(component.ParentId))
            {
                removed.Add(component.Id);
                continue;
            }
            var condition = SafeConditionEvaluator.Evaluate(
                component.ConditionJson,
                sample.ToJsonString());
            if (!condition.Succeeded || !condition.IsMatch)
            {
                removed.Add(component.Id);
                continue;
            }
            FieldAccessRule? fieldAccess = null;
            if (component.Type == FormComponentTypes.Field)
            {
                if (!access.TryGetValue(
                        component.FieldKey!,
                        out fieldAccess) ||
                    !fieldAccess.FormVisible)
                {
                    removed.Add(component.Id);
                    continue;
                }
                placed.Add(component.FieldKey!);
            }
            if (component.Type == FormComponentTypes.ChildTable)
            {
                var childResource =
                    component.Source["resource"]?.GetValue<string>()?
                        .Trim().ToUpperInvariant() ?? string.Empty;
                if (!await permissionChecker.HasPermissionAsync(
                        principal,
                        childResource,
                        PermissionActions.View))
                {
                    removed.Add(component.Id);
                    continue;
                }
            }

            var effective = component.Source.DeepClone().AsObject();
            effective["effectiveWidth"] = viewport switch
            {
                "Mobile" => 12,
                "Tablet" => component.WidthTablet,
                _ => component.WidthDesktop
            };
            if (fieldAccess is not null)
            {
                effective["effectiveOrder"] =
                    fieldAccess.FormOrder > 0
                        ? fieldAccess.FormOrder
                        : component.Order;
                effective["readOnly"] =
                    context == FormContexts.View ||
                    component.ReadOnlyDisplay ||
                    fieldAccess.IsReadOnly;
                effective["masked"] =
                    fieldAccess.IsSensitive &&
                    !fieldAccess.CanViewUnmasked;
            }
            output.Add(effective);
        }

        var unplaced = access.Values
            .Where(x => x.FormVisible && !placed.Contains(x.FieldKey))
            .OrderBy(x => x.FormOrder)
            .Select(x => x.FieldKey)
            .ToList();
        var warnings = validation.Warnings.ToList();
        if (unplaced.Count > 0)
        {
            warnings.Add(
                $"{unplaced.Count} field visible belum ditempatkan.");
        }
        var result = new JsonObject
        {
            ["versionId"] = version.Id.ToString(),
            ["versionNumber"] = version.VersionNumber,
            ["resource"] = resource,
            ["context"] = context,
            ["viewport"] = viewport,
            ["language"] = string.IsNullOrWhiteSpace(language)
                ? "id-ID"
                : language.Trim(),
            ["components"] = output,
            ["unplacedFields"] = new JsonArray(
                unplaced.Select(
                    x => (JsonNode?)JsonValue.Create(x)).ToArray())
        };
        return new(
            true,
            version.Id,
            result.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = false
            }),
            warnings);
    }

    private static int ComponentDepth(
        FormComponent component,
        IReadOnlyDictionary<string, FormComponent> componentsById)
    {
        var depth = 0;
        var parentId = component.ParentId;
        while (parentId is not null &&
               componentsById.TryGetValue(parentId, out var parent))
        {
            depth++;
            parentId = parent.ParentId;
        }
        return depth;
    }

    private async Task<IReadOnlyDictionary<string, FieldAccessRule>>
        LoadAccessAsync(
            ClaimsPrincipal principal,
            string resource,
            Guid? roleId,
            CancellationToken cancellationToken)
    {
        if (!roleId.HasValue)
        {
            var policy = await fieldAccessService.GetPolicyAsync(
                principal,
                resource,
                cancellationToken: cancellationToken);
            return policy.Rules;
        }
        var role = await db.Roles.AsNoTracking()
            .Where(x => x.Id == roleId && !x.IsDeleted)
            .Select(x => new { x.Id, x.Name })
            .SingleOrDefaultAsync(cancellationToken);
        if (role is null)
        {
            return new Dictionary<string, FieldAccessRule>();
        }
        if (role.Name == "Administrator")
        {
            return await db.FieldDefinitions.AsNoTracking()
                .Where(x => x.Resource == resource && x.IsActive)
                .ToDictionaryAsync(
                    x => x.FieldKey,
                    x => new FieldAccessRule(
                        x.FieldKey,
                        x.SupportsTable,
                        x.DefaultTableOrder,
                        x.SupportsForm,
                        x.DefaultFormOrder,
                        x.DefaultReadOnly,
                        x.IsSensitive,
                        true),
                    StringComparer.Ordinal,
                    cancellationToken);
        }
        return await (
            from field in db.FieldDefinitions.AsNoTracking()
            join fieldAccess in db.RoleFieldAccesses.AsNoTracking()
                on field.Id equals fieldAccess.FieldDefinitionId
            where field.Resource == resource &&
                  field.IsActive &&
                  fieldAccess.RoleId == role.Id
            select new FieldAccessRule(
                field.FieldKey,
                fieldAccess.TableVisible,
                fieldAccess.TableOrder,
                fieldAccess.FormVisible,
                fieldAccess.FormOrder,
                fieldAccess.IsReadOnly,
                field.IsSensitive,
                fieldAccess.CanViewUnmasked))
            .ToDictionaryAsync(
                x => x.FieldKey,
                StringComparer.Ordinal,
                cancellationToken);
    }

    private static bool TryObject(
        string? json,
        out JsonObject value)
    {
        value = new JsonObject();
        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }
        if (json.Length > 256 * 1024)
        {
            return false;
        }
        try
        {
            value = JsonNode.Parse(
                    json,
                    documentOptions: new JsonDocumentOptions
                    {
                        MaxDepth = 16
                    }) as JsonObject
                ?? throw new JsonException();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string NormalizeResource(string value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant();

    private static string NormalizeContext(string value) =>
        FormContexts.Values.FirstOrDefault(x =>
            x.Equals(value, StringComparison.OrdinalIgnoreCase)) ??
        (value ?? string.Empty).Trim();

    private static string NormalizeViewport(string value) =>
        new[] { "Desktop", "Tablet", "Mobile" }
            .FirstOrDefault(x =>
                x.Equals(value, StringComparison.OrdinalIgnoreCase)) ??
        string.Empty;

    private static FormPreviewResult Failure(string error) =>
        new(false, null, "{}", [], error);
}
