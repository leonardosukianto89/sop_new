using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Reporting;
using SOPDB.Security;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Theory]
    [InlineData("id", "id")]
    [InlineData("en", "en")]
    [InlineData(null, "id")]
    public async Task Export_captures_company_period_dimensions_and_currency_with_immutable_result_snapshot(string? preference, string expectedLanguage)
    {
        await using var db = CreateDatabase();
        var seed = await SeedAsync(db);
        seed.User.IsBuiltinAdmin = true;
        seed.User.PreferredLanguage = preference;
        await db.SaveChangesAsync();
        var permissions = new AllowAllPermissionChecker();
        var service = new SOPDB.Reporting.ReportingService(db, permissions, new SOPDB.Services.MasterCodeService(db),
            new SOPDB.Services.TransactionNumberService(db), new SOPDB.Services.AuditService(db));
        var exports = new FinancialReportExports(db, service, permissions);
        var result = await exports.QueueAsync(new("ledger", new(2026, 7, 1), new(2026, 7, 31), seed.Branch.Id,
            seed.Department.Id), "PDF", Principal(seed.User), default);
        Assert.True(result.Succeeded, string.Join("; ", result.Errors ?? []));
        var execution = await db.ReportExecutions.SingleAsync();
        var table = JsonSerializer.Deserialize<ReportTable>(execution.ResultJson)!;
        var context = Assert.IsType<ReportExecutionContext>(table.Context);
        Assert.Equal("Demo Company", context.Company);
        Assert.Equal("IDR", context.BaseCurrency);
        Assert.Equal(expectedLanguage, context.Language);
        Assert.Equal(new DateOnly(2026, 7, 1), context.From);
        Assert.Equal(new DateOnly(2026, 7, 31), context.AsOf);
        Assert.Contains(seed.Branch.Name, context.Branch);
        Assert.Contains(seed.Department.Name, context.Department);
        Assert.Equal(execution.Number, context.ExecutionNumber);
        Assert.Equal(execution.RequestedAt, context.SnapshotAtUtc);
        (await db.Companies.SingleAsync()).DisplayName = "Renamed after snapshot";
        await db.SaveChangesAsync();
        var html = ReportFileWriter.BuildPdfHtml("Changed current title", table);
        Assert.Contains("Demo Company", html);
        Assert.DoesNotContain("Renamed after snapshot", html);
        Assert.DoesNotContain("Changed current title", html);
        Assert.Contains("2026-07-31", html);
        Assert.Contains("<thead>", html);
        Assert.Contains("table-header-group", html);
    }
}

public sealed class ReportPdfContextTests
{
    [Fact]
    public void Pdf_context_and_cells_are_encoded_and_old_snapshots_remain_readable()
    {
        var context = new ReportExecutionContext("Title <script>", "Company & partners", "IDR", new(2026, 1, 1),
            new(2026, 10, 30), "BR1", "DP1", "Account scope", new(2026, 11, 1, 1, 2, 3, DateTimeKind.Utc), "REX-TEST");
        var table = new ReportTable(["Name"], [new() { ["Name"] = "<img src=attack>" }], context);
        var html = ReportFileWriter.BuildPdfHtml("Title", table);
        Assert.Contains("Company &amp; partners", html);
        Assert.Contains("Title &lt;script&gt;", html);
        Assert.DoesNotContain("<img src=attack>", html);
        Assert.Contains("2026-01-01", html);
        Assert.Contains("2026-10-30", html);
        Assert.Contains("REX-TEST", html);
        Assert.Contains("Snapshot:", html);
        var old = JsonSerializer.Deserialize<ReportTable>("{\"Columns\":[\"Name\"],\"Rows\":[{\"Name\":\"Existing\"}]}")!;
        Assert.Null(old.Context);
        Assert.Contains("Existing", ReportFileWriter.BuildPdfHtml("Historical report", old));
    }

    [ReportPdfRuntimeFact]
    public async Task Pdf_context_generates_a_multipage_document_for_visual_verification()
    {
        var path = Environment.GetEnvironmentVariable("SOP_REPORT_PDF_TEST_OUTPUT")!;
        var context = new ReportExecutionContext("General Ledger - pagination validation", "PT Demo Reporting", "IDR",
            new(2026, 1, 1), new(2026, 10, 30), "BR0004 - Medan", "All allowed departments",
            "Scoped finance; selected report filters apply", DateTime.UtcNow, "REX-QA-PAGINATION");
        var rows = Enumerable.Range(1, 150).Select(i => new Dictionary<string, object?>
        { ["Line"] = i, ["Account"] = "1100", ["Description"] = "Report context pagination check", ["Amount"] = i * 125m }).ToArray();
        await ReportFileWriter.WriteAsync(path, "PDF", context.ReportTitle,
            new(["Line", "Account", "Description", "Amount"], rows, context), default);
        Assert.True(new FileInfo(path).Length > 1000);
        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString((await File.ReadAllBytesAsync(path))[..5]));
    }
}

public sealed class ReportPdfRuntimeFactAttribute : FactAttribute
{
    public ReportPdfRuntimeFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SOP_REPORT_PDF_TEST_OUTPUT")))
            Skip = "Set the PDF test output path to generate and inspect the pagination fixture.";
    }
}
