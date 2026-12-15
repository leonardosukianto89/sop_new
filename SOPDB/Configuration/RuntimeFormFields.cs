using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed record RuntimeFieldOption(string Value, string Label);
public sealed record RuntimeFieldControl(string Key, string Name, string Label, string Type, string? Value,
    bool Required, bool ReadOnly, bool Multiple, bool Masked, int Width, string? Section,
    IReadOnlyList<RuntimeFieldOption> Options, string? Step = null, int TabletWidth = 12);
public sealed record RuntimeFieldPanel(string Context, Guid? LayoutVersion, IReadOnlyList<RuntimeFieldControl> Fields);
public sealed record CustomFieldInputResult(bool Succeeded, string Json, IReadOnlyList<string> Errors);

// One published metadata/access/layout resolver for create, edit and detail.
public sealed class RuntimeFormFields(ApplicationDbContext db, IPermissionChecker permissions,
    IFieldAccessService access, CustomFieldRuntimeService custom, IFormRuntimeService forms)
{
    public static RuntimeFormFields CreateDefault(ApplicationDbContext db, IPermissionChecker permissions, IFieldAccessService? access = null)
    {
        access ??= new FieldAccessService(db);
        return new(db, permissions, access, new CustomFieldRuntimeService(db, access, permissions),
            new FormRuntimeService(db, permissions, access, new FormLayoutValidator(db)));
    }

    public Task<RuntimeFieldPanel> BuildBusinessPartnerAsync(ClaimsPrincipal principal, string context,
        IReadOnlyDictionary<string, string?> standard, string? customData, Guid entityId,
        IReadOnlyDictionary<string, string[]>? submitted = null, CancellationToken token = default)
        => BuildAsync(principal, PermissionResources.BusinessPartner, context, standard, customData, entityId, submitted, false, null, token);

    public Task<RuntimeFieldPanel> BuildCustomViewAsync(ClaimsPrincipal principal, string resource,
        string? customData, Guid entityId, JsonObject? standardRecord = null, CancellationToken token = default)
        => BuildCustomAsync(principal, resource, FormContexts.View, customData, entityId, standardRecord, token: token);

    public Task<RuntimeFieldPanel> BuildCustomAsync(ClaimsPrincipal principal, string resource, string context,
        string? customData, Guid entityId, JsonObject? standardRecord = null,
        IReadOnlyDictionary<string, string[]>? submitted = null, CancellationToken token = default)
        => BuildAsync(principal, resource, context, new Dictionary<string, string?>(), customData, entityId, submitted, true, standardRecord, token);

    private async Task<RuntimeFieldPanel> BuildAsync(ClaimsPrincipal principal, string resource, string context,
        IReadOnlyDictionary<string, string?> standard, string? customData, Guid entityId,
        IReadOnlyDictionary<string, string[]>? submitted, bool customOnly, JsonObject? standardRecord, CancellationToken token)
    {
        var policy = await access.GetPolicyAsync(principal, resource, cancellationToken: token);
        var metadata = await custom.LoadMetadataAsync(resource, true, token);
        var raw = Parse(customData);
        var projected = Parse(await custom.ProjectReadableAsync(principal, resource, customData, cancellationToken: token));
        if (context == FormContexts.Create)
            foreach (var field in metadata.Where(x => x.IsActive && x.Status == CustomFieldVersionStatuses.Published))
                if (policy.IsFormVisible("custom." + field.FieldKey) && !raw.Any(x => x.Key.Equals(field.FieldKey, StringComparison.OrdinalIgnoreCase)))
                {
                    var value = await custom.ResolveDefaultAsync(principal, field, token);
                    projected[field.FieldKey] = policy.Rules["custom." + field.FieldKey] is { IsSensitive: true, CanViewUnmasked: false } && value is not null
                        ? JsonValue.Create(FieldMasker.Mask("custom." + field.FieldKey, value.ToString())) : value;
                }
        var controls = new List<RuntimeFieldControl>();
        var record = new JsonObject();
        if (standardRecord is not null)
            foreach (var (key, value) in standardRecord)
                if (policy.IsFormVisible(key)) record[key] = policy.Rules[key] is { IsSensitive: true, CanViewUnmasked: false }
                    ? JsonValue.Create(policy.Protect(key, value?.ToString())) : value?.DeepClone();
        foreach (var (key, value) in standard)
            if (policy.IsFormVisible(key)) record[key] = key == "isActive" && bool.TryParse(value, out var activeValue)
                ? JsonValue.Create(activeValue) : JsonValue.Create(policy.Protect(key, value));
        record["custom"] = projected.DeepClone();
        var layout = await forms.ResolveAsync(principal, resource, context, record.ToJsonString(), token);
        var components = layout.Succeeded ? (Parse(layout.EffectiveLayoutJson)["components"] as JsonArray ?? []) : [];
        var layoutKeys = components.OfType<JsonObject>().Where(x => x["type"]?.ToString() == FormComponentTypes.Field)
            .Where(x => x["fieldKey"] is not null).ToDictionary(x => x["fieldKey"]!.ToString(), StringComparer.Ordinal);
        // Conditional fields omitted by the effective layout must not reappear as defaults.
        var configuredKeys = layout.Succeeded && layout.VersionId.HasValue
            ? await ConfiguredKeysAsync(layout.VersionId.Value, token) : new HashSet<string>(StringComparer.Ordinal);
        var labels = new Dictionary<string, string> { ["code"]="Code", ["name"]="Business Partner Name", ["partnerType"]="Partner Type",
            ["taxId"]="Tax ID", ["phone"]="Phone", ["email"]="Email", ["address"]="Address", ["isActive"]="Status" };
        foreach (var (key, label) in labels)
        {
            if (customOnly) continue;
            if (!policy.Rules.TryGetValue(key, out var rule) || !rule.FormVisible || configuredKeys.Contains(key) && !layoutKeys.ContainsKey(key)) continue;
            var type = key is "partnerType" or "isActive" ? "Select" : key == "address" ? "TextArea" : key == "email" ? "Email" : "Text";
            var options = key == "partnerType" ? new[] { new RuntimeFieldOption("Customer","Customer"), new("Supplier","Supplier"), new("Both","Customer & Supplier") }
                : key == "isActive" ? new[] { new RuntimeFieldOption("true","Active"), new("false","Inactive") } : [];
            controls.Add(new(key, "Input." + char.ToUpperInvariant(key[0]) + key[1..], label, type,
                policy.Protect(key, standard.GetValueOrDefault(key)), key is "name" or "partnerType", context == FormContexts.View || key == "code" || rule.IsReadOnly ||
                layoutKeys.TryGetValue(key, out var standardComponent) && standardComponent["readOnly"]?.GetValue<bool>() == true,
                false, rule.IsSensitive && !rule.CanViewUnmasked, Width(key, layoutKeys), Section(key, components, layoutKeys), options,
                TabletWidth: TabletWidth(key, layoutKeys)));
        }
        foreach (var field in metadata)
        {
            var key = "custom." + field.FieldKey;
            if (!policy.Rules.TryGetValue(key, out var rule) || !rule.FormVisible || configuredKeys.Contains(key) && !layoutKeys.ContainsKey(key)) continue;
            var active = field.IsActive && field.Status == CustomFieldVersionStatuses.Published;
            var value = Find(projected, field.FieldKey);
            if (!active && context != FormContexts.View) continue;
            if (!active && value is null) continue;
            var masked = rule.IsSensitive && !rule.CanViewUnmasked;
            var options = new List<RuntimeFieldOption>();
            if (field.DataType == CustomFieldDataTypes.Select)
                foreach (var item in JsonNode.Parse(field.OptionsJson)!.AsArray())
                    if (item is not null) options.Add(new(item.ToString(), item.ToString()));
            if (field.DataType == CustomFieldDataTypes.Reference && field.ReferenceResource is not null)
                options.AddRange(await ReferenceOptionsAsync(principal, field.ReferenceResource, masked ? null : value?.ToString(), token));
            if (field.DataType == CustomFieldDataTypes.Attachment && !masked)
                options.AddRange(await AttachmentOptionsAsync(resource, entityId, field.RegistryFieldId, token));
            string? text = value is JsonArray array ? array.ToJsonString() : value?.ToString();
            if (field.DataType == CustomFieldDataTypes.DateTime && !masked && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp))
                text = timestamp.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            if (submitted is not null && submitted.TryGetValue(field.FieldKey, out var input) && policy.CanEdit(key) && !masked)
                text = field.AllowMultiple ? JsonSerializer.Serialize(input) : input.FirstOrDefault();
            var readOnly = context == FormContexts.View || !active || rule.IsReadOnly ||
                layoutKeys.TryGetValue(key, out var component) && component["readOnly"]?.GetValue<bool>() == true;
            controls.Add(new(key, "CustomFields[" + field.FieldKey + "]", field.Label, field.DataType, text,
                field.IsRequired, readOnly, field.AllowMultiple, masked, Width(key, layoutKeys), Section(key, components, layoutKeys), options,
                field.DataType == CustomFieldDataTypes.Number ? field.NumberScale is { } scale && scale > 0 ? "0." + new string('0', scale - 1) + "1" : "1" : null,
                TabletWidth(key, layoutKeys)));
        }
        int Order(RuntimeFieldControl field) => layoutKeys.TryGetValue(field.Key, out var c)
            ? c["effectiveOrder"]?.GetValue<int>() ?? c["order"]?.GetValue<int>() ?? 0
            : policy.Rules[field.Key].FormOrder + 10000;
        var componentById = components.OfType<JsonObject>().Where(x => x["id"] is not null)
            .ToDictionary(x => x["id"]!.ToString(), StringComparer.Ordinal);
        string OrderPath(RuntimeFieldControl field)
        {
            var path = new List<int> { Order(field) };
            if (layoutKeys.TryGetValue(field.Key, out var current))
                while (current["parentId"] is { } parentId && componentById.TryGetValue(parentId.ToString(), out current))
                    path.Insert(0, current["order"]?.GetValue<int>() ?? 0);
            else path.Insert(0, int.MaxValue);
            return string.Join("/", path.Select(x => x.ToString("D10", CultureInfo.InvariantCulture)));
        }
        return new(context, layout.VersionId, controls.OrderBy(OrderPath, StringComparer.Ordinal).ToList());
    }

    public async Task<CustomFieldInputResult> BindAsync(ClaimsPrincipal principal, string resource,
        IReadOnlyDictionary<string, string[]> input, CancellationToken token = default)
    {
        var metadata = (await custom.LoadMetadataAsync(resource, true, token)).ToDictionary(x => x.FieldKey, StringComparer.OrdinalIgnoreCase);
        var output = new JsonObject(); var errors = new List<string>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in input)
        {
            if (!keys.Add(key) || !metadata.TryGetValue(key, out var field)) { errors.Add("Custom field tidak terdaftar atau dikirim dua kali."); continue; }
            try { output[field.FieldKey] = ConvertInput(field.DataType, field.AllowMultiple, values); }
            catch (Exception exception) when (exception is FormatException or OverflowException or JsonException)
            { errors.Add("Satu atau lebih nilai custom field memiliki format yang tidak valid."); }
        }
        return new(errors.Count == 0, output.ToJsonString(), errors);
    }

    public static JsonNode? ConvertInput(string type, bool multiple, IReadOnlyList<string> values)
    {
        var nonempty = values.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
        if (multiple) return new JsonArray(nonempty.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
        if (values.Count > 1) throw new FormatException("A scalar field accepts one value.");
        if (nonempty.Length == 0) return null;
        var text = nonempty[0];
        return type switch
        {
            CustomFieldDataTypes.Number => JsonValue.Create(decimal.Parse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture)),
            CustomFieldDataTypes.Boolean => JsonValue.Create(bool.Parse(text)),
            CustomFieldDataTypes.DateTime => JsonValue.Create(DateTimeOffset.Parse(text.EndsWith('Z') || text.Length > 19 ? text : text + "Z", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).UtcDateTime.ToString("O")),
            CustomFieldDataTypes.Attachment => new JsonArray(JsonValue.Create(text)),
            _ => JsonValue.Create(text)
        };
    }

    private async Task<HashSet<string>> ConfiguredKeysAsync(Guid version, CancellationToken token)
    {
        var json = await db.FormVersions.AsNoTracking().Where(x => x.Id == version).Select(x => x.LayoutJson).SingleAsync(token);
        return (Parse(json)["components"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(x => x["fieldKey"] is not null).Select(x => x["fieldKey"]!.ToString()).ToHashSet(StringComparer.Ordinal);
    }
    private static int Width(string key, IReadOnlyDictionary<string, JsonObject> layout) => layout.TryGetValue(key, out var c)
        ? c["effectiveWidth"]?.GetValue<int>() ?? 6 : key == "address" ? 12 : 6;
    private static int TabletWidth(string key, IReadOnlyDictionary<string, JsonObject> layout) => layout.TryGetValue(key, out var c)
        ? c["widthTablet"]?.GetValue<int>() ?? 12 : key == "address" ? 12 : 6;
    private static string? Section(string key, JsonArray components, IReadOnlyDictionary<string, JsonObject> layout)
    {
        if (!layout.TryGetValue(key, out var c) || c["parentId"] is null) return null;
        var labels = new List<string>();
        while (c["parentId"] is { } parentId)
        {
            var parent = components.OfType<JsonObject>().FirstOrDefault(x => x["id"]?.ToString() == parentId.ToString());
            if (parent is null) break;
            var label = parent["label"]?.ToString() ?? parent["title"]?.ToString();
            if (!string.IsNullOrWhiteSpace(label)) labels.Insert(0, label);
            c = parent;
        }
        return labels.Count > 0 ? string.Join(" / ", labels) : null;
    }
    private static JsonObject Parse(string? json) { try { return JsonNode.Parse(json ?? "{}") as JsonObject ?? []; } catch (JsonException) { return []; } }
    private static JsonNode? Find(JsonObject values, string key) => values.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;

    private async Task<IReadOnlyList<RuntimeFieldOption>> AttachmentOptionsAsync(string resource, Guid entityId, Guid fieldId, CancellationToken token) =>
        await (from link in db.AttachmentLinks.AsNoTracking() join attachment in db.Attachments.AsNoTracking() on link.AttachmentId equals attachment.Id
            join obj in db.AttachmentObjects.AsNoTracking() on attachment.AttachmentObjectId equals obj.Id
            where link.Resource == resource && link.EntityId == entityId && link.FieldDefinitionId == fieldId && !attachment.IsDeleted && obj.MalwareScanStatus == "Clean" && obj.PurgedAt == null
            select new RuntimeFieldOption(attachment.Id.ToString(), attachment.OriginalFileName)).ToListAsync(token);

    private async Task<IReadOnlyList<RuntimeFieldOption>> ReferenceOptionsAsync(ClaimsPrincipal principal, string resource, string? selected, CancellationToken token)
    {
        if (!await permissions.HasPermissionAsync(principal, resource, PermissionActions.View)) return [];
        var query = resource switch
        {
            PermissionResources.Company => db.Companies.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.DisplayName }),
            PermissionResources.Branch => db.Branches.Where(x => x.IsActive).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.Warehouse => db.Warehouses.Where(x => x.IsActive).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.Department => db.Departments.Where(x => x.IsActive).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.BusinessPartner => db.BusinessPartners.Where(x => x.IsActive).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.Product => db.Products.Where(x => x.IsActive).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.Currency => db.Currencies.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.CurrencyCode, Name = "" }),
            PermissionResources.SalesPriceList => db.SalesPriceLists.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.PurchasePriceList => db.PurchasePriceLists.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.PaymentTerm => db.PaymentTerms.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.Bank => db.Banks.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.FinanceAccount => db.FinanceAccounts.Where(x => x.Status == "Active" && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            PermissionResources.TaxCode => db.TaxCodes.Where(x => x.IsActive && !x.IsDeleted).Select(x => new { Value = x.Id.ToString(), Code = x.Code, Name = x.Name }),
            _ => null
        };
        if (query is null) return [];
        var policy = await access.GetPolicyAsync(principal, resource, cancellationToken: token);
        var codeKey = resource == PermissionResources.Currency ? "currencyCode" : "code";
        var nameKey = resource == PermissionResources.Company ? "displayName" : "name";
        var publicName = policy.Rules.TryGetValue(nameKey, out var nameRule) && nameRule.FormVisible && (!nameRule.IsSensitive || nameRule.CanViewUnmasked);
        var publicCode = policy.Rules.TryGetValue(codeKey, out var codeRule) && codeRule.FormVisible && (!codeRule.IsSensitive || codeRule.CanViewUnmasked);
        var ordered = publicName ? query.OrderBy(x => x.Name) : publicCode ? query.OrderBy(x => x.Code) : query.OrderBy(x => x.Value);
        var rows = await ordered.ToListAsync(token);
        return rows.Select(x => new RuntimeFieldOption(x.Value, string.Join(" \u00b7 ",
            new[] { policy.Protect(codeKey, x.Code), policy.Protect(nameKey, x.Name) }.Where(v => !string.IsNullOrEmpty(v)))))
            .Where(x => x.Label.Length > 0).ToList();
    }
}
