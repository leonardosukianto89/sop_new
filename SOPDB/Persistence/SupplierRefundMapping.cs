using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<SupplierRefund> SupplierRefunds => Set<SupplierRefund>();
    public DbSet<SupplierRefundOffset> SupplierRefundOffsets => Set<SupplierRefundOffset>();
    public DbSet<SupplierRefundLine> SupplierRefundLines => Set<SupplierRefundLine>();

    private static void ConfigureSupplierRefunds(ModelBuilder builder)
    {
        builder.Entity<SupplierRefundLine>(entity =>
        {
            entity.HasIndex(x => new { x.SupplierRefundId, x.SupplierInvoiceLineId }).IsUnique();
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.Property(x => x.OriginalUnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.NewUnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.Amount).HasPrecision(19, 4);
            entity.HasOne<SupplierRefund>().WithMany().HasForeignKey(x => x.SupplierRefundId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<SupplierInvoiceLine>().WithMany().HasForeignKey(x => x.SupplierInvoiceLineId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierRefund>(entity =>
        {
            entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Quantity).HasPrecision(19, 6);
            entity.Property(x => x.OriginalUnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.NewUnitPrice).HasPrecision(19, 4);
            entity.Property(x => x.TotalAmount).HasPrecision(19, 4);
            entity.HasOne<PurchaseReceiptLine>().WithMany()
                .HasForeignKey(x => x.PurchaseReceiptLineId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupplierRefundOffset>(entity =>
        {
            entity.Property(x => x.Amount).HasPrecision(19, 4);
            entity.HasOne<SupplierRefund>().WithMany()
                .HasForeignKey(x => x.SupplierRefundId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<OpenItem>().WithMany()
                .HasForeignKey(x => x.TargetOpenItemId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
