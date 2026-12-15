using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SOPDB.Finance;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Distribution;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Service;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private ClaimsPrincipal? transactionPrincipal;

    private static void ConfigureTransactionOwnership(ModelBuilder builder)
    {
        foreach (var metadata in builder.Model.GetEntityTypes().Where(x =>
                     typeof(ICompanyTransaction).IsAssignableFrom(x.ClrType)).ToList())
        {
            var entity = builder.Entity(metadata.ClrType);
            entity.HasOne(typeof(Branch)).WithMany().HasForeignKey("CompanyId", "BranchId")
                .HasPrincipalKey("CompanyId", "Id").OnDelete(DeleteBehavior.Restrict);
            if (!metadata.GetForeignKeys().Any(x => x.PrincipalEntityType.ClrType == typeof(Branch) &&
                    x.Properties.Count == 1 && x.Properties[0].Name == "BranchId"))
                entity.HasOne(typeof(Branch)).WithMany().HasForeignKey("BranchId").OnDelete(DeleteBehavior.Restrict);
        }
    }

    private void ConfigureTransactionWorkspaceFilters(ModelBuilder builder)
    {
        foreach (var metadata in builder.Model.GetEntityTypes().Where(x =>
                     typeof(ICompanyTransaction).IsAssignableFrom(x.ClrType)).ToList())
        {
            var existing = metadata.GetQueryFilter();
            var record = existing?.Parameters[0] ?? Expression.Parameter(metadata.ClrType, "record");
            var branch = IdExpression(record, "BranchId");
            var company = IdExpression(record, "CompanyId");
            Expression<Func<Guid?, Guid?, bool>> allowed = (b, c) =>
                (!EnforceRecordScope || b.HasValue && c.HasValue) &&
                (!ActiveCompanyId.HasValue || c == ActiveCompanyId) &&
                (!ActiveBranchId.HasValue || b == ActiveBranchId) &&
                (IsTransactionEntry || !HasWorkspaceAccessLimits ||
                    AllowedWorkspaceCompanyIds.Contains(c ?? Guid.Empty) && AllowedWorkspaceBranchIds.Contains(b ?? Guid.Empty));
            // A transfer is owned by its sending branch and visible to both warehouses.
            if (metadata.ClrType == typeof(InventoryTransfer))
                allowed = (b, c) => (!EnforceRecordScope || b.HasValue && c.HasValue) &&
                    (!ActiveCompanyId.HasValue || c == ActiveCompanyId) &&
                    (IsTransactionEntry || !HasWorkspaceAccessLimits || AllowedWorkspaceCompanyIds.Contains(c ?? Guid.Empty));
            var predicate = new ReplaceParameters(new Dictionary<Expression, Expression>
            {
                [allowed.Parameters[0]] = branch, [allowed.Parameters[1]] = company
            }).Visit(allowed.Body)!;
            builder.Entity(metadata.ClrType).HasQueryFilter(Expression.Lambda(
                existing is null ? predicate : Expression.AndAlso(existing.Body, predicate), record));
        }
    }

    private async Task AssignTransactionOwnershipAsync(CancellationToken token)
    {
        var entries = ChangeTracker.Entries<ICompanyTransaction>()
            .Where(x => x.State == EntityState.Added || x.State == EntityState.Modified &&
                (x.Property("BranchId").IsModified || x.Property(nameof(ICompanyTransaction.CompanyId)).IsModified ||
                    !x.Entity.CompanyId.HasValue)).ToArray();
        if (entries.Length == 0) return;

        var branches = new Dictionary<Guid, Branch?>();
        foreach (var entry in entries)
        {
            var branchField = entry.Property("BranchId");
            var branchId = Present(branchField.CurrentValue as Guid?);
            var isNew = entry.State == EntityState.Added;
            var sourceBranch = isNew
                ? Present(await TransactionSourceBranchAsync(entry.Entity, token)) : null;
            if (branchId.HasValue && sourceBranch.HasValue && branchId != sourceBranch)
                throw new OperationalPostingException("Cabang transaksi harus sama dengan cabang sumbernya.");
            branchId ??= sourceBranch;

            if (!branchId.HasValue && isNew)
            {
                branchId = await DefaultTransactionBranchAsync(entry, token);
                if (branchId.HasValue && transactionPrincipal is not null &&
                    TransactionDefaultBranchResource(entry.Entity) is { } resource &&
                    !await RecordScopeGuard.AllowsAsync(this, transactionPrincipal, resource,
                        PermissionActions.Create, branchId, token: token, ignoreWorkspace: true))
                    throw new OperationalPostingException("Branch berada di luar scope pembuatan transaksi.");
            }
            if (!branchId.HasValue)
            {
                // Legacy records with no evidence stay unassigned until explicitly classified.
                if (isNew && (Database.IsRelational() || ScopeUserId != Guid.Empty) || branchField.IsModified ||
                    entry.Property(nameof(ICompanyTransaction.CompanyId)).IsModified)
                    throw new OperationalPostingException("Atur Default Company dan Default Branch pada profil User.");
                continue;
            }

            if (!branches.TryGetValue(branchId.Value, out var branch))
            {
                branch = Branches.Local.FirstOrDefault(x => x.Id == branchId) ??
                    await Branches.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(x => x.Id == branchId, token);
                branches.Add(branchId.Value, branch);
            }
            if (branch is null)
                throw new OperationalPostingException("Branch transaksi tidak valid.");
            var companyField = entry.Property(nameof(ICompanyTransaction.CompanyId));
            if ((isNew || companyField.IsModified) && entry.Entity.CompanyId is { } company && company != branch.CompanyId)
                throw new OperationalPostingException("Company transaksi harus sesuai dengan Branch.");
            branchField.CurrentValue = branchId.Value;
            entry.Entity.CompanyId = branch.CompanyId;
        }
    }

    private async Task<Guid?> TransactionSourceBranchAsync(ICompanyTransaction transaction, CancellationToken token) =>
        transaction switch
        {
            Opportunity row => await BranchOfAsync<Lead>(row.LeadId, token),
            OpportunityActivity row => await BranchOfAsync<Opportunity>(row.OpportunityId, token),
            Quotation row => await BranchOfAsync<Opportunity>(row.OpportunityId, token),
            SalesOrder row => await SalesOrderBranchAsync(row, token),
            SalesGoodsIssue row => await BranchOfAsync<SalesOrder>(row.SalesOrderId, token),
            SupplierBid row => await BranchOfAsync<PurchaseRfq>(row.PurchaseRfqId, token),
            SupplierRefund row => row.BranchId ?? (row.PurchaseReceiptLineId.HasValue ? await RefundBranchAsync(row.PurchaseReceiptLineId.Value, token) : null),
            SupplierRefundOffset row => await BranchOfAsync<SupplierRefund>(row.SupplierRefundId, token),
            PaymentInstrument row => await BranchOfAsync<Payment>(row.PaymentId, token),
            PaymentWithholding row => await BranchOfAsync<Payment>(row.PaymentId, token),
            AdvanceApplication row => await BranchOfAsync<OpenItem>(row.CreditOpenItemId, token),
            ReturnOffset row => await BranchOfAsync<TradeReturn>(row.TradeReturnId, token),
            JournalScheduleOccurrence row => await BranchOfAsync<JournalSchedule>(row.JournalScheduleId, token),
            BudgetCommitment row => await BudgetCommitmentBranchAsync(row.BudgetLineId, token),
            BudgetJournalApplication row => await BranchOfAsync<JournalEntry>(row.JournalEntryId, token),
            InventoryReservation row => await BranchOfAsync<Warehouse>(row.WarehouseId, token),
            InventoryTransfer row => await BranchOfAsync<Warehouse>(row.SourceWarehouseId, token),
            InventoryAdjustment row => await BranchOfAsync<Warehouse>(row.WarehouseId, token),
            InventoryStockCount row => await BranchOfAsync<Warehouse>(row.WarehouseId, token),
            StockLedgerEntry row => await BranchOfAsync<Warehouse>(row.WarehouseId, token),
            StockUnitEvent { BranchId: null } row => await BranchOfAsync<Warehouse>(row.ToWarehouseId ?? row.FromWarehouseId, token),
            ServiceAssignment row => await BranchOfAsync<WorkOrder>(row.WorkOrderId, token),
            _ => null
        };

    private async Task<Guid?> SalesOrderBranchAsync(SalesOrder order, CancellationToken token)
    {
        var warehouseIds = SalesOrderLines.Local.Where(x => x.SalesOrderId == order.Id && x.WarehouseId.HasValue)
            .Select(x => x.WarehouseId!.Value).Distinct().ToArray();
        var branchIds = new HashSet<Guid>();
        foreach (var warehouseId in warehouseIds)
            if (await BranchOfAsync<Warehouse>(warehouseId, token) is { } branchId)
                branchIds.Add(branchId);
        if (branchIds.Count > 1)
            throw new OperationalPostingException("Semua gudang Sales Order harus berada di cabang yang sama.");
        return branchIds.Count == 1 ? branchIds.Single() : await BranchOfAsync<Quotation>(order.QuotationId, token);
    }

    private async Task<Guid?> RefundBranchAsync(Guid lineId, CancellationToken token)
    {
        var receiptId = await PurchaseReceiptLines.IgnoreQueryFilters().Where(x => x.Id == lineId)
            .Select(x => (Guid?)x.PurchaseReceiptId).SingleOrDefaultAsync(token);
        return await BranchOfAsync<PurchaseReceipt>(receiptId, token);
    }

    private async Task<Guid?> BudgetCommitmentBranchAsync(Guid lineId, CancellationToken token)
    {
        var budgetId = await BudgetLines.IgnoreQueryFilters().Where(x => x.Id == lineId)
            .Select(x => (Guid?)x.BudgetVersionId).SingleOrDefaultAsync(token);
        return await BranchOfAsync<BudgetVersion>(budgetId, token);
    }

    private async Task<Guid?> BranchOfAsync<TEntity>(Guid? id, CancellationToken token) where TEntity : class
    {
        if (Present(id) is not { } key) return null;
        var set = Set<TEntity>();
        var local = set.Local.FindEntry(key);
        if (local is not null && Present(local.Property("BranchId").CurrentValue as Guid?) is { } current)
            return current;
        if (local?.State == EntityState.Added && local.Entity is ICompanyTransaction pending)
            return await TransactionSourceBranchAsync(pending, token) ?? await DefaultTransactionBranchAsync(local, token);
        return Model.FindEntityType(typeof(TEntity))!.FindProperty("BranchId")!.ClrType == typeof(Guid)
            ? await set.IgnoreQueryFilters().Where(x => EF.Property<Guid>(x, "Id") == key)
                .Select(x => (Guid?)EF.Property<Guid>(x, "BranchId")).SingleOrDefaultAsync(token)
            : await set.IgnoreQueryFilters().Where(x => EF.Property<Guid>(x, "Id") == key)
                .Select(x => EF.Property<Guid?>(x, "BranchId")).SingleOrDefaultAsync(token);
    }

    private async Task<Guid?> DefaultTransactionBranchAsync(EntityEntry entry, CancellationToken token)
    {
        var actor = entry.Metadata.FindProperty("CreatedBy") is not null
            ? Present(entry.Property("CreatedBy").CurrentValue as Guid?) : null;
        var userId = Present(ScopeUserId) ?? actor;
        if (userId.HasValue)
        {
            var defaults = await ReadTransactionDefaultsAsync(userId.Value, token);
            if (defaults is not null || ScopeUserId != Guid.Empty) return defaults?.BranchId;
        }
        // Seed/import contexts can infer an organization only in a single-branch database.
        var candidates = await Branches.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => x.Id).Take(2).ToListAsync(token);
        return candidates.Count == 1 ? candidates[0] : null;
    }

    private static Guid? Present(Guid? value) => value == Guid.Empty ? null : value;

    private static string? TransactionDefaultBranchResource(ICompanyTransaction transaction) => transaction switch
    {
        Lead => PermissionResources.Lead,
        Opportunity => PermissionResources.Opportunity,
        Quotation => PermissionResources.Quotation,
        SalesOrder => PermissionResources.SalesOrder,
        ServiceCase => PermissionResources.Case,
        SupplierQualificationReview => PermissionResources.SupplierQualification,
        _ => null
    };
}
