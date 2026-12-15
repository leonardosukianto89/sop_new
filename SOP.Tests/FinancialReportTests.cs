using Microsoft.EntityFrameworkCore;
using SOPDB.Reporting;
using SOPAPPLICATION.Finance;

namespace SOP.Tests;

public sealed partial class GeneralJournalServiceTests
{
    [Fact]
    public async Task Financial_reports_reconcile_and_preserve_original_posting_before_reversal_date()
    {
        await using var db = CreateDatabase();
        var otherCurrency = new SOPMODEL.Entities.MasterData.Currency
        {
            Code = "CUR9999", CurrencyCode = "AUD", Name = "Australian Dollar", IsActive = true
        };
        db.Currencies.Add(otherCurrency);
        db.Companies.Add(new SOPMODEL.Entities.Company
        {
            Code = "CMP9999", LegalName = "AUD Company", DisplayName = "AUD Company",
            BaseCurrencyId = otherCurrency.Id
        });
        await db.SaveChangesAsync();
        var seed = await SeedAsync(db);
        var principal = Principal(seed.User);
        var service = Service(db);
        var created = await service.CreateAsync(new CreateJournalEntryCommand(seed.Branch.Id, new(2026, 7, 10), new(2026, 7, 10), seed.Currency.Id,
            "REPORT-TEST", "Financial report reconciliation", "financial-report-original"), principal);
        Assert.True(created.Succeeded);
        foreach (var line in BalancedLines(created.Id!.Value, seed)) Assert.True((await service.AddLineAsync(line, principal)).Succeeded);
        var journal = await db.JournalEntries.SingleAsync(x => x.Id == created.Id);
        var reports = new FinancialReports(db, new AllowAllPermissionChecker());
        var draft = await reports.RunAsync(new("trial-balance", new(2026, 7, 1), new(2026, 7, 10)), principal);
        Assert.Single(draft.Rows);
        Assert.Equal(0m, draft.Rows[0]["Debit"]);
        Assert.True((await service.SubmitAsync(journal.Id, journal.Version, principal)).Succeeded);
        Assert.True((await service.ApproveAsync(journal.Id, journal.Version, principal)).Succeeded);
        Assert.True((await service.PostAsync(journal.Id, journal.Version, principal)).Succeeded);

        var branchLedger = await reports.RunAsync(
            new("ledger", new(2026, 7, 1), new(2026, 7, 10), seed.Branch.Id), principal);
        Assert.NotEmpty(branchLedger.Rows);
        Assert.All(branchLedger.Rows, row => Assert.Equal("IDR", row["Base Currency"]));

        var trial = await reports.RunAsync(new("trial-balance", new(2026, 7, 1), new(2026, 7, 10)), principal);
        Assert.Equal(125m, trial.Rows[^1]["Debit"]);
        Assert.Equal(trial.Rows[^1]["Debit"], trial.Rows[^1]["Credit"]);
        var profit = await reports.RunAsync(new("profit-loss", new(2026, 7, 1), new(2026, 7, 10)), principal);
        Assert.Equal(100m, profit.Rows[^1]["Amount"]);
        var balance = await reports.RunAsync(new("balance-sheet", new(2026, 7, 1), new(2026, 7, 10)), principal);
        Assert.Equal(0m, balance.Rows[^1]["Amount"]);
        var cash = await reports.RunAsync(new("cash-flow", new(2026, 7, 1), new(2026, 7, 10)), principal);
        Assert.Equal(100m, cash.Rows[^1]["Balance"]);

        var reversed = await service.ReverseAsync(new ReverseJournalEntryCommand(journal.Id, journal.Version, new(2026, 7, 11), "Report reversal test"), principal);
        Assert.True(reversed.Succeeded, string.Join(";", reversed.Errors ?? []));
        var historical = await reports.RunAsync(new("profit-loss", new(2026, 7, 1), new(2026, 7, 10)), principal);
        Assert.Equal(100m, historical.Rows[^1]["Amount"]);
        var current = await reports.RunAsync(new("profit-loss", new(2026, 7, 1), new(2026, 7, 11)), principal);
        Assert.Equal(0m, current.Rows[^1]["Amount"]);
        var closing = await reports.RunAsync(new("cash-flow", new(2026, 7, 11), new(2026, 7, 11)), principal);
        Assert.Equal(100m, closing.Rows[0]["Balance"]);
        Assert.Equal(0m, closing.Rows[^1]["Balance"]);
    }
}

public sealed class ReportFileWriterTests
{
    [Fact]
    public async Task Csv_and_xlsx_preserve_numeric_amounts_and_identifiers_without_executable_formulas()
    {
        var folder = Path.Combine(Path.GetTempPath(), "sop-report-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var csv = Path.Combine(folder, "report.csv");
        var xlsx = Path.Combine(folder, "report.xlsx");
        try
        {
            var table = new ReportTable(["Amount", "Identifier", "Text"],
                [new() { ["Amount"] = -125.50m, ["Identifier"] = "00123", ["Text"] = "=1+1" }]);
            await ReportFileWriter.WriteAsync(csv, "CSV", "File test", table, CancellationToken.None);
            var contents = await File.ReadAllTextAsync(csv);
            Assert.Contains("-125.50,\"00123\",\"'=1+1\"", contents);
            await ReportFileWriter.WriteAsync(xlsx, "XLSX", "File test", table, CancellationToken.None);
            using var archive = System.IO.Compression.ZipFile.OpenRead(xlsx);
            using var reader = new StreamReader(archive.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var xml = System.Xml.Linq.XDocument.Parse(await reader.ReadToEndAsync());
            var ns = xml.Root!.Name.Namespace;
            var cells = xml.Descendants(ns + "row").Last().Elements(ns + "c").ToList();
            Assert.Equal("n", cells[0].Attribute("t")!.Value);
            Assert.Equal("-125.50", cells[0].Element(ns + "v")!.Value);
            Assert.Equal("00123", cells[1].Descendants(ns + "t").Single().Value);
            Assert.Equal("=1+1", cells[2].Descendants(ns + "t").Single().Value);
            Assert.Empty(xml.Descendants(ns + "f"));
        }
        finally
        {
            if (File.Exists(csv)) File.Delete(csv);
            if (File.Exists(xlsx)) File.Delete(xlsx);
            Directory.Delete(folder);
        }
    }
}
