using Microsoft.AspNetCore.Razor.TagHelpers;

namespace SOP.TagHelpers;

/// <summary>
/// Keeps every data-entry control aligned with the ERP form visual standard.
/// Structural controls such as hidden values, checkboxes, radios, and buttons
/// deliberately retain their specialized styling.
/// </summary>
[HtmlTargetElement("input")]
[HtmlTargetElement("select")]
[HtmlTargetElement("textarea")]
public sealed class FormControlTagHelper : TagHelper
{
    private static readonly HashSet<string> ExcludedInputTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "hidden",
            "checkbox",
            "radio",
            "button",
            "submit",
            "reset",
            "image",
            "range",
            "color"
        };

    public override int Order => int.MaxValue;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (output.TagName.Equals("input", StringComparison.OrdinalIgnoreCase))
        {
            var type = output.Attributes["type"]?.Value?.ToString();
            if (!string.IsNullOrWhiteSpace(type) && ExcludedInputTypes.Contains(type))
            {
                return;
            }
        }

        var classAttribute = output.Attributes["class"];
        var classes = classAttribute?.Value?.ToString() ?? string.Empty;
        if (classes.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Contains("form-control", StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        output.Attributes.SetAttribute(
            "class",
            string.IsNullOrWhiteSpace(classes)
                ? "form-control"
                : $"{classes} form-control");
    }
}
