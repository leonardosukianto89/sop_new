using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOP.TagHelpers;

[HtmlTargetElement("document-workflow")]
public sealed class DocumentWorkflowTagHelper(ApplicationDbContext db) : TagHelper
{
    public string Resource { get; set; } = "";
    public Guid DocumentId { get; set; }
    [HtmlAttributeNotBound, ViewContext] public ViewContext ViewContext { get; set; } = default!;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var instance = await db.WorkflowInstances.AsNoTracking().Where(x => x.Resource == Resource && x.EntityId == DocumentId &&
                x.StartIdempotencyKey.StartsWith("document:"))
            .OrderByDescending(x => x.DocumentRevisionNo).FirstOrDefaultAsync();
        if (instance is null) { output.SuppressOutput(); return; }
        output.TagName = "aside";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "content-card document-workflow");
        var text = new TagBuilder("p");
        text.InnerHtml.Append(SOP.Localization.UiText.Get("Approval: {0} · Revision {1}",
            SOP.Localization.UiText.Get(instance.Status), instance.DocumentRevisionNo));
        output.Content.AppendHtml(text);
        if (instance.Status == "Running")
        {
            var step = await db.WorkflowSteps.AsNoTracking().Where(x => x.Id == instance.CurrentStepId).Select(x => x.Name).SingleOrDefaultAsync();
            var actors = await (from action in db.ApprovalActions.AsNoTracking() join user in db.Users.AsNoTracking() on action.AssignedUserId equals user.Id
                where action.WorkflowInstanceId == instance.Id && action.WorkflowStepId == instance.CurrentStepId && action.CycleNumber == instance.CycleNumber && action.Action == "Assigned"
                select user.UserName).Distinct().ToListAsync();
            var hint = new TagBuilder("p");
            hint.InnerHtml.Append($"{step}: {string.Join(", ", actors)}");
            output.Content.AppendHtml(hint);
            var link = new TagBuilder("a");
            link.Attributes["href"] = "/Workflow/Inbox?instanceId=" + instance.Id;
            link.Attributes["class"] = "btn btn-primary";
            link.InnerHtml.Append(SOP.Localization.UiText.Get("Approval Inbox"));
            output.Content.AppendHtml(link);
        }
    }
}
