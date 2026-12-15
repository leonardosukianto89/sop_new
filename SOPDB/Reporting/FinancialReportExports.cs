using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Reporting;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Reporting;

namespace SOPDB.Reporting;

public sealed class FinancialReportExports(ApplicationDbContext db, IReportingService reporting, IPermissionChecker permissions)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> DefinitionLocks = new();
    public async Task<ReportRunResult> QueueAsync(FinancialReportRequest request, string format, ClaimsPrincipal user, CancellationToken token)
    {
        var preset = FinancialReports.Definitions.SingleOrDefault(x => x.Code == request.Report);
        if (preset is null || format is not "CSV" and not "XLSX" and not "PDF") return ReportRunResult.Failure("Invalid financial export request.");
        if (!await permissions.HasPermissionAsync(user, "REPORTING", "EXPORT") || !await permissions.HasPermissionAsync(user, "GENERAL_JOURNAL", "EXPORT"))
            return ReportRunResult.Failure("Financial report export is not permitted.");
        if (request.Report is "ar-ap-controls" or "ar-ap-sources")
            await new SOPDB.Finance.FinanceControlReconciliationService(db, permissions).ReadAsync(request.To, user, request.BranchId, export: true, token: token);
        if (request.Report is "withholding" or "budget-actual" or "fx-valuations") await new FinancialReports(db, permissions).RunAsync(request, user, export: true, token: token);
        var actor = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var code = "FIN-" + request.Report.ToUpperInvariant();
        var gate = DefinitionLocks.GetOrAdd(code, _ => new SemaphoreSlim(1, 1));
        Guid definitionId;
        await gate.WaitAsync(token);
        try
        {
            var definition = await db.ReportDefinitions.SingleOrDefaultAsync(x => x.Code == code && !x.IsDeleted, token);
            if (definition is null)
            {
                definition = new ReportDefinition
                {
                    Code = code, Name = preset.Name, DatasetCode = FinancialReports.DatasetCodes[request.Report], RequiredResource = "GENERAL_JOURNAL",
                    IsSystem = true, ReportType = "System", Status = "Published", PreviewRowLimit = 1000,
                    TestedAt = DateTime.UtcNow, TestedBy = actor, PublishedAt = DateTime.UtcNow, PublishedBy = actor, CreatedBy = actor, UpdatedBy = actor
                };
                db.ReportDefinitions.Add(definition);
                await db.SaveChangesAsync(token);
            }
            if (definition.DatasetCode != FinancialReports.DatasetCodes[request.Report] || definition.RequiredResource != "GENERAL_JOURNAL")
                return ReportRunResult.Failure("Financial report code is already used by another definition.");
            definitionId = definition.Id;
        }
        finally { gate.Release(); }
        return await reporting.ExportAsync(new(definitionId, null, request.To,
            JsonSerializer.Serialize(new { from = request.From.ToString("yyyy-MM-dd"), branchId = request.BranchId, departmentId = request.DepartmentId, budgetVersionId = request.BudgetVersionId }), format), user, token);
    }
}
