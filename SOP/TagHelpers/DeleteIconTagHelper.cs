using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace SOP.TagHelpers;

[HtmlTargetElement("delete-icon")]
public sealed class DeleteIconTagHelper : TagHelper
{
    [HtmlAttributeName("label")] public string Label { get; set; } = "Hapus";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "delete-icon");
        output.Attributes.SetAttribute("viewBox", "0 0 24 24");
        output.Attributes.SetAttribute("aria-hidden", "true");
        output.Attributes.SetAttribute("focusable", "false");
        output.Content.SetHtmlContent(PathMarkup);
        output.PostElement.SetHtmlContent(
            $"<span class=\"visually-hidden\">{System.Net.WebUtility.HtmlEncode(SOP.Localization.UiText.Get(Label))}</span>");
    }

    internal static void AppendTo(TagBuilder buttonOrLink, string label = "Hapus")
    {
        label = SOP.Localization.UiText.Get(label);
        buttonOrLink.Attributes["aria-label"] = label;
        buttonOrLink.Attributes["title"] = label;

        var icon = new TagBuilder("svg");
        icon.AddCssClass("delete-icon");
        icon.Attributes["viewBox"] = "0 0 24 24";
        icon.Attributes["aria-hidden"] = "true";
        icon.Attributes["focusable"] = "false";
        icon.InnerHtml.AppendHtml(PathMarkup);
        buttonOrLink.InnerHtml.AppendHtml(icon);

        var hiddenLabel = new TagBuilder("span");
        hiddenLabel.AddCssClass("visually-hidden");
        hiddenLabel.InnerHtml.Append(label);
        buttonOrLink.InnerHtml.AppendHtml(hiddenLabel);
    }

    private const string PathMarkup =
        "<path d=\"M9 3h6l1 2h4v2H4V5h4l1-2Zm-2 6h10l-.7 11H7.7L7 9Zm3 2v7h2v-7h-2Zm4 0v7h2v-7h-2Z\" />";
}
