using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SOPAPPLICATION.Reporting;

namespace SOPDB.Reporting;

public static partial class ReportFileWriter
{
    private static string BudgetPdfHtml(string title, ReportTable table, IReportTextLocalizer? localizer,
        string headingColumn = "Budget", string? revisionColumn = "Revision", bool budgetNotice = true)
    {
        var encoder = HtmlEncoder.Default;
        string T(string key) => encoder.Encode(Caption(key, table, localizer));
        var culture = CultureInfo.GetCultureInfo(table.Context?.Language == "id" ? "id-ID" : "en-US");
        var html = new StringBuilder("<!doctype html><html lang='" + (table.Context?.Language == "id" ? "id" : "en") +
            "'><head><meta charset='utf-8'><style>body{font:11px Arial;color:#12303e;margin:0}h1{font-size:20px;margin:0 0 8px}h2{font-size:14px;margin:0 0 10px}.context{font-size:10px;color:#475569;line-height:1.6;margin-bottom:14px;overflow-wrap:anywhere}.budget-line{border:1px solid #cbd5e1;border-radius:6px;padding:15px;margin:0 0 14px;break-inside:avoid;page-break-inside:avoid}.fields{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px 18px}.label{display:block;font-size:9px;color:#475569;margin-bottom:3px}.value{font-weight:600;overflow-wrap:anywhere}.notice{font-size:10px;background:#edf9f7;padding:9px;margin-top:12px}</style></head><body>");
        html.Append("<h1>").Append(T(title)).Append("</h1>");
        if (table.Context is { } c)
        {
            html.Append("<div class='context'><strong>").Append(encoder.Encode(c.Company)).Append("</strong><br>")
                .Append(T("Period")).Append(": ").Append(c.From?.ToString("yyyy-MM-dd") ?? T("Through as-of date"))
                .Append(" | ").Append(T("As of")).Append(": ").Append(c.AsOf?.ToString("yyyy-MM-dd") ?? T("Not specified"))
                .Append(" | ").Append(T("Base currency")).Append(": ").Append(encoder.Encode(c.BaseCurrency)).Append("<br>")
                .Append(T("Branch")).Append(": ").Append(encoder.Encode(ContextValue(c.Branch, table, localizer))).Append(" | ")
                .Append(T("Department")).Append(": ").Append(encoder.Encode(ContextValue(c.Department, table, localizer))).Append("<br>")
                .Append(T("Access")).Append(": ").Append(encoder.Encode(ContextValue(c.AccessScope, table, localizer))).Append("<br>")
                .Append(T("Snapshot")).Append(": ").Append(c.SnapshotAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture))
                .Append(" | ").Append(T("Execution")).Append(": ").Append(encoder.Encode(c.ExecutionNumber)).Append("</div>");
        }
        if (table.Rows.Count == 0) html.Append("<p>").Append(T("No data")).Append("</p>");
        foreach (var row in table.Rows)
        {
            html.Append("<section class='budget-line'><h2>").Append(encoder.Encode(Value(row.GetValueOrDefault(headingColumn))));
            if(revisionColumn is not null) html.Append(" · ").Append(T(revisionColumn)).Append(" ").Append(encoder.Encode(Value(row.GetValueOrDefault(revisionColumn))));
            html.Append("</h2><div class='fields'>");
            foreach (var column in table.Columns.Where(x => x != headingColumn && x != revisionColumn))
            {
                var value = DisplayValue(column, row.GetValueOrDefault(column), table, localizer);
                var numeric = value is decimal amount ? amount : value is JsonElement { ValueKind: JsonValueKind.Number } json && json.TryGetDecimal(out var number) ? number : (decimal?)null;
                var display = numeric.HasValue ? numeric.Value.ToString("N2", culture) + (column == "Actual percent" ? "%" : "") : Value(value);
                html.Append("<div><span class='label'>").Append(T(column)).Append("</span><span class='value'>").Append(encoder.Encode(display)).Append("</span></div>");
            }
            html.Append("</div>");
            if(budgetNotice) html.Append("<p class='notice'>").Append(T("Available = Planned - Actual - Reserved"))
                .Append("<br>").Append(T("Plans cover whole fiscal periods. Actuals and reservations are measured at the cutoff; plans are not prorated.")).Append("</p>");
            html.Append("</section>");
        }
        return html.Append("</body></html>").ToString();
    }
}
