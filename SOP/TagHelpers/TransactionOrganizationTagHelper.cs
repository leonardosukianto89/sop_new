using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Localization;
using SOP.Localization;
using SOPDB.Persistence;

namespace SOP.TagHelpers;

[HtmlTargetElement("transaction-organization", Attributes = "entity,entity-id")]
public sealed class TransactionOrganizationTagHelper(
    ApplicationDbContext db, IStringLocalizer<SharedResource> localizer) : TagHelper
{
    public string Entity { get; set; } = "";
    public Guid EntityId { get; set; }
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var organization = await db.ReadTransactionOrganizationAsync(Entity, EntityId, ViewContext.HttpContext.RequestAborted);
        if (organization is null)
        {
            output.SuppressOutput();
            return;
        }

        output.TagName = "dl";
        output.Attributes.SetAttribute("class", "overview-grid transaction-organization");
        AddField("Company", organization.Company);
        AddField("Branch", organization.Branch);

        void AddField(string label, string? value)
        {
            var field = new TagBuilder("div");
            var term = new TagBuilder("dt");
            term.InnerHtml.Append(localizer[label].Value);
            var description = new TagBuilder("dd");
            description.InnerHtml.Append(value ?? localizer["Belum ditetapkan"].Value);
            field.InnerHtml.AppendHtml(term).AppendHtml(description);
            output.Content.AppendHtml(field);
        }
    }
}
