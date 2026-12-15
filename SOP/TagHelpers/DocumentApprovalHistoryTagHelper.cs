using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Workflow;

namespace SOP.TagHelpers;

[HtmlTargetElement("document-approval-history")]
public sealed class DocumentApprovalHistoryTagHelper(ApplicationDbContext db, IPermissionChecker permissions) : TagHelper
{
    public string Resource { get; set; } = "";
    public Guid DocumentId { get; set; }
    [HtmlAttributeNotBound, ViewContext] public ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        if (!await permissions.HasPermissionAsync(ViewContext.HttpContext.User, Resource, PermissionActions.View))
        { output.SuppressOutput(); return; }
        // The current consumer is Quotation. Check its scoped source before exposing workflow history.
        if (Resource != PermissionResources.Quotation || !await db.Quotations.AnyAsync(x => x.Id == DocumentId && !x.IsDeleted))
        { output.SuppressOutput(); return; }
        var instances = await db.WorkflowInstances.AsNoTracking().Where(x => x.Resource == Resource &&
            x.EntityId == DocumentId && x.StartIdempotencyKey.StartsWith("document:"))
            .OrderBy(x => x.DocumentRevisionNo).ThenBy(x => x.StartedAt).ToListAsync();
        var ids = instances.Select(x => x.Id).ToList();
        var actions = await db.ApprovalActions.AsNoTracking().Where(x => ids.Contains(x.WorkflowInstanceId))
            .OrderBy(x => x.ActedAt).ThenBy(x => x.Id).ToListAsync();
        var userIds = actions.Select(x => x.AssignedUserId).Concat(actions.Where(x => x.ActedBy.HasValue).Select(x => x.ActedBy!.Value)).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.FullName + " · " + x.UserName);
        var timezone = await BusinessDateClock.CompanyTimezoneAsync(db);
        string date(DateTime value) => BusinessDateClock.ToCompanyLocal(value, timezone).ToString("yyyy-MM-dd HH:mm");
        string name(Guid? id) => id.HasValue ? users.GetValueOrDefault(id.Value, id.Value.ToString()) : "—";
        output.TagName = "section"; output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", "approval"); output.Attributes.SetAttribute("data-tab-panel", "approval");
        output.Attributes.SetAttribute("hidden", "hidden"); output.Attributes.SetAttribute("class", "content-card table-card");
        var container = new TagBuilder("div"); container.AddCssClass("table-responsive");
        var table = new TagBuilder("table"); table.AddCssClass("data-table");
        var head = new TagBuilder("thead"); var heading = new TagBuilder("tr");
        foreach (var label in new[] { "Request Date", "Status", "Approval Date", "Approver", "Action By", "Remark" })
            Cell(heading, label, true);
        head.InnerHtml.AppendHtml(heading); table.InnerHtml.AppendHtml(head);
        var body = new TagBuilder("tbody"); var count = 0;
        foreach (var instance in instances)
        {
            var history = actions.Where(x => x.WorkflowInstanceId == instance.Id).ToList();
            var assigned = history.Where(x => x.Action == WorkflowActions.Assigned).ToList();
            var decisions = history.Where(x => x.Action != WorkflowActions.Assigned && x.Action != WorkflowActions.Viewed &&
                x.Action != WorkflowActions.Resubmitted).ToList();
            foreach (var assignment in assigned)
            {
                var matches = decisions.Where(x => x.WorkflowStepId == assignment.WorkflowStepId &&
                    x.CycleNumber == assignment.CycleNumber && x.AssignedUserId == assignment.AssignedUserId &&
                    x.ActedAt >= assignment.ActedAt).ToList();
                if (matches.Count == 0)
                {
                    var pending = instance.Status == WorkflowInstanceStatuses.Running &&
                        instance.CurrentStepId == assignment.WorkflowStepId && instance.CycleNumber == assignment.CycleNumber;
                    Row(body, date(assignment.ActedAt), pending ? "Pending" : "Closed", "—", name(assignment.AssignedUserId), "—",
                        $"Revision {instance.DocumentRevisionNo} · Cycle {assignment.CycleNumber}"); count++;
                }
                foreach (var decision in matches)
                {
                    Row(body, date(assignment.ActedAt), decision.Action, date(decision.ActedAt), name(assignment.AssignedUserId),
                        name(decision.ActedBy), decision.Comment ?? "—"); count++; decisions.Remove(decision);
                }
            }
            foreach (var decision in decisions)
            {
                Row(body, date(instance.StartedAt), decision.Action, date(decision.ActedAt), name(decision.AssignedUserId),
                    name(decision.ActedBy), decision.Comment ?? "—"); count++;
            }
        }
        if (count == 0)
        {
            var row = new TagBuilder("tr"); var cell = new TagBuilder("td"); cell.Attributes["colspan"] = "6";
            cell.InnerHtml.Append(SOP.Localization.UiText.Get("No approval requests yet.")); row.InnerHtml.AppendHtml(cell); body.InnerHtml.AppendHtml(row);
        }
        table.InnerHtml.AppendHtml(body); container.InnerHtml.AppendHtml(table); output.Content.AppendHtml(container);
    }

    private static void Cell(TagBuilder row, string value, bool header = false)
    {
        var cell = new TagBuilder(header ? "th" : "td");
        cell.InnerHtml.Append(header ? SOP.Localization.UiText.Get(value) : value); row.InnerHtml.AppendHtml(cell);
    }
    private static void Row(TagBuilder body, params string[] values)
    { var row = new TagBuilder("tr"); foreach (var value in values) Cell(row, SOP.Localization.UiText.Get(value)); body.InnerHtml.AppendHtml(row); }
}
