using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPDB.Security;

namespace SOPDB.Finance;

public static class WithholdingReadPolicy
{
    public static readonly IReadOnlyDictionary<string, string[]> Fields = new Dictionary<string, string[]>
    {
        [PermissionResources.Payment] = ["number", "direction", "status", "amount", "branchId", "businessPartnerId", "currencyId", "transactionDate", "allocation.amount", "allocation.openItemId",
            "openItem.number", "openItem.type", "openItem.date", "openItem.currency", "openItem.amount",
            "withholding.taxCodeId", "withholding.taxDate", "withholding.consideration", "withholding.amount", "withholding.certificateReference", "withholding.taxId"],
        [PermissionResources.TaxCode] = ["code", "name", "governmentCode", "taxType", "ratePercentage", "taxableBaseNumerator", "taxableBaseDenominator", "receivableAccountId", "payableAccountId"],
        [PermissionResources.FinanceAccount] = ["accountNumber", "name"],
        [PermissionResources.Company] = ["legalName", "taxId"],
        [PermissionResources.BusinessPartner] = ["name", "taxId"]
    };

    public static async Task CheckAsync(ApplicationDbContext db, IPermissionChecker permissions, ClaimsPrincipal user,
        string action = PermissionActions.View, bool editing = false, bool export = false, CancellationToken token = default)
    {
        foreach (var resource in Fields.Keys)
            if (!await permissions.HasPermissionAsync(user, resource, resource == PermissionResources.Payment ? action : PermissionActions.View))
                throw new UnauthorizedAccessException("Withholding requires access to its payment, Tax Code, accounts and taxpayer identities.");
        if (export && !await permissions.HasPermissionAsync(user, PermissionResources.Payment, PermissionActions.Export)) throw new UnauthorizedAccessException();
        await db.ConfigureRecordScopeAsync(user, token);
        foreach (var pair in Fields)
        {
            if (!await db.FieldDefinitions.AnyAsync(x => x.Resource == pair.Key, token)) continue;
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, pair.Key, cancellationToken: token);
            var exportable = export ? await db.FieldDefinitions.Where(x => x.Resource == pair.Key && x.IsActive && x.IsExportable).Select(x => x.FieldKey).ToArrayAsync(token) : [];
            foreach (var key in pair.Value)
                if (!policy.Rules.TryGetValue(key, out var rule) || !rule.FormVisible || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked ||
                    editing && key.StartsWith("withholding.", StringComparison.Ordinal) && !policy.CanEdit(key) || export && !exportable.Contains(key))
                    throw new UnauthorizedAccessException("Withholding requires access to its unmasked amounts, rates, account mappings and certificate identities.");
        }
    }
}
