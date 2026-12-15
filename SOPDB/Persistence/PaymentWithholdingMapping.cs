using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<PaymentWithholding> PaymentWithholdings => Set<PaymentWithholding>();
    public DbSet<WithholdingCertificateEvent> WithholdingCertificateEvents => Set<WithholdingCertificateEvent>();

    private void ConfigurePaymentWithholdings(ModelBuilder builder)
    {
        builder.Entity<Payment>().Property(x => x.WithholdingAmount).HasPrecision(19, 4);
        builder.Entity<Payment>().Ignore(x => x.NetPaymentAmount);
        builder.Entity<PaymentAllocation>().Property(x => x.WithholdingAmount).HasPrecision(19, 4);
        builder.Entity<PaymentAllocation>().Ignore(x => x.NetCashAllocationAmount);
        builder.Entity<PaymentWithholding>(e =>
        {
            e.ToTable("PaymentWithholdings");
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.RequestId).IsUnique();
            e.HasIndex(x => new { x.PaymentAllocationId, x.TaxCodeId, x.ArchiveKey }).IsUnique();
            e.HasIndex(x => new { x.TaxDate, x.Status });
            e.Property(x => x.Version).IsConcurrencyToken();
            foreach (var name in new[] { nameof(PaymentWithholding.GrossAllocationAmount), nameof(PaymentWithholding.ConsiderationAmount), nameof(PaymentWithholding.TaxableBase), nameof(PaymentWithholding.Amount) })
                e.Property<decimal>(name).HasPrecision(19, 4);
            e.Property(x => x.ExchangeRateSnapshot).HasPrecision(19, 8);
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PaymentAllocation>().WithMany().HasForeignKey(x => x.PaymentAllocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OpenItem>().WithMany().HasForeignKey(x => x.OpenItemId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TaxCode>().WithMany().HasForeignKey(x => x.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<TaxRateVersion>().WithMany().HasForeignKey(x => x.TaxRateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Currency>().WithMany().HasForeignKey(x => x.CurrencyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FinanceAccount>().WithMany().HasForeignKey(x => x.FinanceAccountId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.PostingJournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<JournalEntry>().WithMany().HasForeignKey(x => x.ReversalJournalEntryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UpdatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.PostedBy).OnDelete(DeleteBehavior.Restrict);
            // Parent filters enforce action, owner, branch, API-role and workspace scope.
            // Posted/reversed evidence remains visible even if its source allocation was archived.
            e.HasQueryFilter(x => Payments.Any(p => p.Id == x.PaymentId));
        });
        builder.Entity<WithholdingCertificateEvent>(e =>
        {
            e.ToTable("WithholdingCertificateEvents");
            e.HasIndex(x => x.RequestId).IsUnique();
            e.HasIndex(x => new { x.PaymentWithholdingId, x.Sequence }).IsUnique();
            e.HasIndex(x => new { x.PaymentWithholdingId, x.CreatedAt });
            e.HasOne<PaymentWithholding>().WithMany().HasForeignKey(x => x.PaymentWithholdingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => PaymentWithholdings.Any(w => w.Id == x.PaymentWithholdingId));
        });
    }
}
