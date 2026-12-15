using Microsoft.EntityFrameworkCore;
using SOPDB.Persistence;

namespace SOPDB.Services;

public static class UserTransactionDefaultPolicy
{
    public static async Task<Guid?> ValidateAsync(ApplicationDbContext db, Guid? companyId, Guid? branchId,
        Guid? warehouseId, CancellationToken token = default)
    {
        if (!companyId.HasValue && !branchId.HasValue && !warehouseId.HasValue) return null;

        using var entry = db.BeginTransactionEntry();
        if (branchId.HasValue)
        {
            var companyOfBranch = await db.Branches.AsNoTracking().Where(x => x.Id == branchId && x.IsActive)
                .Select(x => (Guid?)x.CompanyId).SingleOrDefaultAsync(token);
            if (!companyOfBranch.HasValue || companyId.HasValue && companyId != companyOfBranch)
                throw new InvalidOperationException("Default Branch harus berada dalam Default Company yang dipilih.");
            companyId = companyOfBranch;
        }
        if (companyId.HasValue && !await db.Companies.AsNoTracking().AnyAsync(
                x => x.Id == companyId && x.IsActive && !x.IsDeleted, token))
            throw new InvalidOperationException("Default Company tidak valid.");
        if (warehouseId.HasValue && !await (
                from warehouse in db.Warehouses.AsNoTracking()
                join branch in db.Branches.AsNoTracking() on warehouse.BranchId equals branch.Id
                where warehouse.Id == warehouseId && warehouse.IsActive && branch.IsActive &&
                    (!branchId.HasValue || branch.Id == branchId) &&
                    (!companyId.HasValue || branch.CompanyId == companyId)
                select warehouse.Id).AnyAsync(token))
            throw new InvalidOperationException("Default Warehouse harus sesuai dengan Default Company dan Default Branch.");
        return companyId;
    }
}
