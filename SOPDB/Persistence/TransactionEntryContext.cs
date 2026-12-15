using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Security;
using SOPMODEL.Entities;

namespace SOPDB.Persistence;

public sealed record TransactionEntryDefaults(
    Guid CompanyId, Guid BranchId, Guid CurrencyId, Guid? WarehouseId, string Timezone);

public partial class ApplicationDbContext
{
    internal bool IsTransactionEntry { get; private set; }

    // Only creation commands and their reference pickers use this scope.
    // All role, record and field permissions continue to apply.
    public IDisposable BeginTransactionEntry() => new TransactionEntryScope(this);

    public async Task<TransactionEntryDefaults?> ReadTransactionDefaultsAsync(
        ClaimsPrincipal principal, CancellationToken token = default) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)
            ? await ReadTransactionDefaultsAsync(actor, token) : null;

    public async Task<Guid> ResolveTransactionEntryBranchAsync(Guid branchId, ClaimsPrincipal principal,
        string resource, CancellationToken token = default)
    {
        if (branchId == Guid.Empty)
            branchId = (await ReadTransactionDefaultsAsync(principal, token))?.BranchId ?? Guid.Empty;
        if (branchId == Guid.Empty || ScopeUserId != Guid.Empty &&
            !await RecordScopeGuard.AllowsAsync(this, principal, resource, PermissionActions.Create,
                branchId, token: token, ignoreWorkspace: true))
            return Guid.Empty;
        return branchId;
    }

    private Task<TransactionEntryDefaults?> ReadTransactionDefaultsAsync(Guid actor, CancellationToken token) => (
        from user in Users.AsNoTracking()
        join branch in Branches.IgnoreQueryFilters().AsNoTracking() on user.DefaultBranchId equals branch.Id
        join company in Companies.IgnoreQueryFilters().AsNoTracking() on branch.CompanyId equals company.Id
        where user.Id == actor && user.Status == UserStatuses.Active && !user.IsDeleted &&
              branch.IsActive && company.IsActive && !company.IsDeleted &&
              (!user.DefaultCompanyId.HasValue || user.DefaultCompanyId == company.Id)
        select new TransactionEntryDefaults(company.Id, branch.Id, company.BaseCurrencyId,
            Warehouses.IgnoreQueryFilters().Any(x => x.Id == user.DefaultWarehouseId && x.IsActive && x.BranchId == branch.Id)
                ? user.DefaultWarehouseId : null, company.Timezone)
        ).SingleOrDefaultAsync(token);

    private sealed class TransactionEntryScope : IDisposable
    {
        private readonly ApplicationDbContext db;
        private readonly bool previousEntry;
        private readonly Guid? company;
        private readonly Guid? branch;

        public TransactionEntryScope(ApplicationDbContext db)
        {
            this.db = db;
            previousEntry = db.IsTransactionEntry;
            company = db.ActiveCompanyId;
            branch = db.ActiveBranchId;
            db.IsTransactionEntry = true;
            db.ActiveCompanyId = null;
            db.ActiveBranchId = null;
        }

        public void Dispose()
        {
            db.IsTransactionEntry = previousEntry;
            db.ActiveCompanyId = company;
            db.ActiveBranchId = branch;
        }
    }
}
