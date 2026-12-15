using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public static class MasterArchiveRules
{
    public static async Task<string?> BlockReasonAsync(ApplicationDbContext db, object entity, CancellationToken token = default)
    {
        if (entity is TaxCode tax && await db.TaxRateVersions.AnyAsync(x => x.TaxCodeId == tax.Id && x.Status == TaxRateStatuses.Published, token))
            return "Tax Code dengan Published rate tidak dapat dihapus.";
        if (entity is BusinessPartnerGroup group && await db.BusinessPartners.AnyAsync(x => x.IsActive &&
                (x.CustomerGroupId == group.Id || x.SupplierGroupId == group.Id), token))
            return "Business Partner Group masih dipakai partner aktif dan tidak dapat diarsipkan.";
        return null;
    }
}
