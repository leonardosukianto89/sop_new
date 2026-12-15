using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;

namespace SOP.TagHelpers;

[HtmlTargetElement("scheduled-journal-source", Attributes = "journal-id")]
public sealed class ScheduledJournalSourceTagHelper(ApplicationDbContext db, IJournalScheduleService schedules, LinkGenerator links) : TagHelper
{
    [HtmlAttributeName("journal-id")] public Guid JournalId { get; set; }
    [ViewContext, HtmlAttributeNotBound] public Microsoft.AspNetCore.Mvc.Rendering.ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var http = ViewContext.HttpContext;
        var occurrence = await db.JournalScheduleOccurrences.AsNoTracking().SingleOrDefaultAsync(x => x.JournalEntryId == JournalId, http.RequestAborted);
        if (occurrence is null) { output.SuppressOutput(); return; }
        JournalScheduleView? source;
        try { source = await schedules.GetAsync(occurrence.JournalScheduleId, http.User, http.RequestAborted); }
        catch (UnauthorizedAccessException) { output.SuppressOutput(); return; }
        if (source is null) { output.SuppressOutput(); return; }
        var english = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "id";
        output.TagName = "section"; output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "content-card form-section");
        output.Attributes.SetAttribute("data-scheduled-journal-source", occurrence.Id);
        var title = new TagBuilder("h2"); title.InnerHtml.Append(english ? "Scheduled journal source" : "Sumber jadwal jurnal");
        var text = new TagBuilder("p"); text.InnerHtml.Append(source.Header.Code + " · " + source.Header.Name + " · r" + source.Header.RevisionNo);
        var date = new TagBuilder("p"); date.InnerHtml.Append((english ? "Occurrence: " : "Kejadian: ") + occurrence.DueDate.ToString("yyyy-MM-dd"));
        if (occurrence.ReversalDueDate.HasValue) date.InnerHtml.Append((english ? " · Planned reversal: " : " · Reversal terjadwal: ") + occurrence.ReversalDueDate.Value.ToString("yyyy-MM-dd"));
        var link = new TagBuilder("a"); link.AddCssClass("btn btn-outline");
        link.Attributes["href"] = links.GetPathByPage(http, "/Finance/JournalSchedules", values: new { id = source.Header.Id }) ?? "";
        link.InnerHtml.Append(english ? "View schedule and history" : "Lihat jadwal dan histori");
        output.Content.AppendHtml(title).AppendHtml(text).AppendHtml(date).AppendHtml(link);
    }
}
