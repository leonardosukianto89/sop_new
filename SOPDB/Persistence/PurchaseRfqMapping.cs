using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<PurchaseRfq> PurchaseRfqs => Set<PurchaseRfq>();
    public DbSet<PurchaseRfqLine> PurchaseRfqLines => Set<PurchaseRfqLine>();
    public DbSet<RfqSupplierInvitation> RfqSupplierInvitations => Set<RfqSupplierInvitation>();
    public DbSet<SupplierBid> SupplierBids => Set<SupplierBid>();
    public DbSet<SupplierBidLine> SupplierBidLines => Set<SupplierBidLine>();
    public DbSet<PurchaseRfqDecision> PurchaseRfqDecisions => Set<PurchaseRfqDecision>();
    public DbSet<RfqPurchaseOrderLink> RfqPurchaseOrderLinks => Set<RfqPurchaseOrderLink>();

    private static void ConfigurePurchaseRfqs(ModelBuilder builder)
    {
        builder.Entity<PurchaseRfq>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();e.HasIndex(x => new { x.CreatedBy, x.IdempotencyKey }).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.BaseCurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierBid>().WithMany().HasForeignKey(x => x.SelectedBidId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseRfqLine>(e =>
        {
            e.HasIndex(x => new { x.PurchaseRfqId, x.PurchaseRequestLineId }).IsUnique();e.HasIndex(x => new { x.PurchaseRfqId, x.LineNumber }).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<PurchaseRfq>().WithMany().HasForeignKey(x => x.PurchaseRfqId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseRequestLine>().WithMany().HasForeignKey(x => x.PurchaseRequestLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<RfqSupplierInvitation>(e =>
        {
            e.HasIndex(x => new { x.PurchaseRfqId, x.SupplierId }).IsUnique();
            e.HasOne<PurchaseRfq>().WithMany().HasForeignKey(x => x.PurchaseRfqId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.InvitedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierBid>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();e.HasIndex(x => new { x.CreatedBy, x.IdempotencyKey }).IsUnique();
            e.HasIndex(x => new { x.PurchaseRfqId, x.SupplierId, x.RevisionNumber }).IsUnique();e.HasIndex(x => x.PreviousBidId).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();e.Property(x => x.ExchangeRateToBase).HasPrecision(28, 12);
            e.HasOne<PurchaseRfq>().WithMany().HasForeignKey(x => x.PurchaseRfqId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierBid>().WithMany().HasForeignKey(x => x.PreviousBidId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ExchangeRate>().WithMany().HasForeignKey(x => x.ExchangeRateSourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PaymentTerm>().WithMany().HasForeignKey(x => x.PaymentTermId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.SubmittedBy).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierBidLine>(e =>
        {
            e.HasIndex(x => new { x.SupplierBidId, x.PurchaseRfqLineId }).IsUnique();
            e.HasOne<SupplierBid>().WithMany().HasForeignKey(x => x.SupplierBidId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseRfqLine>().WithMany().HasForeignKey(x => x.PurchaseRfqLineId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<PurchaseRfqDecision>(e =>
        {
            e.HasIndex(x => new { x.ActorId, x.IdempotencyKey }).IsUnique();
            e.HasOne<PurchaseRfq>().WithMany().HasForeignKey(x => x.PurchaseRfqId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierBid>().WithMany().HasForeignKey(x => x.SupplierBidId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkflowInstance>().WithMany().HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<RfqPurchaseOrderLink>(e =>
        {
            e.HasIndex(x => x.PurchaseOrderId).IsUnique();e.HasIndex(x => new { x.LinkedBy, x.IdempotencyKey }).IsUnique();
            e.HasOne<PurchaseRfq>().WithMany().HasForeignKey(x => x.PurchaseRfqId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SupplierBid>().WithMany().HasForeignKey(x => x.SupplierBidId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.LinkedBy).OnDelete(DeleteBehavior.Restrict);
        });
        foreach (var type in new[] { typeof(PurchaseRfqLine), typeof(SupplierBidLine), typeof(SupplierBid) })
            foreach (var property in type.GetProperties().Where(x => x.PropertyType == typeof(decimal) && x.Name != nameof(SupplierBid.ExchangeRateToBase)))
                builder.Entity(type).Property(property.Name).HasPrecision(19, 6);
        // Preserve converted quote unit prices; final payable amounts still round
        // according to the order currency in the shared purchasing command.
        builder.Entity<PurchaseOrderLine>().Property(x => x.UnitPrice).HasPrecision(22, 6);
    }
}
