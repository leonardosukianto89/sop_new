using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SOPDB.Finance;
using SOPDB.Persistence;
using SOPDB.Reporting;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Reporting;

namespace SOP.Tests;

public sealed partial class PaymentServiceTests
{
    [Fact]
    public async Task Completed_reconciliation_download_is_denied_when_payment_field_export_access_is_revoked()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("control-download-" + Guid.NewGuid()).Options);
        var seed = await SeedReversalAsync(db); seed.User.IsBuiltinAdmin = true;
        var field = new FieldDefinition { Resource = "PAYMENT", FieldKey = "openItem.amount", Name = "Original amount", IsExportable = true };
        db.FieldDefinitions.Add(field); await db.SaveChangesAsync();
        var user = Principal(seed.User); await db.ConfigureRecordScopeAsync(user);
        var definition = new ReportDefinition { Code = "CONTROL-DOWNLOAD", Name = "AR/AP Control Reconciliation", RequiredResource = "GENERAL_JOURNAL", DatasetCode = ReportDatasetCodes.FinancialControlReconciliation, CreatedBy = seed.User.Id };
        var execution = new ReportExecution { Number = "CONTROL-EXECUTION", SnapshotKey = "control-download-fixture", ReportDefinitionId = definition.Id, RequestedBy = seed.User.Id,
            PermissionScopeHash = await ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, definition.DatasetCode) };
        var export = new ReportExport { ReportExecutionId = execution.Id, RequestedBy = seed.User.Id, ExportFormat = "CSV", FileName = "control.csv", ExpiresAt = DateTime.UtcNow.AddHours(1) };
        db.AddRange(definition, execution, export, new ReportArtifact { ReportExportId = export.Id, Status = "Completed" }); await db.SaveChangesAsync();
        var folder = Path.Combine(Path.GetTempPath(), "sop-control-download-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, export.Id.ToString("N") + ".csv"), "private reconciliation snapshot");
            var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Reports:StoragePath"] = folder }).Build();
            var page = new SOP.Pages.Reports.DownloadModel(db, new AllowAllPermissionChecker(), configuration, new SOPDB.Services.AuditService(db))
            { PageContext = new() { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = user } } };
            Assert.IsType<Microsoft.AspNetCore.Mvc.PhysicalFileResult>(await page.OnGetAsync(export.Id, default));
            field.IsExportable = false; await db.SaveChangesAsync();
            Assert.IsType<Microsoft.AspNetCore.Mvc.ForbidResult>(await page.OnGetAsync(export.Id, default));
            Assert.Equal(1, export.DownloadCount);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public async Task Reconciliation_intersects_complete_branch_grants_checks_export_scope_and_invalidates_only_affected_report_fingerprints()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("control-access-" + Guid.NewGuid()).Options);
        var seed = await SeedReversalAsync(db);
        var other = new Branch { Code = "CONTROL-OTHER", Name = "Other branch", CompanyId = seed.Branch.CompanyId };
        var master = new ApplicationRole { Code = "REC-MASTER", Name = "Reconciliation reference reader" };
        var payment = new ApplicationRole { Code = "REC-PAYMENT", Name = "Reconciliation payment reader" };
        var journal = new ApplicationRole { Code = "REC-JOURNAL", Name = "Reconciliation journal reader" };
        var paymentExport = new ApplicationRole { Code = "REC-EXPORT", Name = "Other branch exporter" };
        db.Add(other); db.AddRange(master, payment, journal, paymentExport); seed.User.PrimaryRoleId = master.Id;
        foreach (var role in new[] { master, payment, journal, paymentExport })
        {
            db.UserRoles.Add(new() { UserId = seed.User.Id, RoleId = role.Id });
            db.UserRoleScopePolicies.Add(new() { UserId = seed.User.Id, RoleId = role.Id, DimensionType = "OWNERSHIP", ScopeMode = "ALL" });
        }
        void Grant(ApplicationRole role, string resource, string action = "VIEW") => db.RolePermissions.Add(new() { RoleId = role.Id, Resource = resource, Action = action, IsAllowed = true });
        foreach (var resource in new[] { "REPORTING", "FINANCE_ACCOUNT", "BRANCH" }) Grant(master, resource);
        Grant(master, "REPORTING", "EXPORT"); Grant(payment, "PAYMENT"); Grant(journal, "GENERAL_JOURNAL"); Grant(journal, "GENERAL_JOURNAL", "EXPORT"); Grant(paymentExport, "PAYMENT", "EXPORT");
        var masterScope = new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = master.Id, DimensionType = "BRANCH", ScopeMode = "ALL" };
        var payScope = new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = payment.Id, DimensionType = "BRANCH", ScopeMode = "SELECTED" };
        var journalScope = new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = journal.Id, DimensionType = "BRANCH", ScopeMode = "SELECTED" };
        var exportScope = new UserRoleScopePolicy { UserId = seed.User.Id, RoleId = paymentExport.Id, DimensionType = "BRANCH", ScopeMode = "SELECTED" };
        db.AddRange(masterScope, payScope, journalScope, exportScope);
        db.UserRoleScopeValues.AddRange(new() { ScopePolicyId = payScope.Id, ScopeId = seed.Branch.Id },
            new() { ScopePolicyId = journalScope.Id, ScopeId = other.Id }, new() { ScopePolicyId = exportScope.Id, ScopeId = other.Id });
        var definitions = new Dictionary<string, string[]>
        {
            ["PAYMENT"] = ["openItem.number", "openItem.type", "openItem.date", "openItem.currency", "openItem.amount", "openItem.settled", "openItem.outstanding"],
            ["GENERAL_JOURNAL"] = ["postingDate", "branchId", "sourceNumber", "line.financeAccountId", "line.debitAmount", "line.creditAmount", "line.exchangeRateSnapshot"],
            ["BRANCH"] = ["code", "name"]
        };
        foreach (var resource in definitions)
            foreach (var key in resource.Value)
            {
                var field = new FieldDefinition { Resource = resource.Key, FieldKey = key, Name = key };
                db.FieldDefinitions.Add(field); db.RoleFieldAccesses.Add(new() { RoleId = master.Id, FieldDefinitionId = field.Id,
                    TableVisible = true, FormVisible = true, CanViewUnmasked = true });
            }
        db.OpenItems.Add(new() { Number = "SECRET-OTHER", SourceNumber = "SECRET-NOT-IN-REPORT", BranchId = other.Id, BusinessPartnerId = seed.Partner.Id,
            CurrencyId = seed.Currency.Id, DocumentDate = new(2026, 7, 1), DueDate = new(2026, 7, 31), OriginalAmount = 999 });
        await db.SaveChangesAsync(); var user = Principal(seed.User); var service = new FinanceControlReconciliationService(db, new PermissionChecker(db));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(2026, 7, 31), user));
        journalScope.ScopeMode = "ALL"; await db.SaveChangesAsync();
        var report = await service.ReadAsync(new(2026, 7, 31), user);
        Assert.Equal(2, report.Rows.Count); Assert.All(report.Rows, x => Assert.Equal(seed.Branch.Id, x.Balance.BranchId));
        Assert.Single(report.Sources); Assert.Equal(100, report.Sources[0].OriginalAmount); Assert.DoesNotContain(report.Sources, x => x.Document == "SECRET-NOT-IN-REPORT");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(2026, 7, 31), user, other.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(2026, 7, 31), user, export: true));
        var oldHash = await ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default);
        Assert.Equal(oldHash, await ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, ReportDatasetCodes.FinancialLedger));
        var controlHash = await ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, ReportDatasetCodes.FinancialControlReconciliation);
        var amount = await db.FieldDefinitions.SingleAsync(x => x.Resource == "PAYMENT" && x.FieldKey == "openItem.amount");
        amount.IsSensitive = true; (await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == master.Id && x.FieldDefinitionId == amount.Id)).CanViewUnmasked = false;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(2026, 7, 31), user));
        Assert.Equal(oldHash, await ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, ReportDatasetCodes.FinancialLedger));
        Assert.NotEqual(controlHash, await ReportPermissionFingerprint.GetAsync(db, user, "GENERAL_JOURNAL", default, ReportDatasetCodes.FinancialControlReconciliation));
        amount.IsSensitive = false;
        var branchName = await db.FieldDefinitions.SingleAsync(x => x.Resource == "BRANCH" && x.FieldKey == "name");
        (await db.RoleFieldAccesses.SingleAsync(x => x.RoleId == master.Id && x.FieldDefinitionId == branchName.Id)).TableVisible = false;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ReadAsync(new(2026, 7, 31), user));
    }
}
