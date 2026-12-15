using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;

namespace SOPDB.Persistence;

public sealed record DemoOrganizationRepairResult(int Repaired, IReadOnlyList<string> Unresolved);

public partial class ApplicationDbContext
{
    // Explicit demo maintenance. Invoked only by the versioned demo preparation.
    // Updating classification directly preserves posted amounts and inventory movements.
    public async Task<DemoOrganizationRepairResult> RepairDemoOrganizationAsync(Guid adminId, Guid defaultBranchId,
        CancellationToken token = default)
    {
        if (!await SystemSettings.AnyAsync(x => x.SettingKey == "setup.mode" && x.Value == "Demo", token))
            return new(0, []);
        var branches = await Branches.IgnoreQueryFilters().AsNoTracking().ToDictionaryAsync(x => x.Id, token);
        if (!branches.ContainsKey(defaultBranchId)) throw new InvalidOperationException("Cabang demo tidak tersedia.");
        var owners = await Users.AsNoTracking().Where(x => x.DefaultBranchId != null)
            .ToDictionaryAsync(x => x.Id, x => x.DefaultBranchId!.Value, token);
        var repaired = 0;
        var unresolved = new List<string>();
        var priorities = new[] { "Lead", "Opportunity", "Quotation", "SalesOrder", "ServiceCase", "WorkOrder", "ServiceAssignment" };
        var types = Model.GetEntityTypes().Where(x => typeof(ICompanyTransaction).IsAssignableFrom(x.ClrType))
            .OrderBy(x => Array.IndexOf(priorities, x.ClrType.Name) is var index && index >= 0 ? index : 100)
            .ThenBy(x => x.ClrType.Name).ToArray();
        foreach (var type in types)
        {
            var result = await (Task<DemoOrganizationRepairResult>)typeof(ApplicationDbContext)
                .GetMethod(nameof(RepairDemoTypeAsync), BindingFlags.Instance | BindingFlags.NonPublic)!
                .MakeGenericMethod(type.ClrType).Invoke(this, [adminId, defaultBranchId, branches, owners, token])!;
            repaired += result.Repaired;
            unresolved.AddRange(result.Unresolved);
        }
        return new(repaired, unresolved);
    }

    private async Task<DemoOrganizationRepairResult> RepairDemoTypeAsync<TEntity>(Guid adminId, Guid defaultBranchId,
        Dictionary<Guid, Branch> branches, Dictionary<Guid, Guid> owners, CancellationToken token)
        where TEntity : class, ICompanyTransaction
    {
        var metadata = Model.FindEntityType(typeof(TEntity))!;
        var branchProperty = typeof(TEntity).GetProperty("BranchId")!;
        var idProperty = typeof(TEntity).GetProperty("Id")!;
        var creatorProperty = typeof(TEntity).GetProperty("CreatedBy");
        var versionProperty = typeof(TEntity).GetProperty("Version");
        var repaired = 0;
        var unresolved = new List<string>();
        var rows = await Set<TEntity>().IgnoreQueryFilters().AsNoTracking().ToListAsync(token);
        foreach (var row in rows)
        {
            var id = (Guid)idProperty.GetValue(row)!;
            var previousCompany = row.CompanyId;
            var existing = branchProperty.GetValue(row) as Guid?;
            if (existing.HasValue && row.CompanyId.HasValue)
            {
                if (!branches.TryGetValue(existing.Value, out var original) || original.CompanyId != row.CompanyId)
                    unresolved.Add($"{typeof(TEntity).Name}/{id}: company/cabang bertentangan.");
                continue;
            }
            var branchId = existing ?? await TransactionSourceBranchAsync(row, token);
            var number = typeof(TEntity).GetProperty("Number")?.GetValue(row) as string;
            if (!existing.HasValue && row is SOPMODEL.Entities.Crm.Opportunity &&
                number?.StartsWith("OPP-2026-", StringComparison.Ordinal) == true)
                branchId = defaultBranchId;
            if (!existing.HasValue && row is SOPMODEL.Entities.Service.ServiceCase &&
                number?.StartsWith("DEMO-CASE-", StringComparison.Ordinal) == true &&
                int.TryParse(number["DEMO-CASE-".Length..], out var caseNumber))
                branchId = branches.Values.FirstOrDefault(x => x.CompanyId == branches[defaultBranchId].CompanyId &&
                    x.Code == $"BR{caseNumber:0000}")?.Id ?? defaultBranchId;
            // The initial demo Sales Orders may contain warehouse fixtures in multiple branches.
            if (row is SOPMODEL.Entities.Sales.SalesOrder order && !existing.HasValue)
            {
                var lineBranches = await (from line in SalesOrderLines.IgnoreQueryFilters()
                                          join warehouse in Warehouses.IgnoreQueryFilters() on line.WarehouseId equals warehouse.Id
                                          where line.SalesOrderId == order.Id
                                          select warehouse.BranchId).Distinct().ToArrayAsync(token);
                if (lineBranches.Length > 1)
                {
                    unresolved.Add($"SalesOrder/{id}: gudang lintas cabang pada contoh lama.");
                    continue;
                }
                if (lineBranches.Length == 1) branchId = lineBranches[0];
            }
            var creator = creatorProperty?.GetValue(row) as Guid?;
            branchId ??= creator.HasValue && owners.TryGetValue(creator.Value, out var ownerBranch) ? ownerBranch : defaultBranchId;
            if (!branches.TryGetValue(branchId.Value, out var branch) ||
                row.CompanyId.HasValue && row.CompanyId != branch.CompanyId)
            {
                unresolved.Add($"{typeof(TEntity).Name}/{id}: perlu klasifikasi company/cabang.");
                continue;
            }
            var query = Set<TEntity>().IgnoreQueryFilters().Where(x => EF.Property<Guid>(x, "Id") == id);
            if (Database.IsRelational())
            {
                if (metadata.FindProperty("BranchId")!.IsNullable)
                    await query.ExecuteUpdateAsync(set => set.SetProperty(x => x.CompanyId, branch.CompanyId)
                        .SetProperty(x => EF.Property<Guid?>(x, "BranchId"), branchId), token);
                else
                    await query.ExecuteUpdateAsync(set => set.SetProperty(x => x.CompanyId, branch.CompanyId)
                        .SetProperty(x => EF.Property<Guid>(x, "BranchId"), branchId.Value), token);
            }
            else
            {
                var tracked = await query.SingleAsync(token);
                tracked.CompanyId = branch.CompanyId;
                branchProperty.SetValue(tracked, branchId.Value);
                if (versionProperty is not null)
                    versionProperty.SetValue(tracked, (long)versionProperty.GetValue(tracked)! + 1);
            }
            AuditLogs.Add(new AuditLog { ActorUserId = adminId, ActorName = "Demo organization repair",
                Action = "DEMO_ORGANIZATION_REPAIR", Resource = typeof(TEntity).Name, EntityId = id.ToString(),
                Summary = "Melengkapi klasifikasi organisasi transaksi demo lama.",
                BeforeJson = JsonSerializer.Serialize(new { CompanyId = previousCompany, BranchId = existing }),
                AfterJson = JsonSerializer.Serialize(new { CompanyId = branch.CompanyId, BranchId = branchId }) });
            repaired++;
        }
        await SaveChangesAsync(token);
        return new(repaired, unresolved);
    }
}
