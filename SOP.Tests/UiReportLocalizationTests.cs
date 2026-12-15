using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using SOP.Localization;
using SOPDB.Reporting;

namespace SOP.Tests;

public sealed class UiReportLocalizationTests
{
    [Theory]
    [InlineData("en", "Source matches")]
    [InlineData("id", "Sumber cocok")]
    public async Task Reconciliation_export_status_uses_the_saved_language_in_csv_xlsx_and_pdf_html(string language, string expected)
    {
        var folder = Path.Combine(Path.GetTempPath(), "sop-control-status-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            var table = new ReportTable(["Status", "Amount"], [new() { ["Status"] = "SourceMatches", ["Amount"] = 125.50m }], Context(language) with { ReportTitle = "AR/AP Source Documents" });
            var localizer = new UiReportTextLocalizer();
            var csv = Path.Combine(folder, "status.csv"); var xlsx = Path.Combine(folder, "status.xlsx");
            await ReportFileWriter.WriteAsync(csv, "CSV", "Reconciliation", table, default, localizer);
            Assert.Contains(expected, await File.ReadAllTextAsync(csv));
            await ReportFileWriter.WriteAsync(xlsx, "XLSX", "Reconciliation", table, default, localizer);
            using var zip = ZipFile.OpenRead(xlsx); using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var xml = await reader.ReadToEndAsync(); Assert.Contains(expected, xml); Assert.Contains("125.50", xml);
            Assert.Contains(expected, ReportFileWriter.BuildPdfHtml("Reconciliation", table, localizer));
            Assert.Contains(language == "id" ? "Dokumen Sumber AR/AP" : "AR/AP Source Documents", ReportFileWriter.BuildPdfHtml("Reconciliation", table, localizer));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Theory]
    [InlineData("en", "Task baru", "New task")]
    [InlineData("id", "NEW TASK", "Task baru")]
    public void Dynamic_Razor_metadata_uses_the_same_case_insensitive_aliases(string language, string key, string expected)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            var localizer = new UiStringLocalizer();
            Assert.Equal(expected, localizer[key].Value);
            Assert.False(localizer[key].ResourceNotFound);
            Assert.True(localizer["ACME {private}"].ResourceNotFound);
            Assert.Equal("ACME {private}", localizer["ACME {private}"].Value);
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Theory]
    [InlineData("en", "Amount", "Name")]
    [InlineData("id", "Jumlah", "Nama")]
    public async Task Export_captions_use_snapshot_language_while_keys_values_and_numeric_types_are_preserved(
        string language, string amount, string name)
    {
        var folder = Path.Combine(Path.GetTempPath(), "sop-ui-report-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            // A worker can run under a different culture from the original request.
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language == "id" ? "en" : "id");
            var context = Context(language);
            var table = new ReportTable(["Amount", "Name"], [new() { ["Amount"] = -125.50m, ["Name"] = "=00123" }], context);
            var localizer = new UiReportTextLocalizer();
            var csv = Path.Combine(folder, "test.csv");
            await ReportFileWriter.WriteAsync(csv, "CSV", "Original title", table, default, localizer);
            var text = await File.ReadAllTextAsync(csv);
            Assert.StartsWith($"\"{amount}\",\"{name}\"", text);
            Assert.Contains("-125.50,\"'=00123\"", text);
            var xlsx = Path.Combine(folder, "test.xlsx");
            await ReportFileWriter.WriteAsync(xlsx, "XLSX", "Original title", table, default, localizer);
            using (var zip = ZipFile.OpenRead(xlsx))
            using (var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open()))
            {
                var xml = XDocument.Parse(await reader.ReadToEndAsync());
                var ns = xml.Root!.Name.Namespace;
                Assert.Equal(new[] { amount, name }, xml.Descendants(ns + "row").First().Descendants(ns + "t").Select(x => x.Value));
                var cells = xml.Descendants(ns + "row").Last().Elements(ns + "c").ToArray();
                Assert.Equal("n", cells[0].Attribute("t")!.Value);
                Assert.Equal("-125.50", cells[0].Element(ns + "v")!.Value);
                Assert.Equal("=00123", cells[1].Descendants(ns + "t").Single().Value);
                Assert.Empty(xml.Descendants(ns + "f"));
            }
            var html = ReportFileWriter.BuildPdfHtml("Changed current title", table, localizer);
            Assert.Contains("<th>" + amount + "</th>", html);
            Assert.Contains(language == "id" ? "Periode:" : "Period:", html);
            Assert.Contains("Company &amp; partners", html);
            Assert.Contains("Original &lt;title&gt;", html);
            Assert.DoesNotContain("Changed current title", html);
            Assert.Equal(new[] { "Amount", "Name" }, table.Columns);
            Assert.Equal(language, JsonSerializer.Deserialize<ReportTable>(JsonSerializer.Serialize(table))!.Context!.Language);
            Assert.Null(JsonSerializer.Deserialize<ReportTable>("{\"Columns\":[\"Name\"],\"Rows\":[]}")!.Context);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            Directory.Delete(folder, recursive: true);
        }
    }

    [LocalizedPdfRuntimeFact]
    public async Task Both_languages_generate_real_multipage_PDFs_for_visual_review()
    {
        var folder = Environment.GetEnvironmentVariable("SOP_UI_PDF_TEST_DIRECTORY")!;
        Directory.CreateDirectory(folder);
        foreach (var language in new[] { "en", "id" })
        {
            var rows = Enumerable.Range(1, 140).Select(i => new Dictionary<string, object?>
                { ["Name"] = "Business value 00" + i, ["Amount"] = i * 125.50m }).ToArray();
            var table = new ReportTable(["Name", "Amount"], rows, Context(language));
            var path = Path.Combine(folder, "report-" + language + ".pdf");
            Assert.False(File.Exists(path), "Inspect existing PDF evidence before generating it again.");
            await ReportFileWriter.WriteAsync(path, "PDF", "Original title", table, default, new UiReportTextLocalizer());
            Assert.True(new FileInfo(path).Length > 1000);
        }
    }

    private static ReportExecutionContext Context(string language) => new("Original <title>", "Company & partners", "IDR",
        new(2026, 1, 1), new(2026, 11, 4), "All allowed branches", "All allowed departments",
        "Administrator access; selected report filters still apply", new(2026, 11, 4, 8, 0, 0, DateTimeKind.Utc), "REX-UI-" + language, language);
}

public sealed class LocalizedPdfRuntimeFactAttribute : FactAttribute
{
    public LocalizedPdfRuntimeFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SOP_UI_PDF_TEST_DIRECTORY")))
            Skip = "Set the isolated output directory to create and visually verify both report languages.";
    }
}
