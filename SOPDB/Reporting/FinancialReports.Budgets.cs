using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Reporting;

public sealed partial class FinancialReports
{
    private async Task<ReportTable> BudgetAsync(FinancialReportRequest request, ClaimsPrincipal user, bool export, CancellationToken token)
    {
        if (request.From == default || request.To == default || request.From > request.To) throw new InvalidOperationException("Choose a valid budget reporting period and cutoff.");
        foreach (var resource in new[] { PermissionResources.Reporting, PermissionResources.GeneralJournal })
            if (!await permissions.HasPermissionAsync(user, resource, export ? PermissionActions.Export : PermissionActions.View)) throw new UnauthorizedAccessException();
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token) : null;
        await db.ConfigureRecordScopeAsync(user, token);
        using var scope = new RecordCommandScope(db, PermissionResources.GeneralJournal, export ? PermissionActions.Export : PermissionActions.View);
        if (export)
        {
            var required = BudgetService.RequiredFieldKeys.ToArray();
            if (await db.FieldDefinitions.AnyAsync(f => f.Resource == PermissionResources.GeneralJournal && required.Contains(f.FieldKey) && (!f.IsExportable || !f.IsActive), token))
                throw new UnauthorizedAccessException("A required budget source field cannot be exported.");
            foreach (var item in new[] { (PermissionResources.Branch, new[] { "code", "name" }), (PermissionResources.Currency, new[] { "currencyCode" }),
                (PermissionResources.FinanceAccount, new[] { "accountNumber", "name" }), (PermissionResources.Department, new[] { "code", "name" }) })
                if (await db.FieldDefinitions.AnyAsync(f => f.Resource == item.Item1 && item.Item2.Contains(f.FieldKey) && (!f.IsExportable || !f.IsActive), token)) throw new UnauthorizedAccessException("A required budget dimension cannot be exported.");
        }
        var query = db.BudgetVersions.AsNoTracking().Where(x => (!request.BranchId.HasValue || x.BranchId == request.BranchId) &&
            (request.BudgetVersionId.HasValue ? x.Id == request.BudgetVersionId && x.Status != BudgetStatuses.Draft : x.Status == BudgetStatuses.Published));
        var ids = await query.OrderBy(x => x.Code).ThenBy(x => x.RevisionNo).Select(x => x.Id).Take(201).ToArrayAsync(token);
        if (ids.Length > 200) throw new InvalidOperationException("Narrow the budget version or branch filter to at most 200 plans.");
        if (request.BudgetVersionId.HasValue && ids.Length == 0) throw new UnauthorizedAccessException("The budget revision is unavailable in your report scope.");
        var reader = new BudgetService(db, permissions, new GeneralJournalService(db, permissions, new TransactionNumberService(db), new AuditService(db)), new TransactionNumberService(db), new AuditService(db));
        var rows = new List<Dictionary<string, object?>>();
        foreach (var id in ids)
        {
            var budget = await reader.GetAsync(id, request.To, user, token) ?? throw new UnauthorizedAccessException();
            if (export)
            {
                using var exportScope = new RecordCommandScope(db, PermissionResources.GeneralJournal, PermissionActions.Export);
                if (!await db.BudgetVersions.AnyAsync(x => x.Id == id, token)) throw new UnauthorizedAccessException();
                await reader.RequireCompleteActualScopeAsync(budget.Header.BranchId, token, PermissionActions.Export);
            }
            foreach (var line in budget.Lines.Where(x => x.From <= request.To && x.To >= request.From))
            {
                if (request.DepartmentId.HasValue && !line.DepartmentId.HasValue)
                    throw new InvalidOperationException("Whole-branch budget plans cannot be split into department amounts. Clear the department filter or use an explicit departmental plan.");
                if (request.DepartmentId.HasValue && line.DepartmentId != request.DepartmentId) continue;
                rows.Add(new()
                {
                    ["Budget"] = budget.Header.Code + " · " + budget.Header.Name, ["Revision"] = budget.Header.RevisionNo,
                    ["Branch"] = budget.Header.Branch, ["Fiscal Year"] = budget.Header.FiscalYear, ["Currency"] = budget.Header.Currency,
                    ["Period"] = line.Period, ["Period From"] = line.From.ToString("yyyy-MM-dd"), ["Period To"] = line.To.ToString("yyyy-MM-dd"),
                    ["Account"] = line.Account, ["Department"] = line.Department ?? "Whole branch", ["Planned"] = line.Planned,
                    ["Actual"] = line.Actual, ["Reserved"] = line.Reserved, ["Available"] = line.Available,
                    ["Plan less actual"] = line.Planned - line.Actual, ["Actual percent"] = line.Planned == 0 ? null : decimal.Round(100 * line.Actual / line.Planned, 2),
                    ["As Of"] = request.To.ToString("yyyy-MM-dd"), ["BudgetVersionId"] = id, ["BudgetLineId"] = line.Id, ["BranchId"] = budget.Header.BranchId
                });
                if (rows.Count > 10000) throw new InvalidOperationException("Narrow the budget report to at most 10,000 period/account rows.");
            }
        }
        await new AuditService(db).WriteAsync(user, export ? "EXPORT" : "PREVIEW", PermissionResources.Reporting, null,
            "Budget versus actual", after: new { request.From, request.To, request.BranchId, request.DepartmentId, request.BudgetVersionId, Rows = rows.Count }, cancellationToken: token);
        if (transaction is not null) await transaction.CommitAsync(token);
        return new(["Budget", "Revision", "Branch", "Fiscal Year", "Currency", "Period", "Period From", "Period To", "Account", "Department",
            "Planned", "Actual", "Reserved", "Available", "Plan less actual", "Actual percent", "As Of"], rows);
    }
}
