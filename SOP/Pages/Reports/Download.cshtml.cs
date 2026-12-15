using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPDB.Services;

namespace SOP.Pages.Reports;

public sealed class DownloadModel(ApplicationDbContext db, IPermissionChecker permissions, IConfiguration configuration, AuditService audit) : PageModel
{
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Reporting, PermissionActions.Export)) return Forbid();
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Forbid();
        var export = await db.ReportExports.SingleOrDefaultAsync(x => x.Id == id && x.RequestedBy == userId, cancellationToken);
        if (export is null) return NotFound();
        var artifact = await db.ReportArtifacts.AsNoTracking().SingleOrDefaultAsync(x => x.ReportExportId == id, cancellationToken);
        if (artifact?.Status != "Completed" || export.ExpiresAt <= DateTime.UtcNow) return StatusCode(409, "Export is not ready or has expired. Please generate a new export.");
        var definition = await (from e in db.ReportExecutions join d in db.ReportDefinitions on e.ReportDefinitionId equals d.Id
            where e.Id == export.ReportExecutionId select d).SingleAsync(cancellationToken);
        if (!await permissions.HasPermissionAsync(User, definition.RequiredResource, PermissionActions.View)) return Forbid();
        if (FinancialReports.DatasetCodes.Values.Contains(definition.DatasetCode) &&
            (!await permissions.HasPermissionAsync(User, PermissionResources.GeneralJournal, PermissionActions.Export) ||
             !await permissions.HasPermissionAsync(User, PermissionResources.FinanceAccount, PermissionActions.View))) return Forbid();
        var execution = await db.ReportExecutions.AsNoTracking().SingleAsync(x => x.Id == export.ReportExecutionId, cancellationToken);
        if (execution.PermissionScopeHash != await ReportPermissionFingerprint.GetAsync(db, User, definition.RequiredResource, cancellationToken, definition.DatasetCode)) return Forbid();
        var path = Path.Combine(ReportExportWorker.Root(configuration), export.Id.ToString("N") + "." + export.ExportFormat.ToLowerInvariant());
        if (!System.IO.File.Exists(path)) return NotFound();
        export.DownloadCount++;
        export.LastDownloadedAt = DateTime.UtcNow;
        export.Version++;
        await audit.WriteAsync(User, "DOWNLOAD", PermissionResources.Reporting, id.ToString(), "Downloaded " + export.FileName, cancellationToken: cancellationToken);
        Response.Headers.CacheControl = "no-store";
        var contentType = export.ExportFormat == "PDF" ? "application/pdf" : export.ExportFormat == "XLSX" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv; charset=utf-8";
        return PhysicalFile(path, contentType, export.FileName);
    }
}
