using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using SOPDB.Persistence;
using SOPDB.Services;

namespace SOP.TagHelpers;

[HtmlTargetElement("input", Attributes = "asp-for,type")]
public sealed class BusinessDateTimeTagHelper(ApplicationDbContext db) : TagHelper
{
    [HtmlAttributeName("asp-for")] public ModelExpression For { get; set; } = null!;
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;
    public override int Order => 1000;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        if (output.Attributes["type"]?.Value?.ToString() != "datetime-local") return;
        var zone = await BusinessDateClock.CompanyTimezoneAsync(db);
        output.Attributes.SetAttribute("data-company-timezone", zone);
        // Keep seconds valid for existing scheduled instants; browsers otherwise default to 60s.
        if (!output.Attributes.ContainsName("step")) output.Attributes.SetAttribute("step", "1");
        if (ViewContext.ViewData.ModelState.TryGetValue(For.Name, out var state) && state.RawValue is not null) return;
        if (For.Model is DateTime value && value.Kind == DateTimeKind.Utc)
            output.Attributes.SetAttribute("value", BusinessDateClock.ToCompanyLocal(value, zone).ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
    }
}
