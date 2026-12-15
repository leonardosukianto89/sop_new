using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Reporting;

public static class ReportPermissionFingerprint
{
    public static async Task<string> GetAsync(ApplicationDbContext db, ClaimsPrincipal user, string resource, CancellationToken token, string? datasetCode = null)
    {
        var policy = await new FieldAccessService(db).GetPolicyAsync(user, resource, cancellationToken: token);
        var id = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var roles = await db.UserRoles.Where(x => x.UserId == id).Select(x => x.RoleId).OrderBy(x => x).ToListAsync(token);
        var scopes = await db.UserRoleScopePolicies.Where(x => x.UserId == id && roles.Contains(x.RoleId)).OrderBy(x => x.Id).ToListAsync(token);
        var scopeIds = scopes.Select(x => x.Id).ToArray();
        var values = await db.UserRoleScopeValues.Where(x => scopeIds.Contains(x.ScopePolicyId)).OrderBy(x => x.Id).ToListAsync(token);
        var resources = resource == PermissionResources.GeneralJournal
            ? new[] { resource, PermissionResources.Reporting, PermissionResources.FinanceAccount }
            : new[] { resource, PermissionResources.Reporting };
        var grants = await db.RolePermissions.Where(x => roles.Contains(x.RoleId) && resources.Contains(x.Resource))
            .OrderBy(x => x.Id).ToListAsync(token);
        var accountPolicy = resource == PermissionResources.GeneralJournal
            ? await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.FinanceAccount, cancellationToken: token) : null;
        var json = JsonSerializer.Serialize(new { User = id, Roles = roles, Scopes = scopes, Values = values, Grants = grants, Fields = policy.Rules.OrderBy(x => x.Key), AccountFields = accountPolicy?.Rules.OrderBy(x => x.Key) });
        if (CustomReportDatasets.IsCustom(datasetCode))
        {
            var setting = await CustomReportDatasets.FindAsync(db, datasetCode!, token);
            var relation = CustomReportDatasets.Relations.SingleOrDefault(x => x.Code == setting?.Value);
            var allowed = relation is not null && await CustomReportDatasets.CanReadAsync(db, user, relation, token);
            json += JsonSerializer.Serialize(new { datasetCode, setting?.Value, allowed });
        }
        // Keep all existing fingerprints byte-compatible. These two datasets
        // additionally contain protected payment amounts and branch labels.
        if (datasetCode is SOPMODEL.Entities.Reporting.ReportDatasetCodes.FinancialControlReconciliation or SOPMODEL.Entities.Reporting.ReportDatasetCodes.FinancialControlSources)
        {
            var extraResources = new[] { PermissionResources.Payment, PermissionResources.Branch, PermissionResources.Currency };
            var extraGrants = await db.RolePermissions.Where(x => roles.Contains(x.RoleId) && extraResources.Contains(x.Resource)).OrderBy(x => x.Id).ToListAsync(token);
            var paymentFields = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Payment, cancellationToken: token);
            var branchFields = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Branch, cancellationToken: token);
            var currencyFields = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Currency, cancellationToken: token);
            var definitions = await db.FieldDefinitions.AsNoTracking().Where(x => extraResources.Contains(x.Resource) || x.Resource == PermissionResources.GeneralJournal)
                .OrderBy(x => x.Id).Select(x => new { x.Id, x.Resource, x.FieldKey, x.IsActive, x.IsExportable }).ToListAsync(token);
            json += JsonSerializer.Serialize(new { Dataset = datasetCode, Grants = extraGrants, PaymentFields = paymentFields.Rules.OrderBy(x => x.Key),
                BranchFields = branchFields.Rules.OrderBy(x => x.Key), CurrencyFields = currencyFields.Rules.OrderBy(x => x.Key), Definitions = definitions });
        }
        if (datasetCode == SOPMODEL.Entities.Reporting.ReportDatasetCodes.FinancialBudgetActual)
        {
            var extraResources = new[] { PermissionResources.GeneralJournal, PermissionResources.Branch, PermissionResources.Currency, PermissionResources.Department, PermissionResources.FinanceAccount };
            var extraGrants = await db.RolePermissions.Where(x => roles.Contains(x.RoleId) && extraResources.Contains(x.Resource)).OrderBy(x => x.Id).ToListAsync(token);
            var fields = new Dictionary<string, object>();
            foreach (var extra in extraResources) fields[extra] = (await new FieldAccessService(db).GetPolicyAsync(user, extra, cancellationToken: token)).Rules.OrderBy(x => x.Key).ToArray();
            var definitions = await db.FieldDefinitions.AsNoTracking().Where(x => extraResources.Contains(x.Resource)).OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Resource, x.FieldKey, x.IsActive, x.IsExportable }).ToListAsync(token);
            json += JsonSerializer.Serialize(new { Dataset = datasetCode, Grants = extraGrants, Fields = fields, Definitions = definitions });
        }
        if (datasetCode == SOPMODEL.Entities.Reporting.ReportDatasetCodes.FinancialWithholding)
        {
            var extraResources = SOPDB.Finance.WithholdingReadPolicy.Fields.Keys.Append(PermissionResources.Branch).ToArray();
            var extraGrants = await db.RolePermissions.Where(x => roles.Contains(x.RoleId) && extraResources.Contains(x.Resource)).OrderBy(x => x.Id).ToListAsync(token);
            var fields = new Dictionary<string, object>();
            foreach (var extra in extraResources) fields[extra] = (await new FieldAccessService(db).GetPolicyAsync(user, extra, cancellationToken: token)).Rules.OrderBy(x => x.Key).ToArray();
            var definitions = await db.FieldDefinitions.AsNoTracking().Where(x => extraResources.Contains(x.Resource)).OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Resource, x.FieldKey, x.IsActive, x.IsExportable }).ToListAsync(token);
            json += JsonSerializer.Serialize(new { Dataset = datasetCode, Grants = extraGrants, Fields = fields, Definitions = definitions });
        }
        if (datasetCode == SOPMODEL.Entities.Reporting.ReportDatasetCodes.FinancialFxValuations)
        {
            var extraResources=new[]{PermissionResources.Payment,PermissionResources.GeneralJournal,PermissionResources.Branch,PermissionResources.Currency,PermissionResources.BusinessPartner,PermissionResources.FinanceAccount,PermissionResources.ExchangeRate};
            var extraGrants=await db.RolePermissions.Where(x=>roles.Contains(x.RoleId)&&extraResources.Contains(x.Resource)).OrderBy(x=>x.Id).ToListAsync(token);
            var fields=new Dictionary<string,object>();foreach(var extra in extraResources)fields[extra]=(await new FieldAccessService(db).GetPolicyAsync(user,extra,cancellationToken:token)).Rules.OrderBy(x=>x.Key).ToArray();
            var definitions=await db.FieldDefinitions.AsNoTracking().Where(x=>extraResources.Contains(x.Resource)).OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Resource,x.FieldKey,x.IsActive,x.IsExportable}).ToListAsync(token);
            json+=JsonSerializer.Serialize(new{Dataset=datasetCode,Grants=extraGrants,Fields=fields,Definitions=definitions});
        }
        // Preserve historical fingerprints while the user has no explicit selection.
        if (db.ActiveCompanyId.HasValue || db.ActiveBranchId.HasValue)
            json += JsonSerializer.Serialize(new { db.ActiveCompanyId, db.ActiveBranchId });
        var companies = await db.UserCompanyAccesses.Where(x => x.UserId == id).Select(x => x.CompanyId).OrderBy(x => x).ToArrayAsync(token);
        var branches = await db.UserBranchAccesses.Where(x => x.UserId == id).Select(x => x.BranchId).OrderBy(x => x).ToArrayAsync(token);
        var partners = await db.UserBusinessPartnerAccesses.Where(x => x.UserId == id).Select(x => x.BusinessPartnerId).OrderBy(x => x).ToArrayAsync(token);
        if (companies.Length + branches.Length + partners.Length > 0)
            json += JsonSerializer.Serialize(new { Companies = companies, Branches = branches, Partners = partners });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }
}
