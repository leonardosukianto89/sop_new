using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Reporting;

public sealed record FinancialReportRequest(string Report, DateOnly From, DateOnly To, Guid? BranchId = null, Guid? DepartmentId = null, Guid? BudgetVersionId = null);
public sealed record FinancialReportDefinition(string Code, string Name);

public sealed partial class FinancialReports(ApplicationDbContext db, IPermissionChecker permissions)
{
    public static readonly IReadOnlyDictionary<string, string> DatasetCodes = new Dictionary<string, string>
    {
        ["ledger"] = "FinancialLedger", ["trial-balance"] = "FinancialTrialBalance", ["balance-sheet"] = "FinancialBalanceSheet",
        ["profit-loss"] = "FinancialProfitLoss", ["cash-flow"] = "FinancialCashFlow",
        ["ar-ap-controls"] = "FinancialControlReconciliation", ["ar-ap-sources"] = "FinancialControlSources", ["withholding"] = "FinancialWithholding",
        ["budget-actual"] = "FinancialBudgetActual", ["fx-valuations"] = "FinancialFxValuations"
    };
    public static readonly FinancialReportDefinition[] Definitions =
    [new("ledger", "General Ledger"), new("trial-balance", "Trial Balance"), new("balance-sheet", "Balance Sheet"),
     new("profit-loss", "Profit and Loss"), new("cash-flow", "Cash Flow"),
     new("ar-ap-controls", "AR/AP Control Reconciliation"), new("ar-ap-sources", "AR/AP Source Documents"), new("withholding", "Withholding Tax Register"),
     new("budget-actual", "Budget versus Actual"), new("fx-valuations", "FX Valuation Register")];

    public async Task<ReportTable> RunAsync(FinancialReportRequest request, ClaimsPrincipal user, bool export = false, CancellationToken token = default)
    {
        if (!Definitions.Any(x => x.Code == request.Report)) throw new InvalidOperationException("Unknown financial report.");
        if (request.Report == "budget-actual") return await BudgetAsync(request, user, export, token);
        if (request.Report == "fx-valuations") return await FxAsync(request, user, export, token);
        if (request.Report == "withholding") return await WithholdingAsync(request, user, export, token);
        if (request.Report is "ar-ap-controls" or "ar-ap-sources") return await ControlsAsync(request, user, export, token);
        if (request.From > request.To) throw new InvalidOperationException("Start date must not exceed end date.");
        if (!await permissions.HasPermissionAsync(user, PermissionResources.Reporting, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.View) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.FinanceAccount, PermissionActions.View)) throw new UnauthorizedAccessException();
        if (export && (!await permissions.HasPermissionAsync(user, PermissionResources.Reporting, PermissionActions.Export) ||
            !await permissions.HasPermissionAsync(user, PermissionResources.GeneralJournal, PermissionActions.Export))) throw new UnauthorizedAccessException();
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.GeneralJournal, token))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.GeneralJournal, cancellationToken: token);
            var requiredFields = new List<string> { "line.debitAmount", "line.creditAmount", "line.exchangeRateSnapshot", "line.financeAccountId", "postingDate", "branchId", "number", "sourceNumber" };
            if (request.DepartmentId.HasValue) requiredFields.Add("line.departmentId");
            foreach (var field in requiredFields)
                if (!policy.Rules.TryGetValue(field, out var rule) || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked)
                    throw new UnauthorizedAccessException("Financial reports require access to unmasked journal amounts and exchange rates.");
        }
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.FinanceAccount, token))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.FinanceAccount, cancellationToken: token);
            foreach (var field in new[] { "accountNumber", "name", "accountTypeId" })
                if (!policy.Rules.TryGetValue(field, out var rule) || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked)
                    throw new UnauthorizedAccessException("Financial reports require access to account number, name and type.");
        }
        using var commandScope = new RecordCommandScope(db, PermissionResources.GeneralJournal, export ? PermissionActions.Export : PermissionActions.View);
        var query = from line in db.JournalEntryLines.AsNoTracking()
            join journal in db.JournalEntries.AsNoTracking() on line.JournalEntryId equals journal.Id
            join account in db.FinanceAccounts.AsNoTracking() on line.FinanceAccountId equals account.Id
            join type in db.FinanceAccountTypes.AsNoTracking() on account.AccountTypeId equals type.Id
            join subtype in db.FinanceAccountSubtypes.AsNoTracking() on account.AccountSubtypeId equals subtype.Id
            join branch in db.Branches.IgnoreQueryFilters().AsNoTracking() on journal.BranchId equals branch.Id
            where (journal.Status == JournalEntryStatuses.Posted || journal.Status == JournalEntryStatuses.Reversed) && journal.PostingDate <= request.To &&
                (!request.BranchId.HasValue || journal.BranchId == request.BranchId) && (!request.DepartmentId.HasValue || line.DepartmentId == request.DepartmentId)
            orderby journal.PostingDate, journal.Number, line.LineNumber
            select new Movement(line.FinanceAccountId, account.AccountNumber, account.Name, type.SystemType,
                account.SystemAccountKey ?? (subtype.SystemBehaviorKey == "CASH" ? "CASH" : null),
                journal.Id, journal.Number, journal.SourceNumber, branch.Name, journal.PostingDate, line.BaseDebitAmount, line.BaseCreditAmount, branch.CompanyId);
        var movements = await query.Take(100001).ToListAsync(token);
        if (movements.Count > 100000) throw new InvalidOperationException("More than 100,000 journal lines. Narrow branch or department scope.");
        var companies = db.Companies.AsNoTracking().Where(company => !company.IsDeleted);
        if (request.BranchId is { } branchId)
        {
            companies = companies.Where(company => db.Branches.AsNoTracking()
                .Any(branch => branch.Id == branchId && branch.CompanyId == company.Id));
        }
        else if (movements.Count > 0)
        {
            var companyIds = movements.Select(movement => movement.CompanyId).Distinct().ToArray();
            companies = companies.Where(company => companyIds.Contains(company.Id));
        }

        var currencies = await (from company in companies
            join item in db.Currencies.AsNoTracking() on company.BaseCurrencyId equals item.Id
            select item.CurrencyCode).Distinct().Take(2).ToListAsync(token);
        if (currencies.Count > 1 && movements.Count > 0)
            throw new InvalidOperationException("Select a branch or company to report amounts in one base currency.");
        var currency = currencies.Count == 1 ? currencies[0] : string.Empty;
        var table = request.Report switch
        {
            "ledger" => Ledger(movements, request.From, currency),
            "trial-balance" => TrialBalance(movements, request.From, currency),
            "balance-sheet" => BalanceSheet(movements, currency),
            "profit-loss" => ProfitAndLoss(movements.Where(x => x.Date >= request.From).ToList(), currency),
            "cash-flow" => CashFlow(movements, request.From, currency),
            _ => throw new InvalidOperationException("Unknown financial report.")
        };
        await new AuditService(db).WriteAsync(user, export ? "EXPORT" : "PREVIEW", PermissionResources.Reporting, null,
            "Financial report " + request.Report, after: new { request.From, request.To, request.BranchId, request.DepartmentId, Rows = table.Rows.Count, BaseCurrency = currency }, cancellationToken: token);
        return table;
    }

    private async Task<ReportTable> ControlsAsync(FinancialReportRequest request, ClaimsPrincipal user, bool export, CancellationToken token)
    {
        if (request.DepartmentId.HasValue) throw new InvalidOperationException("AR/AP controls require the complete branch balance. Clear the department filter.");
        var report = await new SOPDB.Finance.FinanceControlReconciliationService(db, permissions).ReadAsync(request.To, user, request.BranchId, export, token);
        var sources = request.Report == "ar-ap-sources";
        string[] columns = sources
            ? ["Branch", "Type", "Currency", "Document", "Date", "Original amount", "Source journal amount", "Source difference", "Settled", "Outstanding", "FX adjustment", "Foreign Currency", "Foreign original", "Foreign settled", "Foreign outstanding", "Status"]
            : ["Branch", "Type", "Currency", "Subledger balance", "Control balance", "Difference", "Incomplete histories", "Missing source postings", "Source amount mismatches", "Foreign currency items", "Status"];
        IReadOnlyList<Dictionary<string, object?>> rows = sources
            ? report.Sources.Select(x => new Dictionary<string, object?> { ["Branch"] = x.BranchCode, ["Type"] = x.Side, ["Currency"] = x.Currency,
                ["Document"] = x.Document, ["Date"] = x.Date, ["Original amount"] = x.OriginalAmount, ["Source journal amount"] = x.SourceJournalAmount,
                ["Source difference"] = x.SourceDifference, ["Settled"] = x.Settled, ["Outstanding"] = x.Outstanding,
                ["FX adjustment"] = x.ValuationDelta, ["Foreign Currency"] = x.ForeignCurrency, ["Foreign original"] = x.ForeignOriginal,
                ["Foreign settled"] = x.ForeignSettled, ["Foreign outstanding"] = x.ForeignOutstanding,
                ["Status"] = x.Status, ["OpenItemId"] = x.OpenItemId, ["BranchId"] = x.BranchId }).ToArray()
            : report.Rows.Select(x => new Dictionary<string, object?> { ["Branch"] = x.BranchCode + " · " + x.BranchName, ["Type"] = x.Balance.Side, ["Currency"] = x.Currency,
                ["Subledger balance"] = x.Balance.SubledgerAmount, ["Control balance"] = x.Balance.LedgerAmount, ["Difference"] = x.Balance.Difference,
                ["Incomplete histories"] = x.Balance.IncompleteHistories, ["Missing source postings"] = x.Balance.MissingSourceJournals,
                ["Source amount mismatches"] = x.Balance.SourceAmountMismatches,
                ["Foreign currency items"] = x.Balance.ForeignCurrencyItems, ["Status"] = x.Balance.Reconciled ? "Reconciled" : "NeedsReconciliation", ["BranchId"] = x.Balance.BranchId }).ToArray();
        await new AuditService(db).WriteAsync(user, export ? "EXPORT" : "PREVIEW", PermissionResources.Reporting, null,
            "AR/AP reconciliation " + request.Report, after: new { AsOf = request.To, request.BranchId, Rows = rows.Count, report.Reconciled }, cancellationToken: token);
        return new(columns, rows);
    }

    private static ReportTable Ledger(IReadOnlyList<Movement> data, DateOnly from, string currency)
    {
        var running = data.Where(x => x.Date < from).GroupBy(x => x.AccountId).ToDictionary(x => x.Key, x => x.Sum(v => v.Debit - v.Credit));
        var rows = new List<Dictionary<string, object?>>();
        foreach (var group in data.GroupBy(x => x.AccountId).OrderBy(x => x.First().AccountNumber))
        {
            var account = group.First();
            rows.Add(Row(("Date", from), ("Journal", "Opening balance"), ("Account", account.AccountNumber), ("Name", account.AccountName),
                ("Debit", 0m), ("Credit", 0m), ("Balance", running.GetValueOrDefault(account.AccountId)), ("Base Currency", currency)));
            foreach (var item in group.Where(x => x.Date >= from))
            {
                running[item.AccountId] = running.GetValueOrDefault(item.AccountId) + item.Debit - item.Credit;
                rows.Add(Row(("Date", item.Date), ("Journal", item.JournalNumber), ("Source", item.SourceNumber), ("Branch", item.Branch),
                    ("Account", item.AccountNumber), ("Name", item.AccountName), ("Debit", item.Debit), ("Credit", item.Credit),
                    ("Balance", running[item.AccountId]), ("Base Currency", currency)));
            }
        }
        return new(["Date", "Journal", "Source", "Branch", "Account", "Name", "Debit", "Credit", "Balance", "Base Currency"], rows);
    }

    private static ReportTable TrialBalance(IReadOnlyList<Movement> data, DateOnly from, string currency)
    {
        var rows = data.GroupBy(x => x.AccountId).OrderBy(x => x.First().AccountNumber).Select(group =>
        {
            var first = group.First();
            var opening = group.Where(x => x.Date < from).Sum(x => x.Debit - x.Credit);
            var debit = group.Where(x => x.Date >= from).Sum(x => x.Debit);
            var credit = group.Where(x => x.Date >= from).Sum(x => x.Credit);
            var closing = opening + debit - credit;
            return Row(("Account", first.AccountNumber), ("Name", first.AccountName), ("Type", first.AccountType),
                ("Opening Debit", Math.Max(opening, 0)), ("Opening Credit", Math.Max(-opening, 0)), ("Debit", debit), ("Credit", credit),
                ("Closing Debit", Math.Max(closing, 0)), ("Closing Credit", Math.Max(-closing, 0)), ("Base Currency", currency));
        }).ToList();
        var total = Row(("Account", "TOTAL"), ("Name", "Total"), ("Base Currency", currency));
        foreach (var key in new[] { "Opening Debit", "Opening Credit", "Debit", "Credit", "Closing Debit", "Closing Credit" })
            total[key] = rows.Sum(x => (decimal)x[key]!);
        rows.Add(total);
        return new(["Account", "Name", "Type", "Opening Debit", "Opening Credit", "Debit", "Credit", "Closing Debit", "Closing Credit", "Base Currency"], rows);
    }

    private static ReportTable BalanceSheet(IReadOnlyList<Movement> data, string currency)
    {
        var balances = data.GroupBy(x => x.AccountId).Select(x => new { Account = x.First(), Balance = x.Sum(v => v.Debit - v.Credit) }).ToList();
        var rows = balances.Where(x => x.Account.AccountType is FinanceAccountSystemTypes.Asset or FinanceAccountSystemTypes.Liability or FinanceAccountSystemTypes.Equity)
            .OrderBy(x => x.Account.AccountNumber).Select(x => Row(("Type", x.Account.AccountType), ("Account", x.Account.AccountNumber), ("Name", x.Account.AccountName),
                ("Amount", x.Account.AccountType == FinanceAccountSystemTypes.Asset ? x.Balance : -x.Balance), ("Base Currency", currency))).ToList();
        var earnings = -balances.Where(x => x.Account.AccountType is FinanceAccountSystemTypes.Revenue or FinanceAccountSystemTypes.Expense).Sum(x => x.Balance);
        rows.Add(Row(("Type", "Equity"), ("Account", "EARNINGS"), ("Name", "Unclosed profit/loss"), ("Amount", earnings), ("Base Currency", currency)));
        var assets = rows.Where(x => Equals(x["Type"], "Asset")).Sum(x => (decimal)x["Amount"]!);
        var liabilitiesAndEquity = rows.Where(x => !Equals(x["Type"], "Asset")).Sum(x => (decimal)x["Amount"]!);
        rows.Add(Row(("Type", "Reconciliation"), ("Account", "DIFFERENCE"), ("Name", "Assets less liabilities and equity"), ("Amount", assets - liabilitiesAndEquity), ("Base Currency", currency)));
        return new(["Type", "Account", "Name", "Amount", "Base Currency"], rows);
    }

    private static ReportTable ProfitAndLoss(IReadOnlyList<Movement> data, string currency)
    {
        var rows = data.Where(x => x.AccountType is FinanceAccountSystemTypes.Revenue or FinanceAccountSystemTypes.Expense)
            .GroupBy(x => x.AccountId).OrderBy(x => x.First().AccountNumber).Select(x => Row(("Type", x.First().AccountType),
                ("Account", x.First().AccountNumber), ("Name", x.First().AccountName),
                ("Amount", x.Sum(v => v.AccountType == FinanceAccountSystemTypes.Revenue ? v.Credit - v.Debit : v.Debit - v.Credit)), ("Base Currency", currency))).ToList();
        var profit = rows.Sum(x => Equals(x["Type"], FinanceAccountSystemTypes.Revenue) ? (decimal)x["Amount"]! : -(decimal)x["Amount"]!);
        rows.Add(Row(("Type", "Result"), ("Account", "NET"), ("Name", "Net profit/loss"), ("Amount", profit), ("Base Currency", currency)));
        return new(["Type", "Account", "Name", "Amount", "Base Currency"], rows);
    }

    private static ReportTable CashFlow(IReadOnlyList<Movement> data, DateOnly from, string currency)
    {
        var cash = data.Where(x => x.SystemAccountKey == "CASH").ToList();
        var opening = cash.Where(x => x.Date < from).Sum(x => x.Debit - x.Credit);
        var rows = new List<Dictionary<string, object?>> { Row(("Date", from), ("Journal", "OPENING"), ("Description", "Opening cash and bank"), ("Inflow", 0m), ("Outflow", 0m), ("Balance", opening), ("Base Currency", currency)) };
        var running = opening;
        foreach (var group in cash.Where(x => x.Date >= from).GroupBy(x => x.JournalId))
        {
            var movement = group.Sum(x => x.Debit - x.Credit);
            if (movement == 0) continue;
            running += movement;
            var first = group.First();
            rows.Add(Row(("Date", first.Date), ("Journal", first.JournalNumber), ("Description", first.SourceNumber),
                ("Inflow", Math.Max(movement, 0)), ("Outflow", Math.Max(-movement, 0)), ("Balance", running), ("Base Currency", currency)));
        }
        rows.Add(Row(("Journal", "CLOSING"), ("Description", "Closing cash and bank"),
            ("Inflow", rows.Sum(x => (decimal)x["Inflow"]!)), ("Outflow", rows.Sum(x => (decimal)x["Outflow"]!)), ("Balance", running), ("Base Currency", currency)));
        return new(["Date", "Journal", "Description", "Inflow", "Outflow", "Balance", "Base Currency"], rows);
    }

    private static Dictionary<string, object?> Row(params (string Key, object? Value)[] cells) => cells.ToDictionary(x => x.Key, x => x.Value);
    private sealed record Movement(Guid AccountId, string AccountNumber, string AccountName, string AccountType, string? SystemAccountKey,
        Guid JournalId, string JournalNumber, string? SourceNumber, string Branch, DateOnly Date, decimal Debit, decimal Credit, Guid CompanyId);
}
