using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml.Linq;
using SOPAPPLICATION.Reporting;

namespace SOPDB.Reporting;

public static partial class ReportFileWriter
{
    public static async Task WriteAsync(string path, string format, string title, ReportTable table, CancellationToken token,
        IReportTextLocalizer? localizer = null)
    {
        if (table.Columns.Count == 0) throw new InvalidOperationException("Report has no data snapshot.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (format == "CSV")
        {
            var text = new StringBuilder();
            text.AppendLine(string.Join(',', table.Columns.Select(column => Csv(Column(column, table, localizer)))));
            foreach (var row in table.Rows) text.AppendLine(string.Join(',', table.Columns.Select(x => CsvCell(DisplayValue(x, row.GetValueOrDefault(x), table, localizer)))));
            await File.WriteAllTextAsync(path, text.ToString(), new UTF8Encoding(true), token);
        }
        else if (format == "XLSX") WriteXlsx(path, table, localizer);
        else if (format == "PDF")
        {
            using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            await page.RouteAsync("**/*", route => route.AbortAsync());
            await page.SetContentAsync(BuildPdfHtml(title, table, localizer));
            var reference = HtmlEncoder.Default.Encode(table.Context?.ExecutionNumber ?? "Report");
            var generated = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
            var generatedLabel = HtmlEncoder.Default.Encode(Caption("Generated", table, localizer));
            var pageLabel = HtmlEncoder.Default.Encode(Caption("Page", table, localizer));
            await page.PdfAsync(new() { Path = path, Format = "A4", Landscape = true, PrintBackground = true,
                DisplayHeaderFooter = true, HeaderTemplate = "<span></span>",
                FooterTemplate = $"<div style='width:100%;font:8px Arial;color:#555;padding:0 45px'>{reference} | {generatedLabel} {generated}<span style='float:right'>{pageLabel} <span class='pageNumber'></span> / <span class='totalPages'></span></span></div>",
                Margin = new() { Top = "12mm", Bottom = "20mm", Left = "12mm", Right = "12mm" } });
        }
        else throw new InvalidOperationException("Unsupported export format.");
    }

    public static string BuildPdfHtml(string title, ReportTable table, IReportTextLocalizer? localizer = null)
    {
        if (table.Columns.Contains("Effective Withholding") && table.Columns.Contains("Assessment")) return WithholdingPdfHtml(title, table, localizer);
        if (table.Columns.Contains("Budget") && table.Columns.Contains("Plan less actual")) return BudgetPdfHtml(title, table, localizer);
        if (table.Columns.Contains("Valuation") && table.Columns.Contains("FX adjustment")) return BudgetPdfHtml(title, table, localizer, "Valuation", null, false);
        if (table.Columns.Contains("Foreign original") && table.Columns.Contains("Source journal amount")) return BudgetPdfHtml(title, table, localizer, "Document", null, false);
        var e = HtmlEncoder.Default;
        string T(string key) => e.Encode(Caption(key, table, localizer));
        var language = table.Context?.Language == "id" ? "id" : "en";
        var html = new StringBuilder("<!doctype html><html lang='" + language + "'><head><meta charset='utf-8'><style>@page{size:A4 landscape;margin:12mm 12mm 20mm}body{font:11px Arial;color:#182332}table{width:100%;border-collapse:collapse}th,td{padding:5px;border:1px solid #ddd;text-align:left}thead{display:table-header-group}tr{break-inside:avoid}.report-context{border:0;padding:0 0 10px;font-weight:normal;line-height:1.5;overflow-wrap:anywhere}.report-context h1{font-size:18px;margin:0 0 4px}.context-row{color:#45536a}</style></head><body><table><thead><tr><th class='report-context' colspan='");
        var reportTitle = table.Context?.ReportTitle ?? title;
        if (FinancialReports.Definitions.Any(x => x.Name == reportTitle)) reportTitle = Caption(reportTitle, table, localizer);
        html.Append(table.Columns.Count).Append("'><h1>").Append(e.Encode(reportTitle)).Append("</h1>");
        if (table.Context is { } context)
        {
            html.Append("<strong>").Append(e.Encode(context.Company)).Append("</strong><div class='context-row'>");
            html.Append(T("Period")).Append(": ").Append(context.From?.ToString("yyyy-MM-dd") ?? T("Through as-of date"))
                .Append(" | ").Append(T("As of")).Append(": ").Append(context.AsOf?.ToString("yyyy-MM-dd") ?? T("Not specified"))
                .Append(" | ").Append(T("Base currency")).Append(": ").Append(e.Encode(context.BaseCurrency)).Append("</div>");
            html.Append("<div class='context-row'>").Append(T("Branch")).Append(": ").Append(e.Encode(ContextValue(context.Branch, table, localizer)))
                .Append(" | ").Append(T("Department")).Append(": ").Append(e.Encode(ContextValue(context.Department, table, localizer))).Append("</div>");
            html.Append("<div class='context-row'>").Append(T("Access")).Append(": ").Append(e.Encode(ContextValue(context.AccessScope, table, localizer))).Append("</div>");
            html.Append("<div class='context-row'>").Append(T("Snapshot")).Append(": ").Append(context.SnapshotAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture))
                .Append(" | ").Append(T("Execution")).Append(": ").Append(e.Encode(context.ExecutionNumber)).Append("</div>");
        }
        html.Append("</th></tr><tr>");
        foreach (var column in table.Columns) html.Append("<th>").Append(e.Encode(Column(column, table, localizer))).Append("</th>");
        html.Append("</tr></thead><tbody>");
        foreach (var row in table.Rows)
        {
            html.Append("<tr>");
            foreach (var column in table.Columns) html.Append("<td>").Append(e.Encode(Value(DisplayValue(column, row.GetValueOrDefault(column), table, localizer)))).Append("</td>");
            html.Append("</tr>");
        }
        return html.Append("</tbody></table></body></html>").ToString();
    }

    private static string WithholdingPdfHtml(string title, ReportTable table, IReportTextLocalizer? localizer)
    {
        var encoder = HtmlEncoder.Default;
        string T(string text) => encoder.Encode(Caption(text, table, localizer));
        var html = new StringBuilder("<!doctype html><html><head><meta charset='utf-8'><style>body{font:11px Arial;color:#12303e;margin:0}h1{font-size:20px}h2{font-size:15px;margin:0 0 12px}.context{color:#475569;margin:6px 0 14px}.assessment{border:1px solid #cbd5e1;border-radius:6px;padding:16px;margin:0 0 16px;break-inside:avoid;page-break-inside:avoid}.fields{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px 18px}.label{color:#475569;font-size:9px;display:block;margin-bottom:3px}.value{overflow-wrap:anywhere;font-weight:600}.notice{padding:9px;background:#edf9f7;margin-top:12px;font-size:10px}</style></head><body>");
        html.Append("<h1>").Append(T(title)).Append("</h1>");
        if (table.Context is { } context) html.Append("<div class='context'>").Append(encoder.Encode(context.Company)).Append(" · ")
            .Append(context.From?.ToString("yyyy-MM-dd")).Append(" — ").Append(context.AsOf?.ToString("yyyy-MM-dd"))
            .Append(" · ").Append(encoder.Encode(context.ExecutionNumber)).Append(" · ").Append(encoder.Encode(context.SnapshotAtUtc.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"))).Append("</div>");
        if (table.Rows.Count == 0) html.Append("<p>").Append(T("No data")).Append("</p>");
        foreach (var row in table.Rows)
        {
            html.Append("<section class='assessment'><h2>").Append(encoder.Encode(Value(row.GetValueOrDefault("Assessment"))))
                .Append(" · ").Append(encoder.Encode(Value(row.GetValueOrDefault("Payment")))).Append("</h2><div class='fields'>");
            foreach (var column in table.Columns)
            {
                var value = DisplayValue(column, row.GetValueOrDefault(column), table, localizer);
                var culture = CultureInfo.GetCultureInfo(table.Context?.Language == "id" ? "id-ID" : "en-US");
                var number = value is decimal amount ? amount : value is JsonElement { ValueKind: JsonValueKind.Number } json && json.TryGetDecimal(out var numeric) ? numeric : (decimal?)null;
                var text = Value(value) switch { "CorrectionRequired" => "Correction required", "CancellationConfirmed" => "Cancellation confirmed", "AwaitingCertificate" => "Awaiting certificate", var raw => raw };
                var display = number.HasValue ? number.Value.ToString(column == "Rate" ? "0.####" : "N2", culture) + (column == "Rate" ? "%" : "") :
                    column is "Direction" or "Status" or "Certificate Action" or "Evidence" ? Caption(text, table, localizer) : text;
                html.Append("<div><span class='label'>").Append(T(column)).Append("</span><span class='value'>")
                    .Append(encoder.Encode(display)).Append("</span></div>");
            }
            html.Append("</div><p class='notice'>").Append(T("Internal tax register. DEMO evidence is simulated and is not a tax authority certificate."))
                .Append("</p></section>");
        }
        return html.Append("</body></html>").ToString();
    }

    private static string Caption(string key, ReportTable table, IReportTextLocalizer? localizer)
        => table.Context?.Language is "en" or "id" && localizer is not null ? localizer.Caption(key, table.Context.Language) : key;
    private static string Column(string key, ReportTable table, IReportTextLocalizer? localizer)
        => table.Context?.Language is "en" or "id" && localizer is not null ? localizer.Column(key, table.Context.Language) : key;
    private static string ContextValue(string value, ReportTable table, IReportTextLocalizer? localizer)
        => value is "All allowed branches" or "All allowed departments" or "Administrator access; selected report filters still apply" or "Account access scope applied"
            ? Caption(value, table, localizer) : value;

    private static void WriteXlsx(string path, ReportTable table, IReportTextLocalizer? localizer)
    {
        XNamespace s = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        Write(archive, "[Content_Types].xml", "<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/><Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
        Write(archive, "_rels/.rels", "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument' Target='xl/workbook.xml'/></Relationships>");
        Write(archive, "xl/workbook.xml", "<workbook xmlns='http://schemas.openxmlformats.org/spreadsheetml/2006/main' xmlns:r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'><sheets><sheet name='Report' sheetId='1' r:id='rId1'/></sheets></workbook>");
        Write(archive, "xl/_rels/workbook.xml.rels", "<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet' Target='worksheets/sheet1.xml'/></Relationships>");
        var rows = new List<XElement> { Row(table.Columns.Select(column => (object?)Column(column, table, localizer)), 1, s) };
        var index = 2;
        foreach (var row in table.Rows) rows.Add(Row(table.Columns.Select(x => DisplayValue(x, row.GetValueOrDefault(x), table, localizer)), index++, s));
        Write(archive, "xl/worksheets/sheet1.xml", new XElement(s + "worksheet", new XElement(s + "sheetData", rows)).ToString());
    }
    private static XElement Row(IEnumerable<object?> values, int index, XNamespace ns) => new(ns + "row", new XAttribute("r", index), values.Select(v => Cell(v, ns)));
    private static XElement Cell(object? value, XNamespace ns)
    {
        var numeric = value is byte or short or int or long or float or double or decimal || value is JsonElement { ValueKind: JsonValueKind.Number };
        var boolean = value is bool || value is JsonElement { ValueKind: JsonValueKind.True or JsonValueKind.False };
        if (numeric) return new XElement(ns + "c", new XAttribute("t", "n"), new XElement(ns + "v", Value(value)));
        if (boolean) return new XElement(ns + "c", new XAttribute("t", "b"), new XElement(ns + "v", Value(value).Equals("true", StringComparison.OrdinalIgnoreCase) ? "1" : "0"));
        // Formulas remain strings. Identifiers with leading zeroes retain those zeroes.
        return new XElement(ns + "c", new XAttribute("t", "inlineStr"), new XElement(ns + "is", new XElement(ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), Value(value))));
    }
    private static void Write(ZipArchive archive, string name, string text)
    { using var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(false)); writer.Write(text); }
    public static string Value(object? value) => value is JsonElement json ? json.ToString() : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
    private static object? DisplayValue(string column, object? value, ReportTable table, IReportTextLocalizer? localizer)
    {
        if (column == "Department" && Value(value) == "Whole branch") return Caption("Whole branch", table, localizer);
        if (column is not "Status" and not "Journal status") return value;
        var caption = Value(value) switch
        {
            "NeedsReconciliation" => "Needs reconciliation", "SourceMatches" => "Source matches", "MissingSourcePosting" => "Missing source posting",
            "SourceAmountMismatch" => "Source amount mismatch", "IncompleteHistory" => "Incomplete settlement history",
            "ForeignCarryingValueRequired" => "Foreign currency carrying value required", "Reconciled" => "Reconciled", _ => null
        };
        if(column=="Journal status")caption=Value(value) switch { "PendingApproval"=>"Pending approval", _=>Value(value) };
        return caption is null ? value : Caption(caption, table, localizer);
    }
    private static string CsvCell(object? value) => value is byte or short or int or long or float or double or decimal || value is JsonElement { ValueKind: JsonValueKind.Number }
        ? Value(value) : Csv(Value(value));
    private static string Csv(string value) => "\"" + ((value.Length > 0 && "=+-@".Contains(value[0])) ? "'" : "") + value.Replace("\"", "\"\"") + "\"";
}
