using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using SOPDB.Printing;
using SOPDB.Security;

namespace SOP.TagHelpers;

[HtmlTargetElement("document-print")]
public sealed class DocumentPrintTagHelper(IPermissionChecker permissions, IUrlHelperFactory urlFactory) : TagHelper
{
    public string Kind { get; set; } = "";
    public Guid RecordId { get; set; }
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var kind = Kind.Trim().ToLowerInvariant();
        var resource = DocumentPrintService.ResourceFor(kind);
        if (RecordId == Guid.Empty || resource is null ||
            !await permissions.HasPermissionAsync(ViewContext.HttpContext.User, resource, PermissionActions.View))
        {
            output.SuppressOutput();
            return;
        }
        output.TagName = "a";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("href", urlFactory.GetUrlHelper(ViewContext).Page("/Print/Document", new { kind, id = RecordId }));
        output.Attributes.SetAttribute("class", "btn btn-outline btn-small");
        output.Attributes.SetAttribute("target", "_blank");
        output.Attributes.SetAttribute("rel", "noopener");
        output.Attributes.SetAttribute("aria-label", SOP.Localization.UiText.Get("Print (open print preview)"));
        output.Content.SetHtmlContent("<svg width=\"16\" height=\"16\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.8\" aria-hidden=\"true\"><path d=\"M7 8V3h10v5M7 17H4V9h16v8h-3M7 14h10v7H7z\"/><path d=\"M17 11h1\"/></svg>");
        output.Content.Append(" " + SOP.Localization.UiText.Get("Print"));
    }
}
