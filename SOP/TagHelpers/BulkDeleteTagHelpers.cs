using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using SOPDB.Security;

namespace SOP.TagHelpers;

public abstract class BulkDeleteTagHelperBase(
    IPermissionChecker permissionChecker) : TagHelper
{
    [HtmlAttributeName("kind")] public string Kind { get; set; } = string.Empty;
    [HtmlAttributeName("form-id")] public string FormId { get; set; } = string.Empty;

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    protected string NormalizedKind => Kind.Trim().ToLowerInvariant();

    protected async Task<bool> CanDeleteAsync()
    {
        if (!RecordActionsTagHelper.TryGetResource(NormalizedKind, out var resource))
            return false;
        return await permissionChecker.HasPermissionAsync(
            ViewContext.HttpContext.User,
            resource,
            PermissionActions.Delete);
    }

    protected bool HasValidFormId() =>
        !string.IsNullOrWhiteSpace(FormId) &&
        Regex.IsMatch(FormId, "^[A-Za-z][A-Za-z0-9_-]{0,79}$");
}

[HtmlTargetElement("bulk-delete-toolbar")]
public sealed class BulkDeleteToolbarTagHelper(
    IPermissionChecker permissionChecker,
    IUrlHelperFactory urlHelperFactory,
    IAntiforgery antiforgery) : BulkDeleteTagHelperBase(permissionChecker)
{
    [HtmlAttributeName("return-url")] public string? ReturnUrl { get; set; }

    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        if (!HasValidFormId() || !await CanDeleteAsync())
        {
            output.SuppressOutput();
            return;
        }

        var url = urlHelperFactory.GetUrlHelper(ViewContext);
        var tokens = antiforgery.GetAndStoreTokens(ViewContext.HttpContext);
        output.TagName = "form";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", FormId);
        output.Attributes.SetAttribute("class", "bulk-delete-toolbar");
        output.Attributes.SetAttribute("method", "post");
        output.Attributes.SetAttribute(
            "action",
            url.Page("/RecordActions/Delete", "Bulk") ?? "/RecordActions/Delete?handler=Bulk");
        output.Attributes.SetAttribute("data-bulk-delete-form", string.Empty);
        output.Attributes.SetAttribute(
            "data-confirm",
            SOP.Localization.UiText.Get("Hapus semua record yang dipilih? Data akan diarsipkan dan histori tetap dipertahankan."));

        var content = new HtmlContentBuilder();
        AppendHidden(content, tokens.FormFieldName, tokens.RequestToken ?? string.Empty);
        AppendHidden(content, "Kind", NormalizedKind);
        AppendHidden(content, "ReturnUrl", ReturnUrl ?? string.Empty);

        var button = new TagBuilder("button");
        button.AddCssClass("btn btn-danger btn-small bulk-row-delete");
        button.Attributes["type"] = "submit";
        button.Attributes["disabled"] = "disabled";
        button.Attributes["data-bulk-delete-submit"] = string.Empty;
        DeleteIconTagHelper.AppendTo(button, SOP.Localization.UiText.Get("Hapus record terpilih"));
        content.AppendHtml(button);

        var count = new TagBuilder("span");
        count.AddCssClass("bulk-delete-count");
        count.Attributes["data-bulk-delete-count"] = string.Empty;
        count.InnerHtml.Append(SOP.Localization.UiText.Get("0 dipilih"));
        content.AppendHtml(count);
        output.Content.SetHtmlContent(content);
    }

    private static void AppendHidden(
        IHtmlContentBuilder content,
        string name,
        string value)
    {
        var hidden = new TagBuilder("input");
        hidden.TagRenderMode = TagRenderMode.SelfClosing;
        hidden.Attributes["type"] = "hidden";
        hidden.Attributes["name"] = name;
        hidden.Attributes["value"] = value;
        content.AppendHtml(hidden);
    }
}

[HtmlTargetElement("bulk-delete-header")]
public sealed class BulkDeleteHeaderTagHelper(
    IPermissionChecker permissionChecker) : BulkDeleteTagHelperBase(permissionChecker)
{
    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        if (!HasValidFormId() || !await CanDeleteAsync())
        {
            output.SuppressOutput();
            return;
        }

        output.TagName = "th";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "bulk-delete-cell");
        var checkbox = new TagBuilder("input");
        checkbox.TagRenderMode = TagRenderMode.SelfClosing;
        checkbox.Attributes["type"] = "checkbox";
        checkbox.Attributes["data-bulk-select-all"] = string.Empty;
        checkbox.Attributes["data-bulk-form"] = FormId;
        checkbox.Attributes["aria-label"] = SOP.Localization.UiText.Get("Pilih semua record pada halaman ini");
        output.Content.SetHtmlContent(checkbox);
    }
}

[HtmlTargetElement("record-delete-cell")]
public sealed class RecordDeleteCellTagHelper(
    IPermissionChecker permissionChecker,
    IUrlHelperFactory urlHelperFactory) : BulkDeleteTagHelperBase(permissionChecker)
{
    [HtmlAttributeName("record-id")] public Guid RecordId { get; set; }
    [HtmlAttributeName("return-url")] public string? ReturnUrl { get; set; }

    public override async Task ProcessAsync(
        TagHelperContext context,
        TagHelperOutput output)
    {
        if (!HasValidFormId() || RecordId == Guid.Empty || !await CanDeleteAsync())
        {
            output.SuppressOutput();
            return;
        }

        output.TagName = "td";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "bulk-delete-cell");
        var content = new HtmlContentBuilder();

        var checkbox = new TagBuilder("input");
        checkbox.TagRenderMode = TagRenderMode.SelfClosing;
        checkbox.Attributes["type"] = "checkbox";
        checkbox.Attributes["name"] = "SelectedIds";
        checkbox.Attributes["value"] = RecordId.ToString();
        checkbox.Attributes["form"] = FormId;
        checkbox.Attributes["data-bulk-delete-item"] = string.Empty;
        checkbox.Attributes["aria-label"] = SOP.Localization.UiText.Get("Pilih record untuk dihapus");
        content.AppendHtml(checkbox);

        var url = urlHelperFactory.GetUrlHelper(ViewContext);
        var delete = new TagBuilder("a");
        delete.AddCssClass("btn btn-danger btn-small bulk-row-delete");
        delete.Attributes["href"] = url.Page(
            "/RecordActions/Delete",
            new { kind = NormalizedKind, id = RecordId, returnUrl = ReturnUrl }) ?? "#";
        DeleteIconTagHelper.AppendTo(delete);
        content.AppendHtml(delete);
        output.Content.SetHtmlContent(content);
    }
}
