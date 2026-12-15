using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using SOPAPPLICATION.Security;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities;

namespace SOP.TagHelpers;

public abstract class RecordAuditTagHelperBase(ApplicationDbContext db) : TagHelper
{
    private const int MaximumItems = 100;

    [HtmlAttributeName("resource")]
    public string Resource { get; set; } = string.Empty;

    [HtmlAttributeName("entity-id")]
    public Guid EntityId { get; set; }

    protected bool IsValid =>
        EntityId != Guid.Empty && !string.IsNullOrWhiteSpace(Resource);

    protected Task<int> CountAsync() => !IsValid
        ? Task.FromResult(0)
        : db.AuditLogs.AsNoTracking().CountAsync(x =>
            x.Resource == Resource.Trim() &&
            x.EntityId == EntityId.ToString());

    protected Task<List<AuditLog>> LoadAsync() => !IsValid
        ? Task.FromResult(new List<AuditLog>())
        : db.AuditLogs.AsNoTracking()
            .Where(x =>
                x.Resource == Resource.Trim() &&
                x.EntityId == EntityId.ToString())
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Take(MaximumItems)
            .ToListAsync();

    protected static void AppendLabel(
        IHtmlContentBuilder content,
        int count)
    {
        content.Append(SOP.Localization.UiText.Get("Audit Trail"));
        var badge = new TagBuilder("span");
        badge.InnerHtml.Append(count.ToString());
        content.AppendHtml(badge);
    }
}

[HtmlTargetElement("record-audit-tab")]
public sealed class RecordAuditTabTagHelper(ApplicationDbContext db)
    : RecordAuditTagHelperBase(db)
{
    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        if (!IsValid)
        {
            output.SuppressOutput();
            return;
        }

        output.TagName = "button";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("type", "button");
        output.Attributes.SetAttribute("data-tab-target", "audit-trail");
        output.Content.SetHtmlContent(new HtmlContentBuilder());
        AppendLabel(output.Content, await CountAsync());
    }
}

[HtmlTargetElement("record-audit-link")]
public sealed class RecordAuditLinkTagHelper(ApplicationDbContext db)
    : RecordAuditTagHelperBase(db)
{
    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        if (!IsValid)
        {
            output.SuppressOutput();
            return;
        }

        output.TagName = "a";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("href", "#audit-trail");
        output.Content.SetHtmlContent(new HtmlContentBuilder());
        AppendLabel(output.Content, await CountAsync());
    }
}

[HtmlTargetElement("record-audit-panel")]
public sealed class RecordAuditPanelTagHelper(ApplicationDbContext db, IFieldAccessService? fieldAccess = null)
    : RecordAuditTagHelperBase(db)
{
    [HtmlAttributeName("tab-panel")]
    public bool TabPanel { get; set; } = true;
    [HtmlAttributeName("protected-field-keys")]
    public string? ProtectedFieldKeys { get; set; }
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext? ViewContext { get; set; }

    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        if (!IsValid)
        {
            output.SuppressOutput();
            return;
        }

        var items = await LoadAsync();
        if (items.Any(x => x.BeforeJson?.Contains("CustomFields", StringComparison.OrdinalIgnoreCase) == true ||
                           x.AfterJson?.Contains("CustomFields", StringComparison.OrdinalIgnoreCase) == true))
        {
            var customPolicy = fieldAccess is not null && ViewContext is not null
                ? await fieldAccess.GetPolicyAsync(ViewContext.HttpContext.User, Resource)
                : new FieldAccessPolicy(new Dictionary<string, FieldAccessRule>());
            foreach (var item in items)
            {
                item.BeforeJson = SOPDB.Services.CustomFieldAuditProjection.Protect(item.BeforeJson, customPolicy);
                item.AfterJson = SOPDB.Services.CustomFieldAuditProjection.Protect(item.AfterJson, customPolicy);
            }
        }
        if (!string.IsNullOrWhiteSpace(ProtectedFieldKeys))
        {
            var policy = fieldAccess is not null && ViewContext is not null
                ? await fieldAccess.GetPolicyAsync(ViewContext.HttpContext.User, Resource)
                : new FieldAccessPolicy(new Dictionary<string, FieldAccessRule>());
            var keys = ProtectedFieldKeys.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string? Protect(string? json)
            {
                if (string.IsNullOrWhiteSpace(json)) return json;
                try
                {
                    var node = JsonNode.Parse(json) as JsonObject;
                    if (node is null) return null;
                    foreach (var property in node.ToArray())
                        if (keys.Contains(property.Key))
                        {
                            var key = char.ToLowerInvariant(property.Key[0]) + property.Key[1..];
                            var safe = policy.Protect(key, property.Value?.ToString());
                            if (safe is null) node.Remove(property.Key); else node[property.Key] = safe;
                        }
                    return node.ToJsonString();
                }
                catch (JsonException) { return null; }
            }
            foreach (var item in items) { item.BeforeJson = Protect(item.BeforeJson); item.AfterJson = Protect(item.AfterJson); }
        }
        output.TagName = "section";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", "audit-trail");
        output.Attributes.SetAttribute(
            "class",
            "content-card form-section record-audit-panel");
        if (TabPanel)
        {
            output.Attributes.SetAttribute("data-tab-panel", "audit-trail");
            output.Attributes.SetAttribute("hidden", "hidden");
        }

        var content = new HtmlContentBuilder();
        content.AppendHtml(BuildHeading(items.Count));
        if (items.Count == 0)
        {
            content.AppendHtml(BuildEmptyState());
        }
        else
        {
            var list = new TagBuilder("div");
            list.AddCssClass("audit-list record-audit-list");
            foreach (var item in items)
            {
                list.InnerHtml.AppendHtml(BuildItem(item));
            }
            content.AppendHtml(list);
        }
        output.Content.SetHtmlContent(content);
    }

    private static TagBuilder BuildHeading(int count)
    {
        var heading = new TagBuilder("div");
        heading.AddCssClass("section-heading");

        var copy = new TagBuilder("div");
        var title = new TagBuilder("h2");
        title.InnerHtml.Append(SOP.Localization.UiText.Get("Audit Trail Record"));
        var description = new TagBuilder("p");
        description.InnerHtml.Append(
            SOP.Localization.UiText.Get("Riwayat tambah, perubahan, lifecycle, dan soft delete pada record ini."));
        copy.InnerHtml.AppendHtml(title);
        copy.InnerHtml.AppendHtml(description);

        var badge = new TagBuilder("span");
        badge.AddCssClass("result-count");
        badge.InnerHtml.Append(SOP.Localization.UiText.Get("Latest {0} activities", count));
        heading.InnerHtml.AppendHtml(copy);
        heading.InnerHtml.AppendHtml(badge);
        return heading;
    }

    private static TagBuilder BuildEmptyState()
    {
        var empty = new TagBuilder("div");
        empty.AddCssClass("empty-state");
        var title = new TagBuilder("strong");
        title.InnerHtml.Append(SOP.Localization.UiText.Get("Belum ada audit untuk record ini"));
        var description = new TagBuilder("span");
        description.InnerHtml.Append(
            SOP.Localization.UiText.Get("Perubahan berikutnya akan muncul di sini tanpa mengubah histori lama."));
        empty.InnerHtml.AppendHtml(title);
        empty.InnerHtml.AppendHtml(description);
        return empty;
    }

    private static TagBuilder BuildItem(AuditLog item)
    {
        var article = new TagBuilder("article");
        var icon = new TagBuilder("span");
        icon.AddCssClass("audit-icon");
        icon.InnerHtml.Append(string.IsNullOrWhiteSpace(item.Action)
            ? "A"
            : item.Action[..1].ToUpperInvariant());

        var body = new TagBuilder("div");
        body.AddCssClass("record-audit-body");
        var title = new TagBuilder("strong");
        title.InnerHtml.Append($"{item.ActorName} · {HumanizeAction(item.Action)}");
        var summary = new TagBuilder("p");
        summary.InnerHtml.Append(SOP.Localization.UiText.Message(item.Summary));
        body.InnerHtml.AppendHtml(title);
        body.InnerHtml.AppendHtml(summary);

        if (item.IsSensitive)
        {
            var sensitive = new TagBuilder("small");
            sensitive.AddCssClass("record-audit-sensitive");
            sensitive.InnerHtml.Append(SOP.Localization.UiText.Get("Detail sensitif disembunyikan."));
            body.InnerHtml.AppendHtml(sensitive);
        }
        else
        {
            var changes = GetChanges(item.BeforeJson, item.AfterJson);
            if (changes.Count > 0)
            {
                body.InnerHtml.AppendHtml(BuildChanges(changes));
            }
        }

        var time = new TagBuilder("time");
        time.Attributes["datetime"] = item.CreatedAt.ToUniversalTime().ToString("O");
        time.Attributes["title"] = item.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
        time.InnerHtml.Append(item.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));

        article.InnerHtml.AppendHtml(icon);
        article.InnerHtml.AppendHtml(body);
        article.InnerHtml.AppendHtml(time);
        return article;
    }

    private static TagBuilder BuildChanges(IReadOnlyList<AuditChange> changes)
    {
        var details = new TagBuilder("details");
        details.AddCssClass("record-audit-details");
        var summary = new TagBuilder("summary");
        summary.InnerHtml.Append(SOP.Localization.UiText.Get("View {0} changed fields", changes.Count));
        details.InnerHtml.AppendHtml(summary);

        var wrapper = new TagBuilder("div");
        wrapper.AddCssClass("table-responsive");
        var table = new TagBuilder("table");
        table.AddCssClass("data-table record-audit-change-table");
        var head = new TagBuilder("thead");
        var headings = new TagBuilder("tr");
        foreach (var caption in new[] { "Field", "Before", "After" })
        {
            var heading = new TagBuilder("th");
            heading.InnerHtml.Append(SOP.Localization.UiText.Get(caption));
            headings.InnerHtml.AppendHtml(heading);
        }
        head.InnerHtml.AppendHtml(headings);
        table.InnerHtml.AppendHtml(head);
        var body = new TagBuilder("tbody");
        foreach (var change in changes)
        {
            var row = new TagBuilder("tr");
            AppendCell(row, change.Field, true);
            AppendCell(row, change.Before, false);
            AppendCell(row, change.After, false);
            body.InnerHtml.AppendHtml(row);
        }
        table.InnerHtml.AppendHtml(body);
        wrapper.InnerHtml.AppendHtml(table);
        details.InnerHtml.AppendHtml(wrapper);
        return details;
    }

    private static void AppendCell(TagBuilder row, string value, bool code)
    {
        var cell = new TagBuilder("td");
        if (code)
        {
            var codeElement = new TagBuilder("code");
            codeElement.InnerHtml.Append(value);
            cell.InnerHtml.AppendHtml(codeElement);
        }
        else
        {
            cell.InnerHtml.Append(value);
        }
        row.InnerHtml.AppendHtml(cell);
    }

    private static IReadOnlyList<AuditChange> GetChanges(
        string? beforeJson,
        string? afterJson)
    {
        try
        {
            var before = ParseObject(beforeJson);
            var after = ParseObject(afterJson);
            if (before is null && after is null)
            {
                return [];
            }

            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (before is not null)
            {
                foreach (var item in before) keys.Add(item.Key);
            }
            if (after is not null)
            {
                foreach (var item in after) keys.Add(item.Key);
            }

            return keys
                .Where(x => !IsSecretKey(x))
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Select(key => new
                {
                    Key = key,
                    Before = before?[key],
                    After = after?[key]
                })
                .Where(x => !JsonNode.DeepEquals(x.Before, x.After))
                .Take(50)
                .Select(x => new AuditChange(
                    HumanizeField(x.Key),
                    FormatValue(x.Before),
                    FormatValue(x.After)))
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static JsonObject? ParseObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        return JsonNode.Parse(json) as JsonObject;
    }

    private static string FormatValue(JsonNode? value)
    {
        if (value is null) return "—";
        var text = value is JsonValue jsonValue &&
                   jsonValue.TryGetValue<string>(out var stringValue)
            ? stringValue
            : value.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = false
            });
        if (string.IsNullOrWhiteSpace(text)) return "—";
        return text.Length <= 400 ? text : text[..400] + "…";
    }

    private static string HumanizeAction(string action) =>
        action.Replace('_', ' ').Trim().ToUpperInvariant();

    private static string HumanizeField(string field)
    {
        if (string.IsNullOrWhiteSpace(field)) return "Field";
        var result = new System.Text.StringBuilder(field.Length + 8);
        for (var index = 0; index < field.Length; index++)
        {
            var character = field[index];
            if (index > 0 && char.IsUpper(character) &&
                !char.IsUpper(field[index - 1]))
            {
                result.Append(' ');
            }
            result.Append(character);
        }
        return char.ToUpperInvariant(result[0]) + result.ToString()[1..];
    }

    private static bool IsSecretKey(string key) =>
        key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("token", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("secret", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("credential", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("accountnumber", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("rekening", StringComparison.OrdinalIgnoreCase);

    private sealed record AuditChange(
        string Field,
        string Before,
        string After);
}
