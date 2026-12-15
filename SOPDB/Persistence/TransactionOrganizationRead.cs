using System.Reflection;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;

namespace SOPDB.Persistence;

public sealed record TransactionOrganization(string? Company, string? Branch);

public partial class ApplicationDbContext
{
    public Task<TransactionOrganization?> ReadTransactionOrganizationAsync(
        string entityName, Guid id, CancellationToken token = default)
    {
        var entity = Model.GetEntityTypes().SingleOrDefault(x => x.ClrType.Name == entityName &&
            typeof(ICompanyTransaction).IsAssignableFrom(x.ClrType));
        if (entity is null || id == Guid.Empty) return Task.FromResult<TransactionOrganization?>(null);

        return (Task<TransactionOrganization?>)typeof(ApplicationDbContext)
            .GetMethod(nameof(ReadOrganizationAsync), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(entity.ClrType).Invoke(this, [id, token])!;
    }

    private async Task<TransactionOrganization?> ReadOrganizationAsync<TEntity>(Guid id, CancellationToken token)
        where TEntity : class, ICompanyTransaction
    {
        // Resolve master labels only after the transaction itself passed record scope.
        var transaction = Set<TEntity>().AsNoTracking().Where(x => EF.Property<Guid>(x, "Id") == id);
        var branchNullable = Model.FindEntityType(typeof(TEntity))!.FindProperty("BranchId")!.IsNullable;
        var owner = branchNullable
            ? await transaction.Select(x => new OrganizationIds(x.CompanyId, EF.Property<Guid?>(x, "BranchId"))).SingleOrDefaultAsync(token)
            : await transaction.Select(x => new OrganizationIds(x.CompanyId, EF.Property<Guid>(x, "BranchId"))).SingleOrDefaultAsync(token);
        if (owner is null) return null;
        if (!owner.CompanyId.HasValue || !owner.BranchId.HasValue)
            return new TransactionOrganization(null, null);

        return await (
            from branch in Branches.IgnoreQueryFilters().AsNoTracking()
            join company in Companies.AsNoTracking() on branch.CompanyId equals company.Id
            where branch.Id == owner.BranchId && company.Id == owner.CompanyId
            select new TransactionOrganization(company.Code + " · " + company.DisplayName, branch.Code + " · " + branch.Name)
            ).SingleOrDefaultAsync(token);
    }

    private sealed record OrganizationIds(Guid? CompanyId, Guid? BranchId);
}
