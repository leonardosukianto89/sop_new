using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Services;

namespace SOP.TagHelpers;

[HtmlTargetElement("budget-journal-source", Attributes = "journal-id")]
public sealed class BudgetJournalSourceTagHelper(ApplicationDbContext db, IBudgetService budgets, LinkGenerator links) : TagHelper
{
    [HtmlAttributeName("journal-id")] public Guid JournalId { get; set; }
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = default!;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var http = ViewContext.HttpContext;
        var source = await (from app in db.BudgetJournalApplications.AsNoTracking() join c in db.BudgetCommitments.AsNoTracking() on app.BudgetCommitmentId equals c.Id
            join l in db.BudgetLines.AsNoTracking() on c.BudgetLineId equals l.Id where app.JournalEntryId == JournalId select new { app, c, l.BudgetVersionId }).SingleOrDefaultAsync(http.RequestAborted);
        if (source is null) { output.SuppressOutput(); return; }
        BudgetView? budget;
        try { budget = await budgets.GetAsync(source.BudgetVersionId, await BusinessDateClock.CompanyTodayAsync(db, http.RequestAborted), http.User, http.RequestAborted); }
        catch (UnauthorizedAccessException) { output.SuppressOutput(); return; }
        if (budget is null) { output.SuppressOutput(); return; }
        var english = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "id";
        output.TagName = "section"; output.TagMode = TagMode.StartTagAndEndTag; output.Attributes.SetAttribute("class", "content-card form-section");
        output.Attributes.SetAttribute("data-budget-journal-source", source.app.Id);
        var title = new TagBuilder("h2"); title.InnerHtml.Append(english ? "Budget commitment source" : "Sumber komitmen budget");
        var text = new TagBuilder("p"); text.InnerHtml.Append(budget.Header.Code + " · r" + budget.Header.RevisionNo + " · " + source.c.Number + " · " + source.c.Purpose);
        var impact = new TagBuilder("p"); impact.InnerHtml.Append((english ? "Commitment application: " : "Nilai realisasi komitmen: ") + source.app.Amount.ToString("N2") + " " + budget.Header.Currency);
        var link = new TagBuilder("a"); link.AddCssClass("btn btn-outline");
        link.Attributes["href"] = links.GetPathByPage(http, "/Finance/Budgets", values: new { id = budget.Header.Id }) ?? "";
        link.InnerHtml.Append(english ? "View budget and reservation history" : "Lihat budget dan histori reservasi");
        output.Content.AppendHtml(title).AppendHtml(text).AppendHtml(impact).AppendHtml(link);
    }
}
