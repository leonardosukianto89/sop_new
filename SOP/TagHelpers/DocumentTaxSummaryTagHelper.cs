using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using SOP.Localization;
using SOPAPPLICATION.Security;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOP.TagHelpers;

[HtmlTargetElement("document-tax-summary")]
public sealed class DocumentTaxSummaryTagHelper(ApplicationDbContext db, IPermissionChecker permissions,
    IFieldAccessService fields, IStringLocalizer<SharedResource> localizer) : TagHelper
{
    public string Resource { get; set; } = "";
    public Guid DocumentId { get; set; }
    [HtmlAttributeNotBound, ViewContext] public ViewContext ViewContext { get; set; } = default!;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var user = ViewContext.HttpContext.User;
        if (Resource is not "SALES_INVOICE" and not "PURCHASING" || !await permissions.HasPermissionAsync(user, Resource, "VIEW")) { output.SuppressOutput(); return; }
        var policy = await fields.GetPolicyAsync(user, Resource);
        var taxPolicy = await fields.GetPolicyAsync(user, "TAX_CODE");
        if (!CanRead(policy, "taxAmount") || !CanRead(taxPolicy, "code", "ratePercentage", "fixedAmount", "taxableBaseNumerator", "taxableBaseDenominator")) { output.SuppressOutput(); return; }
        var json = Resource == "SALES_INVOICE" ? await db.SalesInvoices.Where(x => x.Id == DocumentId).Select(x => x.TaxCalculationSnapshotJson).SingleOrDefaultAsync() :
            await db.SupplierInvoices.Where(x => x.Id == DocumentId).Select(x => x.TaxCalculationSnapshotJson).SingleOrDefaultAsync();
        var snapshot = InvoiceTaxSnapshotService.Read(json);
        if (snapshot is null) { output.SuppressOutput(); return; }
        output.TagName = "details"; output.TagMode = TagMode.StartTagAndEndTag; output.Attributes.SetAttribute("class", "content-card");
        var summary = new TagBuilder("summary"); summary.InnerHtml.Append(localizer["Calculation Snapshot"]); output.Content.AppendHtml(summary);
        var date = new TagBuilder("p"); date.InnerHtml.Append($"{localizer["Date"]}: {snapshot.TaxDate:yyyy-MM-dd} · {snapshot.CurrencyCode}"); output.Content.AppendHtml(date);
        foreach (var component in snapshot.Components.GroupBy(x => x.Rule))
        {
            var line = new TagBuilder("p"); var rule = component.Key;
            line.InnerHtml.Append($"{rule.Code} · {rule.RatePercentage:0.######}% · DPP {rule.BaseNumerator:0.########}/{rule.BaseDenominator:0.########} · {component.Sum(x => x.Amount).ToString("N" + snapshot.CurrencyDigits)} {snapshot.CurrencyCode}");
            output.Content.AppendHtml(line);
        }
    }
    private static bool CanRead(FieldAccessPolicy policy, params string[] keys) => keys.All(key =>
        policy.Rules.TryGetValue(key, out var rule) && rule.FormVisible && (!rule.IsSensitive || rule.CanViewUnmasked));
}
