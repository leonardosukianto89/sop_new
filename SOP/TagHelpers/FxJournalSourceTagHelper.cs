using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Routing;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using System.Globalization;
using System.Text.Encodings.Web;

namespace SOP.TagHelpers;

[HtmlTargetElement("fx-journal-source")]
public sealed class FxJournalSourceTagHelper(ApplicationDbContext db, IFxValuationService fx, LinkGenerator links) : TagHelper
{
    public Guid JournalId { get; set; }
    [Microsoft.AspNetCore.Mvc.ViewFeatures.ViewContext,HtmlAttributeNotBound]
    public Microsoft.AspNetCore.Mvc.Rendering.ViewContext ViewContext { get; set; }=null!;
    public override async Task ProcessAsync(TagHelperContext context,TagHelperOutput output)
    {
        var token=ViewContext.HttpContext.RequestAborted;var user=ViewContext.HttpContext.User;
        var source=await db.ForeignCurrencyOpenings.AsNoTracking().Where(x=>x.JournalEntryId==JournalId||x.ReversalJournalEntryId==JournalId).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync(token);
        var run=await db.FxValuationRuns.AsNoTracking().Where(x=>x.JournalEntryId==JournalId||x.ReversalJournalEntryId==JournalId).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync(token);
        if(!source.HasValue&&!run.HasValue){output.SuppressOutput();return;}
        try
        {
            string? number;string? url;string message;bool id=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="id";
            if(source.HasValue)
            {
                var record=await fx.GetOpeningAsync(source.Value,user,token);if(record is null){output.SuppressOutput();return;}
                number=record.Number;url=links.GetPathByPage(ViewContext.HttpContext,"/Finance/FxValuations",values:new{openingId=record.Id});
                message=id?"Source saldo awal valuta asing. Open item terbentuk saat posting; koreksi melalui source ini.":"Foreign monetary opening source. Posting creates the open item; corrections use this source.";
            }
            else
            {
                var record=await fx.GetAsync(run!.Value,user,token);if(record is null){output.SuppressOutput();return;}
                number=record.Header.Number;url=links.GetPathByPage(ViewContext.HttpContext,"/Finance/FxValuations",values:new{id=record.Header.Id});
                message=id?"Revaluasi kurs dari snapshot bertanggal. Posting memeriksa kembali saldo dan versi kurs; reversal melalui source ini.":"FX valuation from a dated snapshot. Posting rechecks balances and the rate revision; reversals use this source.";
            }
            var encoder=HtmlEncoder.Default;output.TagName="section";output.TagMode=TagMode.StartTagAndEndTag;output.Attributes.SetAttribute("class","content-card form-section");
            output.Attributes.SetAttribute("data-fx-source",number);
            output.Content.SetHtmlContent("<h2>"+(id?"Source moneter / FX":"Monetary / FX source")+"</h2><p>"+encoder.Encode(message)+"</p><a class='btn btn-outline' href='"+encoder.Encode(url??"#")+"'>"+encoder.Encode(number??"")+"</a>");
        }
        catch(UnauthorizedAccessException){output.SuppressOutput();}
    }
}
