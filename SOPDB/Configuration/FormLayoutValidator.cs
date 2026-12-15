using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Workflow;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed partial class FormLayoutValidator(
    ApplicationDbContext db)
{
    private const int MaximumLayoutLength = 512 * 1024;
    private const int MaximumComponents = 500;

    public async Task<FormLayoutValidation> ValidateAsync(
        string resource,
        string context,
        string? layoutJson,
        CancellationToken cancellationToken = default)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        resource = resource.Trim().ToUpperInvariant();
        context = NormalizeContext(context);
        if (!PermissionResources.All.Contains(resource))
        {
            errors.Add("Resource form tidak terdaftar.");
        }
        if (!FormContexts.Values.Contains(context))
        {
            errors.Add("Context form harus All/Create/Edit/View.");
        }
        if (string.IsNullOrWhiteSpace(layoutJson) ||
            layoutJson.Length > MaximumLayoutLength)
        {
            errors.Add(
                $"Layout wajib diisi dan maksimum {MaximumLayoutLength} karakter.");
            return new(false, """{"components":[]}""", errors, warnings, []);
        }

        JsonObject layout;
        JsonArray componentsNode;
        try
        {
            layout = JsonNode.Parse(
                    layoutJson,
                    documentOptions: new JsonDocumentOptions
                    {
                        MaxDepth = 32
                    }) as JsonObject
                ?? throw new JsonException();
            componentsNode = layout["components"] as JsonArray
                ?? throw new JsonException();
        }
        catch (JsonException)
        {
            errors.Add(
                "Layout harus berupa JSON object dengan array components.");
            return new(false, """{"components":[]}""", errors, warnings, []);
        }
        if (componentsNode.Count == 0 ||
            componentsNode.Count > MaximumComponents)
        {
            errors.Add(
                $"Layout memerlukan 1-{MaximumComponents} components.");
        }

        var availableFields = await db.FieldDefinitions.AsNoTracking()
            .Where(x =>
                x.Resource == resource &&
                x.IsActive &&
                x.SupportsForm)
            .ToListAsync(cancellationToken);
        var fieldByKey = availableFields.ToDictionary(
            x => x.FieldKey,
            StringComparer.OrdinalIgnoreCase);
        var components = new List<FormComponent>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in componentsNode)
        {
            if (node is not JsonObject component)
            {
                errors.Add("Setiap component harus berupa JSON object.");
                continue;
            }
            var id = Text(component, "id");
            var type = NormalizeComponentType(Text(component, "type"));
            var parentId = OptionalText(component, "parentId");
            var title = OptionalText(component, "title");
            var fieldKey = OptionalText(component, "fieldKey");
            var order = Integer(component, "order", 0);
            var desktop = Integer(component, "widthDesktop", 12);
            var tablet = Integer(component, "widthTablet", 12);
            var readOnlyDisplay = Boolean(
                component, "readOnlyDisplay", false);
            if (!ComponentIdPattern().IsMatch(id) || !ids.Add(id))
            {
                errors.Add(
                    "Component id wajib unik dan hanya berisi huruf, angka, underscore, atau dash.");
            }
            if (!FormComponentTypes.All.Contains(type))
            {
                errors.Add($"Component {id}: type tidak didukung.");
            }
            if (order < 0)
            {
                errors.Add($"Component {id}: order tidak boleh negatif.");
            }
            if (desktop is < 1 or > 12 || tablet is < 1 or > 12)
            {
                errors.Add(
                    $"Component {id}: width desktop/tablet harus 1-12.");
            }
            if (type == FormComponentTypes.Field)
            {
                if (string.IsNullOrWhiteSpace(fieldKey) ||
                    !fieldByKey.ContainsKey(fieldKey))
                {
                    errors.Add(
                        $"Component {id}: field tidak aktif/tidak terdaftar.");
                }
            }
            if (type == FormComponentTypes.ChildTable)
            {
                var childResource = NormalizeResource(
                    OptionalText(component, "resource"));
                if (!PermissionResources.All.Contains(childResource))
                {
                    errors.Add(
                        $"Component {id}: child-table resource tidak terdaftar.");
                }
            }
            var condition = component["condition"]?.ToJsonString() ?? "{}";
            var conditionValidation = SafeConditionEvaluator.Validate(
                condition);
            if (!conditionValidation.IsValid)
            {
                errors.Add(
                    $"Component {id}: condition tidak valid: {conditionValidation.Error}");
            }
            components.Add(new FormComponent(
                id,
                type,
                parentId,
                title,
                fieldKey,
                order,
                desktop,
                tablet,
                readOnlyDisplay,
                condition,
                component));
        }

        ValidateHierarchy(components, errors);
        ValidatePlacement(components, errors);
        ValidateStandardOrder(resource, components, errors);
        ValidateConditionalDependencies(components, errors);
        await ValidateRequiredFieldsAsync(
            resource,
            components,
            availableFields,
            errors,
            cancellationToken);

        var placed = components
            .Where(x => x.Type == FormComponentTypes.Field)
            .Select(x => x.FieldKey!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unplaced = availableFields
            .Where(x => !placed.Contains(x.FieldKey))
            .Select(x => x.FieldKey)
            .OrderBy(x => x)
            .ToList();
        if (unplaced.Count > 0)
        {
            warnings.Add(
                $"{unplaced.Count} field tersedia di Unplaced Fields.");
        }
        var normalized = layout.ToJsonString(
            new JsonSerializerOptions { WriteIndented = false });
        return new(
            errors.Count == 0,
            normalized,
            errors,
            warnings,
            components);
    }

    private async Task ValidateRequiredFieldsAsync(
        string resource,
        IReadOnlyList<FormComponent> components,
        IReadOnlyList<FieldDefinition> fields,
        ICollection<string> errors,
        CancellationToken cancellationToken)
    {
        var placed = components
            .Where(x => x.Type == FormComponentTypes.Field)
            .GroupBy(x => x.FieldKey!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                x => x.Key,
                x => x.ToList(),
                StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields.Where(x => x.IsRequiredSystem))
        {
            var hasDefault =
                !string.IsNullOrWhiteSpace(field.DefaultValue) ||
                !string.IsNullOrWhiteSpace(field.DefaultExpression);
            if (!placed.TryGetValue(field.FieldKey, out var componentList))
            {
                if (!hasDefault)
                {
                    errors.Add(
                        $"Required field {field.FieldKey} tidak ditempatkan dan tidak memiliki default.");
                }
                continue;
            }
            if (componentList.Any(x => x.ConditionJson != "{}") &&
                !hasDefault)
            {
                errors.Add(
                    $"Required field {field.FieldKey} dapat hidden oleh condition tetapi tidak memiliki default.");
            }
        }

        var roleIdsWithView = await db.RolePermissions.AsNoTracking()
            .Where(x =>
                x.Resource == resource &&
                x.Action == PermissionActions.View &&
                x.IsAllowed && db.Roles.Any(role => role.Id == x.RoleId && !role.IsDeleted))
            .Select(x => x.RoleId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var requiredWithoutDefault = fields
            .Where(x =>
                x.IsRequiredSystem &&
                string.IsNullOrWhiteSpace(x.DefaultValue) &&
                string.IsNullOrWhiteSpace(x.DefaultExpression))
            .Select(x => x.Id)
            .ToHashSet();
        if (requiredWithoutDefault.Count == 0 ||
            roleIdsWithView.Count == 0)
        {
            return;
        }
        var visible = await db.RoleFieldAccesses.AsNoTracking()
            .Where(x =>
                roleIdsWithView.Contains(x.RoleId) &&
                requiredWithoutDefault.Contains(x.FieldDefinitionId) &&
                x.FormVisible)
            .Select(x => new { x.RoleId, x.FieldDefinitionId })
            .ToListAsync(cancellationToken);
        foreach (var roleId in roleIdsWithView)
        {
            foreach (var fieldId in requiredWithoutDefault)
            {
                if (!visible.Any(x =>
                        x.RoleId == roleId &&
                        x.FieldDefinitionId == fieldId))
                {
                    errors.Add(
                        "Required field tanpa default hidden pada satu atau lebih Role yang memiliki View resource.");
                    return;
                }
            }
        }
    }

    private static void ValidateHierarchy(
        IReadOnlyList<FormComponent> components,
        ICollection<string> errors)
    {
        var byId = components.ToDictionary(
            x => x.Id,
            StringComparer.OrdinalIgnoreCase);
        foreach (var component in components)
        {
            if (component.ParentId is not null &&
                !byId.ContainsKey(component.ParentId))
            {
                errors.Add(
                    $"Component {component.Id}: parent {component.ParentId} tidak ditemukan.");
            }
        }
        foreach (var component in components)
        {
            var visited = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var current = component;
            while (current.ParentId is not null &&
                   byId.TryGetValue(current.ParentId, out var parent))
            {
                if (!visited.Add(parent.Id))
                {
                    errors.Add(
                        $"Hierarchy component memiliki cycle pada {component.Id}.");
                    break;
                }
                current = parent;
            }
        }
    }

    private static void ValidatePlacement(
        IReadOnlyList<FormComponent> components,
        ICollection<string> errors)
    {
        foreach (var group in components
                     .Where(x => x.Type == FormComponentTypes.Field)
                     .GroupBy(
                         x => x.FieldKey!,
                         StringComparer.OrdinalIgnoreCase))
        {
            if (group.Count() <= 1)
            {
                continue;
            }
            if (group.Count(x => !x.ReadOnlyDisplay) > 1 ||
                group.All(x => !x.ReadOnlyDisplay))
            {
                errors.Add(
                    $"Field {group.Key} ditempatkan lebih dari sekali tanpa display read-only.");
            }
        }
    }

    private static void ValidateStandardOrder(
        string resource,
        IReadOnlyList<FormComponent> components,
        ICollection<string> errors)
    {
        var topLevel = components
            .Where(x => x.ParentId is null &&
                        x.Type is FormComponentTypes.Tab or
                            FormComponentTypes.Section)
            .OrderBy(x => x.Order)
            .ToList();
        if (topLevel.Count == 0 ||
            !string.Equals(
                topLevel[0].Title,
                "Overview",
                StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                "Tab/section pertama wajib bernama Overview.");
        }
        if ((resource is PermissionResources.Quotation or
                PermissionResources.SalesOrder) &&
            (topLevel.Count < 2 ||
             !string.Equals(
                 topLevel[1].Title,
                 "Item",
                 StringComparison.OrdinalIgnoreCase)))
        {
            errors.Add(
                "Form transaksi line-based wajib memiliki tab kedua bernama Item.");
        }
        if (components.Count(x =>
                x.Type == FormComponentTypes.ActionArea) > 1)
        {
            errors.Add("Layout hanya boleh memiliki satu action area.");
        }
    }

    private static void ValidateConditionalDependencies(
        IReadOnlyList<FormComponent> components,
        ICollection<string> errors)
    {
        var fields = components
            .Where(x => x.Type == FormComponentTypes.Field)
            .GroupBy(x => x.FieldKey!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                x => x.Key,
                x => x.First(),
                StringComparer.OrdinalIgnoreCase);
        var graph = fields.Keys.ToDictionary(
            x => x,
            _ => new HashSet<string>(
                StringComparer.OrdinalIgnoreCase),
            StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields.Values)
        {
            foreach (var dependency in ConditionFields(
                         field.ConditionJson))
            {
                if (fields.ContainsKey(dependency))
                {
                    graph[field.FieldKey!].Add(dependency);
                }
            }
        }
        var visiting = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);
        bool HasCycle(string node)
        {
            if (visiting.Contains(node)) return true;
            if (!visited.Add(node)) return false;
            visiting.Add(node);
            foreach (var child in graph[node])
            {
                if (HasCycle(child)) return true;
            }
            visiting.Remove(node);
            return false;
        }
        if (graph.Keys.Any(HasCycle))
        {
            errors.Add("Conditional field dependency memiliki cycle.");
        }
    }

    private static IEnumerable<string> ConditionFields(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Walk(document.RootElement).Distinct(
            StringComparer.OrdinalIgnoreCase).ToList();

        static IEnumerable<string> Walk(JsonElement node)
        {
            if (node.ValueKind == JsonValueKind.Object)
            {
                if (node.TryGetProperty("field", out var field) &&
                    field.ValueKind == JsonValueKind.String)
                {
                    yield return field.GetString()!;
                }
                foreach (var property in node.EnumerateObject())
                {
                    foreach (var item in Walk(property.Value))
                    {
                        yield return item;
                    }
                }
            }
            else if (node.ValueKind == JsonValueKind.Array)
            {
                foreach (var child in node.EnumerateArray())
                {
                    foreach (var item in Walk(child))
                    {
                        yield return item;
                    }
                }
            }
        }
    }

    private static string Text(JsonObject node, string key) =>
        OptionalText(node, key) ?? string.Empty;

    private static string? OptionalText(
        JsonObject node,
        string key) =>
        node[key] is JsonValue value &&
        value.TryGetValue<string>(out var text) &&
        !string.IsNullOrWhiteSpace(text)
            ? text.Trim()
            : null;

    private static int Integer(
        JsonObject node,
        string key,
        int fallback) =>
        node[key] is JsonValue value &&
        value.TryGetValue<int>(out var number)
            ? number
            : fallback;

    private static bool Boolean(
        JsonObject node,
        string key,
        bool fallback) =>
        node[key] is JsonValue value &&
        value.TryGetValue<bool>(out var flag)
            ? flag
            : fallback;

    private static string NormalizeComponentType(string type) =>
        FormComponentTypes.All.FirstOrDefault(x =>
            x.Equals(type, StringComparison.OrdinalIgnoreCase)) ?? type;

    private static string NormalizeContext(string context) =>
        FormContexts.Values.FirstOrDefault(x =>
            x.Equals(context, StringComparison.OrdinalIgnoreCase)) ??
        context.Trim();

    private static string NormalizeResource(string? resource) =>
        (resource ?? string.Empty).Trim().ToUpperInvariant();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_-]{0,99}$")]
    private static partial Regex ComponentIdPattern();
}

public sealed record FormLayoutValidation(
    bool Succeeded,
    string NormalizedLayoutJson,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<FormComponent> Components);

public sealed record FormComponent(
    string Id,
    string Type,
    string? ParentId,
    string? Title,
    string? FieldKey,
    int Order,
    int WidthDesktop,
    int WidthTablet,
    bool ReadOnlyDisplay,
    string ConditionJson,
    JsonObject Source);
